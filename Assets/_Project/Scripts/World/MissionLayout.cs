using UnityEngine;

namespace Joak.World
{
    /// <summary>
    /// Haritanın tek geometri kaynağı: yol eğrisi ve arazi yüksekliği. Harita, araçlar
    /// ve yerleşim aynı fonksiyonları kullanır.
    /// </summary>
    public static class MissionLayout
    {
        public const float RoadStart = -10f;
        public const float RoadEnd = 2690f;
        public const float RoadHalfWidth = 6f;

        private static readonly Vector3[] Control =
        {
            new Vector3(0, 0, -60), new Vector3(0, 0, -10), new Vector3(0, 0, 40), new Vector3(0, 0, 110),
            new Vector3(12, 0, 220), new Vector3(40, 0, 350), new Vector3(60, 0, 500), new Vector3(60, 0, 700),
            new Vector3(60, 1, 900), new Vector3(52, 2, 1150), new Vector3(38, 4, 1450), new Vector3(20, 6, 1700),
            new Vector3(-6, 11, 1880), new Vector3(-14, 15, 2030), new Vector3(-8, 18, 2160), new Vector3(0, 18, 2240),
            new Vector3(-4, 18, 2285), new Vector3(1, 18, 2320), new Vector3(-6, 18, 2350), new Vector3(-24, 18, 2390),
            new Vector3(-52, 17, 2460), new Vector3(-70, 16, 2560), new Vector3(-70, 16, 2700), new Vector3(-70, 16, 2760)
        };

        private static float[] roadX, roadY;

        private static void Bake()
        {
            int length = Mathf.CeilToInt(RoadEnd - RoadStart) + 1;
            roadX = new float[length];
            roadY = new float[length];
            int next = 0;
            Vector3 previous = Control[1];

            for (int segment = 1; segment < Control.Length - 2 && next < length; segment++)
            {
                for (int step = 1; step <= 200 && next < length; step++)
                {
                    Vector3 point = CatmullRom(Control[segment - 1], Control[segment], Control[segment + 1],
                        Control[segment + 2], step / 200f);
                    while (next < length && RoadStart + next <= point.z)
                    {
                        float t = Mathf.InverseLerp(previous.z, point.z, RoadStart + next);
                        roadX[next] = Mathf.Lerp(previous.x, point.x, t);
                        roadY[next] = Mathf.Lerp(previous.y, point.y, t);
                        next++;
                    }

                    previous = point;
                }
            }

            for (; next < length; next++)
            {
                roadX[next] = previous.x;
                roadY[next] = previous.y;
            }
        }

        private static Vector3 CatmullRom(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
        {
            return 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t)
                           + (3f * b - a - 3f * c + d) * (t * t * t));
        }

        private static float Sample(float[] table, float z)
        {
            float index = Mathf.Clamp(z - RoadStart, 0f, table.Length - 1.001f);
            int i = (int)index;
            return Mathf.Lerp(table[i], table[i + 1], index - i);
        }

        public static float RoadX(float z)
        {
            if (roadX == null) Bake();
            return Sample(roadX, z);
        }

        public static float RoadY(float z)
        {
            if (roadY == null) Bake();
            return Sample(roadY, z);
        }

        public static Vector3 RoadPoint(float z, float lateral = 0f)
        {
            Vector3 forward = RoadForward(z);
            var right = new Vector3(forward.z, 0f, -forward.x);
            return new Vector3(RoadX(z), RoadY(z) + 0.03f, z) + right.normalized * lateral;
        }

        public static Vector3 RoadForward(float z) =>
            new Vector3(RoadX(z + 3f) - RoadX(z - 3f), RoadY(z + 3f) - RoadY(z - 3f), 6f).normalized;

        private static float Smooth(float value) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(value));

        /// <summary>Dikdörtgenin içinde 1, kenarından feather metre uzakta 0.</summary>
        private static float Area(float x, float z, float x0, float x1, float z0, float z1, float feather)
        {
            float dx = Mathf.Max(x0 - x, 0f, x - x1);
            float dz = Mathf.Max(z0 - z, 0f, z - z1);
            return 1f - Smooth(Mathf.Sqrt(dx * dx + dz * dz) / feather);
        }

        public static float AmbushWeight(float z) =>
            Smooth((z - 2205f) / 35f) * (1f - Smooth((z - 2430f) / 50f));

        public static float Height(float x, float z)
        {
            float road = RoadY(z);
            float offset = x - RoadX(z);
            float distance = Mathf.Abs(offset);

            float hills = (Mathf.PerlinNoise(x * 0.012f + 31f, z * 0.012f) - 0.35f) * 11f * Smooth((distance - 8f) / 40f);
            float far = Smooth((distance - 80f) / 150f) * (22f + Mathf.PerlinNoise(x * 0.007f, z * 0.007f + 9f) * 55f);
            float height = road - 0.06f + hills + far;

            float ambush = AmbushWeight(z);
            if (ambush > 0f)
            {
                float basin;
                if (offset > 0f)
                {
                    // Sağ yamaç: yoldan depo düzlüğüne tırmanış.
                    float climb = Mathf.Clamp01((x - 12f) / 48f);
                    basin = road - 0.06f + climb * 24f
                            + (Mathf.PerlinNoise(x * 0.08f, z * 0.08f) - 0.5f) * 1.2f * Smooth((x - 13f) / 6f)
                            + Smooth((x - 118f) / 120f) * 45f;
                }
                else
                {
                    basin = road - 0.06f - Smooth((distance - 75f) / 60f) * 4f + far * Smooth((distance - 190f) / 90f);
                }

                height = Mathf.Lerp(height, basin, ambush);
            }

            height = Mathf.Lerp(height, 42f, Area(x, z, 56f, 108f, 2346f, 2414f, 9f));
            return Mathf.Lerp(height, -0.02f, Area(x, z, -45f, 45f, -60f, 46f, 18f));
        }

        public static Vector3 Ground(float x, float z) => new Vector3(x, Height(x, z), z);
    }
}
