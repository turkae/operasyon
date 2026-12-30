using System.Collections.Generic;
using Joak.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Joak.World
{
    /// <summary>
    /// Kameranın çevresindeki ot öbekleri. Nesne üretmez: her hücrenin öbekleri
    /// konumdan türetilir ve GPU instancing ile toplu çizilir.
    /// </summary>
    public sealed class GrassField : MonoBehaviour
    {
        private const float Cell = 4f;
        private const int Batch = 500;
        private const int Kinds = 4;

        private struct Tuft
        {
            public Matrix4x4 matrix;
            public float chance, density;
            public int kind;
        }

        // Bir kez hesaplanan hücreler saklanır; yürürken yalnız yeni kenar hücreleri üretilir.
        private const int CachedCells = 900;
        private readonly Dictionary<Vector2Int, Tuft[]> cells = new Dictionary<Vector2Int, Tuft[]>();
        private readonly List<Tuft> scratch = new List<Tuft>(TuftsPerCell);
        private const int TuftsPerCell = 30;

        private readonly Mesh[] meshes = new Mesh[Kinds];
        private readonly List<Matrix4x4>[] tufts = new List<Matrix4x4>[Kinds];
        private readonly Matrix4x4[] buffer = new Matrix4x4[Batch];
        private Material material;
        private Transform viewer;
        private Vector2Int center = new Vector2Int(int.MinValue, 0);
        private int builtRadius;

        private void Start()
        {
            material = ArtLibrary.Surface("Grass");
            for (int i = 0; i < Kinds; i++)
            {
                ArtModel model = ArtLibrary.Model("Grass" + i);
                if (model != null) meshes[i] = model.Mesh;
                tufts[i] = new List<Matrix4x4>(1024);
            }

            enabled = material != null && meshes[0] != null && SystemInfo.supportsInstancing;
        }

        private void LateUpdate()
        {
            if (viewer == null)
            {
                Camera main = Camera.main;
                if (main == null) return;
                viewer = main.transform;
            }

            GameManager manager = GameManager.Instance;
            QualityTier quality = manager != null ? manager.Settings.quality : QualityTier.Medium;
            int radius = quality == QualityTier.Low ? 0 : quality == QualityTier.Medium ? 5 : 8;
            if (radius == 0) return;

            Vector3 position = viewer.position;
            var cell = new Vector2Int(Mathf.FloorToInt(position.x / Cell), Mathf.FloorToInt(position.z / Cell));
            if (cell != center || radius != builtRadius) Rebuild(cell, radius);

            var settings = new RenderParams(material)
            {
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = true,
                worldBounds = new Bounds(position, Vector3.one * (radius * Cell * 2.5f)),
                layer = gameObject.layer
            };
            for (int kind = 0; kind < Kinds; kind++)
            {
                List<Matrix4x4> list = tufts[kind];
                for (int start = 0; meshes[kind] != null && start < list.Count; start += Batch)
                {
                    int count = Mathf.Min(Batch, list.Count - start);
                    list.CopyTo(start, buffer, 0, count);
                    Graphics.RenderMeshInstanced(settings, meshes[kind], 0, buffer, count);
                }
            }
        }

        private void Rebuild(Vector2Int middle, int radius)
        {
            center = middle;
            builtRadius = radius;
            if (cells.Count > CachedCells) cells.Clear();
            foreach (List<Matrix4x4> list in tufts) list.Clear();
            for (int i = -radius; i <= radius; i++)
            for (int j = -radius; j <= radius; j++)
            {
                float distance = Mathf.Sqrt(i * i + j * j) / radius;
                if (distance > 1f) continue;

                var key = new Vector2Int(middle.x + i, middle.y + j);
                if (!cells.TryGetValue(key, out Tuft[] content)) cells[key] = content = Grow(key);

                // Uzak hücrelerde öbekler seyrelir ve küçülerek kaybolur.
                float fade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1f, distance));
                float shrink = Mathf.Lerp(0.5f, 1f, fade);
                foreach (Tuft tuft in content)
                {
                    if (tuft.chance > tuft.density * (0.35f + 0.65f * fade)) continue;
                    Matrix4x4 matrix = tuft.matrix;
                    for (int axis = 0; axis < 3; axis++) matrix.SetColumn(axis, matrix.GetColumn(axis) * shrink);
                    tufts[tuft.kind].Add(matrix);
                }
            }
        }

        private Tuft[] Grow(Vector2Int cell)
        {
            uint seed = unchecked((uint)(cell.x * 73856093) ^ (uint)(cell.y * 19349663)) | 1u;
            float Next()
            {
                seed ^= seed << 13;
                seed ^= seed >> 17;
                seed ^= seed << 5;
                return (seed & 0xFFFFFF) / 16777216f;
            }

            scratch.Clear();
            for (int n = 0; n < TuftsPerCell; n++)
            {
                float x = (cell.x + Next()) * Cell;
                float z = (cell.y + Next()) * Cell;
                float chance = Next(), size = Next(), turn = Next(), pick = Next();
                float density = Density(x, z);
                if (chance > density) continue;

                float scale = Mathf.Lerp(0.55f, 1.2f, size) * Mathf.Lerp(0.6f, 1f, density);
                scratch.Add(new Tuft
                {
                    chance = chance,
                    density = density,
                    kind = density > 0.7f ? (pick < 0.55f ? 0 : pick < 0.8f ? 3 : pick < 0.93f ? 2 : 1)
                        : pick < 0.5f ? 1 : pick < 0.8f ? 3 : 2,
                    matrix = Matrix4x4.TRS(MissionLayout.Ground(x, z), Quaternion.Euler(0f, turn * 360f, 0f),
                        new Vector3(scale, scale * Mathf.Lerp(0.8f, 1.25f, pick), scale))
                });
            }

            return scratch.ToArray();
        }

        private static float Density(float x, float z)
        {
            if (x > -32f && x < 32f && z > -37f && z < 45f) return 0f;
            float road = Mathf.Abs(x - MissionLayout.RoadX(z));
            if (road < 8.2f) return 0f;
            Color ground = ProceduralMissionMapBuilder.GroundPaint(x, z, MissionLayout.Height(x, z));
            float grass = Mathf.Clamp01(1f - ground.r - ground.g - ground.b);
            float density = grass * 0.95f + ground.g * 0.4f + ground.r * 0.16f;
            if (ground.a < 0.6f) density *= 0.3f; // sürülmüş tarla
            if (x > 55f && x < 109f && z > 2345f && z < 2415f) density *= 0.35f;
            return density * Mathf.Clamp01((road - 8.2f) / 2.5f);
        }
    }
}
