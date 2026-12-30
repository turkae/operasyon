using System.Collections.Generic;
using Joak.Core;
using Joak.Weapons;
using UnityEngine;

namespace Joak.World
{
    /// <summary>
    /// Tek parça görev haritası: karargah, otoyol, pusu virajı, çamlık yamaç ve depo kampı.
    /// Her şey çalışma anında kodla üretilir.
    /// </summary>
    public sealed class ProceduralMissionMapBuilder : MonoBehaviour
    {
        private const float ChunkSize = 64f;
        private Transform root;
        private System.Random random;

        public void Build()
        {
            if (root != null) return;
            root = new GameObject("Map").transform;
            root.SetParent(transform, false);
            random = new System.Random(1907);

            BuildTerrain();
            BuildRoad();
            BuildGuardrails();
            BuildBase();
            BuildRoadside();
            BuildAmbush();
            BuildDepot();
            BuildVegetation();
            BuildFarForest();
            BuildHorizon();
            gameObject.AddComponent<GrassField>();
            Physics.SyncTransforms();
        }

        private float Range(float min, float max) => min + (float)random.NextDouble() * (max - min);

        // ---------------------------------------------------------------- Arazi

        private static bool ActionArea(float x, float z) =>
            (Mathf.Abs(x) < 80f && z > -90f && z < 90f) || (x > -100f && x < 150f && z > 2190f && z < 2470f);

        private void BuildTerrain()
        {
            Material ground = MapKit.Surface("Ground", 0.33f, 0.34f, 0.2f);
            var terrain = new GameObject("Terrain").transform;
            terrain.SetParent(root, false);

            for (int cz = -2; cz < 43; cz++)
            for (int cx = -6; cx < 6; cx++)
            {
                float x0 = cx * ChunkSize;
                float z0 = cz * ChunkSize;
                float middleX = x0 + ChunkSize * 0.5f;
                float middleZ = z0 + ChunkSize * 0.5f;
                float distance = Mathf.Abs(middleX - MissionLayout.RoadX(middleZ));
                bool action = ActionArea(middleX, middleZ);
                float cell = action ? 2f : distance < 100f ? 4f : 16f;
                Chunk(terrain, ground, x0, z0, cell, action || distance < 120f);
            }
        }

        private static float Noise(float x, float z, float scale, float offset = 0f) =>
            Mathf.PerlinNoise(x * scale + 217.3f + offset, z * scale + 91.7f + offset);

        private static float Step(float from, float to, float value)
        {
            float t = Mathf.Clamp01((value - from) / (to - from));
            return t * t * (3f - 2f * t);
        }

        /// <summary>0..1: çamların sıklaştığı yerler; zemin dokusu ve ağaç dağılımı aynı haritayı okur.</summary>
        private static float Woodland(float x, float z) =>
            Step(0.38f, 0.62f, Noise(x, z, 0.014f) * 0.7f + Noise(x, z, 0.05f, 40f) * 0.3f);

        /// <summary>
        /// Zemin katman ağırlıkları: R toprak, G çam iğnesi/çakıl, B kaya, A tarla karığı yok.
        /// Geri kalan pay ottur.
        /// </summary>
        public static Color GroundPaint(float x, float z, float height)
        {
            float offset = x - MissionLayout.RoadX(z);
            float distance = Mathf.Abs(offset);
            float patch = Noise(x, z, 0.09f) * 0.65f + Noise(x, z, 0.31f, 11f) * 0.35f;

            float soil = Step(0.64f, 0.8f, patch) * 0.45f;
            float forest = Woodland(x, z) * (0.3f + 0.45f * Step(0.4f, 0.65f, patch));
            float rock = 0f;
            float field = 0f;

            float ambush = MissionLayout.AmbushWeight(z);
            if (ambush > 0f && offset > 0f)
            {
                float slope = ambush * (1f - Step(110f, 150f, x));
                soil = Mathf.Lerp(soil, Mathf.Lerp(0.95f, 0.45f, Step(0.35f, 0.6f, patch)), slope);
                forest = Mathf.Lerp(forest, Step(0.42f, 0.62f, patch) * 0.6f, slope);
            }
            else if (ambush > 0f)
            {
                field = ambush * Step(17f, 19f, distance) * (1f - Step(73f, 76f, distance));
                float plough = Mathf.Repeat(z, 90f) < 58f ? 1f : 0.15f;
                soil = Mathf.Lerp(soil, 0.9f * plough, field);
                forest = Mathf.Lerp(forest, 0.1f, field);
                field *= plough;
                float pocket = ambush * Step(6f, 9f, distance) * (1f - Step(16f, 19f, distance))
                               * Step(2258f, 2266f, z) * (1f - Step(2304f, 2312f, z));
                soil = Mathf.Lerp(soil, 0.95f, pocket);
            }

            // Tırmanış ve depo düzlüğü çiğnenmiş topraktır.
            float yard = Step(52f, 58f, x) * (1f - Step(106f, 113f, x)) * Step(2341f, 2348f, z) * (1f - Step(2412f, 2419f, z));
            soil = Mathf.Lerp(soil, 0.55f + 0.4f * patch, yard);
            forest = Mathf.Lerp(forest, 0.4f, yard);

            // Banket: çakıl ve kuru iğne.
            float shoulder = 1f - Step(8.5f, 13f + patch * 5f, distance);
            forest = Mathf.Lerp(forest, 0.9f, shoulder);
            soil = Mathf.Lerp(soil, 0.1f, shoulder);

            // Karargah çevresi
            float parking = Step(-48f, -40f, x) * (1f - Step(40f, 48f, x)) * Step(-54f, -46f, z) * (1f - Step(34f, 44f, z));
            forest = Mathf.Lerp(forest, 0.7f, parking * 0.7f);

            float high = Step(16f, 46f, height - MissionLayout.RoadY(z)) * Step(70f, 120f, distance);
            rock = Mathf.Max(rock, high * Step(0.42f, 0.7f, patch) * 0.8f);

            float total = soil + forest + rock;
            if (total > 1f)
            {
                soil /= total;
                forest /= total;
                rock /= total;
            }

            return new Color(soil, forest, rock, 1f - field);
        }

        private static Vector3 Normal(float x, float z, float step) => new Vector3(
            MissionLayout.Height(x - step, z) - MissionLayout.Height(x + step, z), 2f * step,
            MissionLayout.Height(x, z - step) - MissionLayout.Height(x, z + step)).normalized;

        private void Chunk(Transform parent, Material ground, float x0, float z0, float cell, bool collide)
        {
            int cells = Mathf.RoundToInt(ChunkSize / cell);
            var builder = new ProceduralMeshBuilder();
            var points = new Vector3[cells + 1, cells + 1];
            var normals = new Vector3[cells + 1, cells + 1];
            var paint = new Color32[cells + 1, cells + 1];
            for (int i = 0; i <= cells; i++)
            for (int j = 0; j <= cells; j++)
            {
                Vector3 point = MissionLayout.Ground(x0 + i * cell, z0 + j * cell);
                points[i, j] = point;
                normals[i, j] = Normal(point.x, point.z, Mathf.Min(cell, 4f));
                paint[i, j] = GroundPaint(point.x, point.z, point.y);
            }

            builder.Grid(ground, points, normals, paint);

            // Farklı çözünürlükteki parçaların arasında boşluk görünmesin.
            Vector3 drop = Vector3.down * 3f;
            builder.Paint = paint[cells / 2, cells / 2];
            for (int i = 0; i < cells; i++)
            {
                Skirt(builder, ground, points[i, 0], points[i + 1, 0], drop, Vector3.back);
                Skirt(builder, ground, points[i, cells], points[i + 1, cells], drop, Vector3.forward);
                Skirt(builder, ground, points[0, i], points[0, i + 1], drop, Vector3.left);
                Skirt(builder, ground, points[cells, i], points[cells, i + 1], drop, Vector3.right);
            }

            GameObject chunk = MapKit.MeshObject("Chunk", builder, parent);
            if (!collide)
            {
                chunk.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return;
            }

            chunk.AddComponent<MeshCollider>().sharedMesh = chunk.GetComponent<MeshFilter>().sharedMesh;
            int layer = LayerMask.NameToLayer("Terrain");
            if (layer >= 0) chunk.layer = layer;
            chunk.AddComponent<SurfaceTag>().kind = SurfaceKind.Ground;
        }

        private static void Skirt(ProceduralMeshBuilder builder, Material material, Vector3 a, Vector3 b,
            Vector3 drop, Vector3 normal) => builder.Quad(material, a, b, b + drop, a + drop, normal);

        // ---------------------------------------------------------------- Yol

        private static void Ribbon(ProceduralMeshBuilder builder, Material material, float z0, float z1,
            float lateral, float width, float lift)
        {
            for (float z = z0; z < z1; z += 4f)
            {
                float end = Mathf.Min(z1, z + 4f);
                Vector3 up = Vector3.up * lift;
                builder.Quad(material,
                    MissionLayout.RoadPoint(z, lateral - width * 0.5f) + up,
                    MissionLayout.RoadPoint(end, lateral - width * 0.5f) + up,
                    MissionLayout.RoadPoint(end, lateral + width * 0.5f) + up,
                    MissionLayout.RoadPoint(z, lateral + width * 0.5f) + up, Vector3.up);
            }
        }

        private void BuildRoad()
        {
            Material textured = ArtLibrary.Surface("Road");
            Material asphalt = MapKit.Paint(0.2f, 0.2f, 0.21f, 0.2f);
            Material yellow = MapKit.Paint(0.85f, 0.66f, 0.08f);
            Material white = MapKit.Paint(0.82f, 0.82f, 0.8f);

            for (float z = 30f; z < MissionLayout.RoadEnd; z += 160f)
            {
                float end = Mathf.Min(MissionLayout.RoadEnd, z + 160f);
                var builder = new ProceduralMeshBuilder();
                if (textured != null)
                {
                    TexturedRoad(builder, textured, z, end);
                }
                else
                {
                    Ribbon(builder, asphalt, z, end, 0f, MissionLayout.RoadHalfWidth * 2f, 0f);
                    Ribbon(builder, yellow, z, end, -0.18f, 0.13f, 0.012f);
                    Ribbon(builder, yellow, z, end, 0.18f, 0.13f, 0.012f);
                    Ribbon(builder, white, z, end, -5.6f, 0.14f, 0.012f);
                    Ribbon(builder, white, z, end, 5.6f, 0.14f, 0.012f);
                }

                MapKit.MeshObject("Road", builder, root).GetComponent<MeshRenderer>().shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        /// <summary>Çizgiler, çatlaklar ve banket tek dokuda; doku yol boyunca 15 m'de bir yinelenir.</summary>
        private static void TexturedRoad(ProceduralMeshBuilder builder, Material material, float z0, float z1)
        {
            const float half = 7.5f;
            for (float z = z0; z < z1; z += 4f)
            {
                float end = Mathf.Min(z1, z + 4f);
                for (int lane = 0; lane < 2; lane++)
                {
                    float left = lane == 0 ? -half : 0f;
                    float u = lane * 0.5f;
                    builder.Quad(material, MissionLayout.RoadPoint(z, left), MissionLayout.RoadPoint(end, left),
                        MissionLayout.RoadPoint(end, left + half), MissionLayout.RoadPoint(z, left + half), Vector3.up,
                        new Vector2(u, z / 15f), new Vector2(u, end / 15f), new Vector2(u + 0.5f, end / 15f),
                        new Vector2(u + 0.5f, z / 15f));
                }
            }
        }

        private void BuildGuardrails()
        {
            ArtModel detailed = ArtLibrary.Model("Guardrail_Body");
            ArtModel coarse = ArtLibrary.Model("Guardrail_Body_lod1");
            Material steel = MapKit.Paint(0.62f, 0.65f, 0.68f, 0.45f);
            for (int side = -1; side <= 1; side += 2)
            for (float z = 160f; z < 2180f; z += 60f)
            {
                float end = Mathf.Min(2180f, z + 60f);
                if (detailed != null && coarse != null)
                {
                    RailSection(detailed, coarse, side, z, end);
                    continue;
                }

                var builder = new ProceduralMeshBuilder();
                for (float p = z; p < end; p += 4f)
                {
                    Vector3 a = MissionLayout.RoadPoint(p, side * 7.4f);
                    Vector3 b = MissionLayout.RoadPoint(p + 4f, side * 7.4f);
                    builder.Box(steel, a + Vector3.up * 0.35f, new Vector3(0.1f, 0.7f, 0.1f));
                    builder.Box(steel, (a + b) * 0.5f + Vector3.up * 0.6f, new Vector3(0.06f, 0.28f, Vector3.Distance(a, b)),
                        Quaternion.LookRotation(b - a));
                }

                MapKit.MeshObject("Guardrail", builder, root);
            }
        }

        private void RailSection(ArtModel detailed, ArtModel coarse, int side, float z, float end)
        {
            var section = new GameObject("Guardrail");
            section.transform.SetParent(root, false);
            var levels = new LOD[2];
            for (int level = 0; level < 2; level++)
            {
                var parts = new List<CombineInstance>();
                for (float p = z; p < end; p += 4f)
                {
                    Vector3 a = MissionLayout.RoadPoint(p, side * 7.6f);
                    Vector3 b = MissionLayout.RoadPoint(p + 4f, side * 7.6f);
                    // Oluklu yüz yola bakar: sağ taraf ters yönde dizilir.
                    Vector3 from = side < 0 ? a : b;
                    Vector3 to = side < 0 ? b : a;
                    float length = Vector3.Distance(a, b);
                    parts.Add(new CombineInstance
                    {
                        mesh = level == 0 ? detailed.Mesh : coarse.Mesh,
                        transform = Matrix4x4.TRS(from, Quaternion.LookRotation(to - from), new Vector3(1f, 1f, length / 4f))
                    });
                }

                levels[level] = new LOD(level == 0 ? 0.7f : 0.09f,
                    new Renderer[] { Combined("Rail" + level, parts, detailed.Materials[0], section.transform) });
            }

            var group = section.AddComponent<LODGroup>();
            group.SetLODs(levels);
            group.RecalculateBounds();
        }

        private static MeshRenderer Combined(string name, List<CombineInstance> parts, Material material, Transform parent)
        {
            var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.CombineMeshes(parts.ToArray(), true, true);
            var target = new GameObject(name);
            target.transform.SetParent(parent, false);
            target.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = target.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            return renderer;
        }

        // ---------------------------------------------------------------- Karargah

        private void BuildBase()
        {
            Material concrete = MapKit.Surface("Concrete", 0.55f, 0.54f, 0.51f);
            Material wire = MapKit.Paint(0.25f, 0.27f, 0.28f, 0.4f);

            // Asfalt avlu ve park çizgileri
            var yard = new ProceduralMeshBuilder();
            Material asphalt = MapKit.Surface("Yard", 0.27f, 0.27f, 0.28f);
            Material line = MapKit.Paint(0.7f, 0.7f, 0.66f);
            yard.Quad(asphalt, new Vector3(-31f, 0.012f, -36f), new Vector3(-31f, 0.012f, 31f),
                new Vector3(31f, 0.012f, 31f), new Vector3(31f, 0.012f, -36f), Vector3.up);
            yard.Quad(asphalt, new Vector3(-7f, 0.01f, 30.8f), new Vector3(-7f, 0.01f, 44f),
                new Vector3(7f, 0.01f, 44f), new Vector3(7f, 0.01f, 30.8f), Vector3.up);
            for (int i = -3; i <= 3; i++)
                yard.Box(line, new Vector3(i * 3.5f, 0.016f, 12.5f), new Vector3(0.12f, 0.004f, 8f));
            yard.Box(line, new Vector3(0f, 0.016f, 8.5f), new Vector3(21f, 0.004f, 0.12f));
            MapKit.MeshObject("Yard", yard, root).GetComponent<MeshRenderer>().shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;

            Wall(concrete, wire, new Vector3(-31f, 0f, -36f), new Vector3(31f, 0f, -36f));
            Wall(concrete, wire, new Vector3(-31f, 0f, -36f), new Vector3(-31f, 0f, 31f));
            Wall(concrete, wire, new Vector3(31f, 0f, -36f), new Vector3(31f, 0f, 31f));
            Wall(concrete, wire, new Vector3(-31f, 0f, 31f), new Vector3(-9f, 0f, 31f));
            Wall(concrete, wire, new Vector3(9f, 0f, 31f), new Vector3(31f, 0f, 31f));

            Building(new Vector3(0f, 0f, -28f), new Vector3(34f, 15f, 10f));
            MapKit.Container(root, new Vector3(-25f, 0f, -8f), 0f, false);
            MapKit.Container(root, new Vector3(-25f, 0f, 0f), 0f, false);
            MapKit.Container(root, new Vector3(-25f, 2.6f, -4f), 0f, false);
            MapKit.Container(root, new Vector3(25f, 0f, -10f), 0f, false);
            MapKit.Sign(root, new Vector3(15f, 0f, 27f), 0f, "SignBase", "JANDARMA", new Color(0.05f, 0.18f, 0.42f), 5f);
            Tower(new Vector3(27f, 0f, 26f));
            Tower(new Vector3(-27f, 0f, 26f));
            MapKit.Crate(root, new Vector3(22f, 0f, -16f), new Vector3(1.3f, 1.1f, 1.3f), 12f);
            MapKit.Crate(root, new Vector3(23.6f, 0f, -16.4f), Vector3.one, -8f);
            MapKit.Barrels(root, new Vector3(-22f, 0f, -14f), 4, false);

            for (int i = 0; i < 4; i++)
            {
                MapKit.JerseyBarrier(root, new Vector3(-11f, 0f, 14f + i * 3f), 90f);
                MapKit.JerseyBarrier(root, new Vector3(11f, 0f, 14f + i * 3f), 90f);
            }
        }

        private void Tower(Vector3 position)
        {
            GameObject tower = MapKit.Model("WatchTower", root, position, 0f);
            if (tower != null)
                MapKit.Collide(tower, new Vector3(0f, 2.6f, 0f), new Vector3(3f, 5.2f, 3f), SurfaceKind.Metal, "Default");
        }

        private void Wall(Material concrete, Material wire, Vector3 from, Vector3 to)
        {
            Vector3 step = to - from;
            float yaw = Mathf.Atan2(step.x, step.z) * Mathf.Rad2Deg + 90f;
            MapKit.Block(root, concrete, (from + to) * 0.5f, new Vector3(step.magnitude, 2.4f, 0.3f), yaw);

            var posts = new ProceduralMeshBuilder();
            int count = Mathf.Max(1, Mathf.RoundToInt(step.magnitude / 4f));
            for (int i = 0; i <= count; i++)
                posts.Box(concrete, Vector3.Lerp(from, to, i / (float)count) + Vector3.up * 1.25f, new Vector3(0.44f, 2.5f, 0.44f));
            posts.Box(concrete, (from + to) * 0.5f + Vector3.up * 2.44f,
                Mathf.Abs(step.x) > Mathf.Abs(step.z) ? new Vector3(step.magnitude, 0.1f, 0.42f) : new Vector3(0.42f, 0.1f, step.magnitude));
            MapKit.MeshObject("WallPosts", posts, root);
            MapKit.Fence(root, wire, from + Vector3.up * 2.45f, to + Vector3.up * 2.45f, 0.8f, 3);
        }

        private void Building(Vector3 position, Vector3 size)
        {
            var builder = new ProceduralMeshBuilder();
            Material body = MapKit.Surface("Facade", 0.3f, 0.31f, 0.33f);
            Material trim = MapKit.Surface("Concrete", 0.38f, 0.39f, 0.4f);
            Material glass = MapKit.Paint(0.09f, 0.12f, 0.15f, 0.94f);
            Material frame = MapKit.Paint(0.16f, 0.17f, 0.18f, 0.5f);
            float front = size.z * 0.5f;
            builder.Box(body, new Vector3(0f, size.y * 0.5f, 0f), size);
            builder.Box(trim, new Vector3(0f, size.y + 0.25f, 0f), new Vector3(size.x + 0.7f, 0.5f, size.z + 0.7f));
            builder.Box(trim, new Vector3(0f, 0.35f, 0f), new Vector3(size.x + 0.24f, 0.7f, size.z + 0.24f));

            for (int floor = 0; floor < 4; floor++)
            {
                float y = 2.1f + floor * 3.25f;
                builder.Box(trim, new Vector3(0f, y - 1.05f, front + 0.06f), new Vector3(size.x, 0.18f, 0.14f));
                for (int i = 0; i < 10; i++)
                {
                    float x = -size.x * 0.45f + i * size.x * 0.1f;
                    if (floor == 0 && (i == 4 || i == 5)) continue; // giriş
                    Window(builder, glass, frame, trim, new Vector3(x, y, front), 1.9f, 1.7f);
                }

                foreach (float side in new[] { -1f, 1f })
                    for (int i = -1; i <= 1; i++)
                        builder.Box(glass, new Vector3(side * (size.x * 0.5f + 0.02f), y, i * 3f), new Vector3(0.06f, 1.6f, 1.6f));
            }

            // Kolon şeritleri, giriş saçağı ve cam kapı
            for (int i = 0; i <= 10; i++)
                builder.Box(trim, new Vector3(-size.x * 0.5f + i * size.x * 0.1f, size.y * 0.5f, front + 0.05f),
                    new Vector3(0.32f, size.y, 0.22f));
            builder.Box(glass, new Vector3(0f, 1.5f, front + 0.1f), new Vector3(5.2f, 2.8f, 0.08f));
            for (int i = -2; i <= 2; i++)
                builder.Box(frame, new Vector3(i * 1.3f, 1.5f, front + 0.13f), new Vector3(0.09f, 2.8f, 0.1f));
            builder.Box(frame, new Vector3(0f, 2.9f, front + 0.13f), new Vector3(5.3f, 0.12f, 0.12f));
            builder.Box(trim, new Vector3(0f, 3.35f, front + 1.5f), new Vector3(8f, 0.3f, 3.2f));
            builder.Tube(trim, new Vector3(-3.6f, 0f, front + 2.7f), new Vector3(-3.6f, 3.2f, front + 2.7f), 0.18f, 0.18f, 14);
            builder.Tube(trim, new Vector3(3.6f, 0f, front + 2.7f), new Vector3(3.6f, 3.2f, front + 2.7f), 0.18f, 0.18f, 14);
            builder.Box(trim, new Vector3(0f, 0.08f, front + 1.7f), new Vector3(8.4f, 0.16f, 3.4f));

            // Çatı donanımı
            Material steel = MapKit.Paint(0.45f, 0.46f, 0.47f, 0.4f);
            builder.Box(steel, new Vector3(-9f, size.y + 1.1f, -1f), new Vector3(2.4f, 1.2f, 1.6f));
            builder.Box(steel, new Vector3(-5.6f, size.y + 1f, -1f), new Vector3(1.8f, 1f, 1.4f));
            builder.Tube(steel, new Vector3(10f, size.y + 0.5f, -1f), new Vector3(10f, size.y + 7f, -1f), 0.09f, 0.03f, 8);
            for (int i = 0; i < 4; i++)
                builder.Box(steel, new Vector3(10f, size.y + 3f + i, -1f), new Vector3(1.6f - i * 0.3f, 0.05f, 0.05f));

            GameObject target = MapKit.MeshObject("HeadquartersBuilding", builder, root);
            target.transform.position = position;
            MapKit.Collide(target, new Vector3(0f, size.y * 0.5f, 0f), size, SurfaceKind.Ground, "Default");

            Vector3 title = position + new Vector3(0f, size.y - 1.35f, front + 0.24f);
            if (MapKit.Model("SignFacade", root, title, 180f) != null) return;
            var letters = new ProceduralMeshBuilder();
            BlockLettering.Add(letters, MapKit.Paint(0.92f, 0.92f, 0.9f), "JANDARMA", Vector3.up * 0.6f,
                Quaternion.Euler(0f, 180f, 0f), 9f);
            MapKit.MeshObject("Title", letters, root).transform.position = title;
        }

        private static void Window(ProceduralMeshBuilder builder, Material glass, Material frame, Material sill,
            Vector3 center, float width, float height)
        {
            builder.Box(glass, center + Vector3.forward * 0.015f, new Vector3(width, height, 0.05f));
            foreach (float side in new[] { -0.5f, 0f, 0.5f })
                builder.Box(frame, center + new Vector3(side * width, 0f, 0.05f), new Vector3(0.07f, height, 0.08f));
            foreach (float side in new[] { -0.5f, 0.5f })
                builder.Box(frame, center + new Vector3(0f, side * height, 0.05f), new Vector3(width + 0.07f, 0.07f, 0.08f));
            builder.Box(sill, center + new Vector3(0f, -height * 0.5f - 0.08f, 0.1f), new Vector3(width + 0.3f, 0.08f, 0.24f));
        }

        // ---------------------------------------------------------------- Yol kenarı ve pusu virajı

        private void BuildRoadside()
        {
            var green = new Color(0.03f, 0.32f, 0.16f);
            float[] at = { 260f, 880f, 1500f };
            string[] text = { "YUVA 12", "VADİ 8", "VİRAJ 2" };
            string[] model = { "SignYuva", "SignVadi", "SignViraj" };
            for (int i = 0; i < at.Length; i++)
                MapKit.Sign(root, MissionLayout.RoadPoint(at[i], 10.5f), 0f, model[i], text[i], green, 4.5f);
            MapKit.Sign(root, MissionLayout.RoadPoint(2185f, 8.8f), 0f, "SignLimit", "50", new Color(0.93f, 0.93f, 0.9f), 1.8f);
        }

        private void BuildAmbush()
        {
            Material wood = MapKit.Surface("Planks", 0.4f, 0.27f, 0.14f);
            for (float z = 2245f; z < 2360f; z += 10f)
            {
                if (z > 2262f && z < 2305f) continue; // toprak cep girişi açık kalır
                MapKit.Fence(root, wood, Offset(z, -10.5f), Offset(z + 10f, -10.5f), 1.1f);
            }

            // Seralar
            Material plastic = MapKit.Paint(0.82f, 0.87f, 0.86f, 0.6f);
            for (int i = 0; i < 4; i++)
            {
                var builder = new ProceduralMeshBuilder();
                builder.Tube(plastic, new Vector3(0f, 0f, -11f), new Vector3(0f, 0f, 11f), 3.2f, 3.2f, 14);
                GameObject house = MapKit.MeshObject("Greenhouse", builder, root);
                house.transform.position = MissionLayout.Ground(-48f - i * 8f, 2355f);
                MapKit.Collide(house, new Vector3(0f, 1.6f, 0f), new Vector3(6f, 3.2f, 22f), SurfaceKind.Metal, "Default");
            }

            // Silolar
            Material silo = MapKit.Surface("Sheet", 0.7f, 0.72f, 0.74f, 0.45f);
            for (int i = 0; i < 3; i++)
            {
                var builder = new ProceduralMeshBuilder();
                builder.Tube(silo, Vector3.zero, Vector3.up * 24f, 4f, 4f, 24);
                builder.Tube(silo, Vector3.up * 24f, Vector3.up * 27f, 4f, 0.4f, 24);
                MapKit.MeshObject("Silo", builder, root).transform.position =
                    MissionLayout.Ground(-105f - i * 10f, 2255f + i * 6f);
            }

            // Uzak şehir
            Material city = MapKit.Surface("City", 0.62f, 0.6f, 0.56f);
            Material roof = MapKit.Paint(0.5f, 0.26f, 0.18f);
            var skyline = new ProceduralMeshBuilder();
            for (int i = 0; i < 110; i++)
            {
                float x = Range(-370f, -225f);
                float z = Range(2180f, 2520f);
                float height = 3f * Mathf.Round(Range(2f, 8f));
                var size = new Vector3(3f * Mathf.Round(Range(3f, 5f)), height, 3f * Mathf.Round(Range(3f, 5f)));
                // Pencereler köşelerde kesilmesin diye bina kenarları dokunun 3 m'lik ızgarasına oturur.
                float baseY = 3f * Mathf.Floor(MissionLayout.Height(x, z) / 3f);
                var middle = new Vector3(3f * Mathf.Round(x / 3f) + size.x * 0.5f, baseY + height * 0.5f,
                    3f * Mathf.Round(z / 3f) + size.z * 0.5f);
                skyline.Box(city, middle, size);
                skyline.Box(roof, middle + Vector3.up * (height * 0.5f + 0.4f), new Vector3(size.x + 0.8f, 0.8f, size.z + 0.8f));
            }

            MapKit.MeshObject("City", skyline, root);

            // Yamaç kayaları: hem siper hem doku
            for (int i = 0; i < 40; i++)
            {
                float x = Range(13f, 52f);
                float z = Range(2262f, 2400f);
                Rock(MissionLayout.Ground(x, z), Range(0.6f, 1.6f));
            }

            Rock(MissionLayout.Ground(12f, 2303f), 1.4f);
            Rock(MissionLayout.Ground(-9.5f, 2296f), 1.1f);
        }

        private static Vector3 Offset(float z, float lateral)
        {
            Vector3 point = MissionLayout.RoadPoint(z, lateral);
            point.y = MissionLayout.Height(point.x, point.z);
            return point;
        }

        private void Rock(Vector3 position, float size, bool collide = true)
        {
            var rotation = Quaternion.Euler(Range(-8f, 8f), Range(0f, 360f), Range(-8f, 8f));
            GameObject rock = ArtLibrary.Place("Rock" + "ABC"[random.Next(3)], root, 0.12f, 0.01f);
            if (rock != null)
            {
                rock.transform.localScale = Vector3.one * (size * 0.95f);
                position += Vector3.up * (size * 0.3f);
                rock.transform.SetPositionAndRotation(position, rotation);
                if (collide)
                    MapKit.Collide(rock, Vector3.up * 0.05f, new Vector3(1.7f, 1.2f, 1.6f), SurfaceKind.Ground);
                return;
            }

            if (!collide) return;
            var builder = new ProceduralMeshBuilder();
            builder.Ellipsoid(MapKit.Paint(0.46f, 0.4f, 0.35f), new Vector3(0f, size * 0.35f, 0f),
                new Vector3(size, size * 0.75f, size * 0.85f), 7, 5);
            rock = MapKit.MeshObject("Rock", builder, root);
            rock.transform.SetPositionAndRotation(position, rotation);
            MapKit.Collide(rock, new Vector3(0f, size * 0.45f, 0f), new Vector3(size * 1.6f, size * 1.1f, size * 1.4f),
                SurfaceKind.Ground);
        }

        // ---------------------------------------------------------------- Depo kampı

        private void BuildDepot()
        {
            Warehouse(new Vector3(86f, 42f, 2388f), 22f, 16f, 5.5f);

            MapKit.Container(root, new Vector3(64f, 42f, 2387f), 20f, true);
            MapKit.Container(root, new Vector3(101f, 42f, 2368f), 0f, true);

            MapKit.Barrels(root, new Vector3(66f, 42f, 2366f), 4, true);
            MapKit.Barrels(root, new Vector3(75f, 42f, 2372f), 3, false);
            MapKit.Barrels(root, new Vector3(92f, 42f, 2364f), 4, true);
            MapKit.Barrels(root, new Vector3(84f, 42f, 2358f), 2, false);
            MapKit.Barrels(root, new Vector3(94f, 42f, 2392f), 4, true);
            MapKit.Barrels(root, new Vector3(78f, 42f, 2386f), 2, false);

            for (int i = 0; i < 5; i++) MapKit.HayBale(root, new Vector3(61f + i * 1.7f, 42f, 2354f), i * 7f);
            MapKit.HayBale(root, new Vector3(97f, 42f, 2356f), 80f);
            MapKit.HoseReel(root, new Vector3(73f, 42f, 2361f), 35f);
            MapKit.HoseReel(root, new Vector3(88f, 42f, 2371f), -60f);

            Material red = MapKit.Paint(0.6f, 0.09f, 0.06f);
            MapKit.Fence(root, red, new Vector3(57f, 42f, 2348f), new Vector3(106f, 42f, 2348f), 1.3f);
            MapKit.Fence(root, red, new Vector3(106f, 42f, 2348f), new Vector3(106f, 42f, 2412f), 1.3f);
            MapKit.Fence(root, red, new Vector3(57f, 42f, 2378f), new Vector3(57f, 42f, 2412f), 1.3f);
            MapKit.Fence(root, red, new Vector3(57f, 42f, 2412f), new Vector3(106f, 42f, 2412f), 1.3f);

            // Küçük kulübe
            Material plank = MapKit.Surface("Planks", 0.46f, 0.33f, 0.2f);
            MapKit.Block(root, plank, new Vector3(61f, 42f, 2402f), new Vector3(4f, 2.6f, 4f), 0f, SurfaceKind.Wood);
            MapKit.Block(root, MapKit.Paint(0.3f, 0.12f, 0.09f), new Vector3(61f, 44.6f, 2402f), new Vector3(4.8f, 0.3f, 4.8f), 0f, SurfaceKind.Wood);
        }

        /// <summary>Oluklu sac depo; güney cephesinde geniş kapı açıklığı.</summary>
        private void Warehouse(Vector3 center, float width, float depth, float height)
        {
            Material sheet = MapKit.Surface("Sheet", 0.36f, 0.45f, 0.54f, 0.35f);
            Material rib = MapKit.Paint(0.28f, 0.36f, 0.45f, 0.3f);
            Material floor = MapKit.Surface("Facade", 0.3f, 0.3f, 0.29f);
            bool corrugated = ArtLibrary.Surface("Sheet") != null;
            float halfWidth = width * 0.5f;
            float halfDepth = depth * 0.5f;
            const float door = 7f;

            void WallPart(Vector3 offset, Vector3 size)
            {
                var builder = new ProceduralMeshBuilder();
                builder.Box(sheet, Vector3.zero, size);
                bool alongX = size.x > size.z;
                float length = alongX ? size.x : size.z;
                float gap = corrugated ? 3.5f : 0.8f; // oluklar dokudaysa yalnız taşıyıcı direkler
                for (float p = -length * 0.5f + 0.4f; p < length * 0.5f; p += gap)
                    builder.Box(rib, alongX ? new Vector3(p, 0f, 0f) : new Vector3(0f, 0f, p),
                        alongX ? new Vector3(0.22f, size.y, size.z + 0.08f) : new Vector3(size.x + 0.08f, size.y, 0.22f));
                GameObject wall = MapKit.MeshObject("WarehouseWall", builder, root);
                wall.transform.position = center + offset;
                MapKit.Collide(wall, Vector3.zero, size, SurfaceKind.Metal);
            }

            WallPart(new Vector3(0f, height * 0.5f, halfDepth), new Vector3(width, height, 0.25f));
            WallPart(new Vector3(-halfWidth, height * 0.5f, 0f), new Vector3(0.25f, height, depth));
            WallPart(new Vector3(halfWidth, height * 0.5f, 0f), new Vector3(0.25f, height, depth));
            float side = (width - door) * 0.5f;
            WallPart(new Vector3(-halfWidth + side * 0.5f - 0.5f, height * 0.5f, -halfDepth), new Vector3(side - 1f, height, 0.25f));
            WallPart(new Vector3(halfWidth - side * 0.5f + 0.5f, height * 0.5f, -halfDepth), new Vector3(side - 1f, height, 0.25f));

            // Beşik çatı, makaslar ve zemin
            var shell = new ProceduralMeshBuilder();
            const float rise = 2.6f;
            float slope = Mathf.Atan2(rise, halfDepth) * Mathf.Rad2Deg;
            float run = Mathf.Sqrt(rise * rise + halfDepth * halfDepth) + 0.7f;
            foreach (float side2 in new[] { -1f, 1f })
            {
                Quaternion tilt = Quaternion.Euler(side2 * slope, 0f, 0f);
                Vector3 middle = new Vector3(0f, height + rise * 0.5f, side2 * halfDepth * 0.5f)
                                 + tilt * new Vector3(0f, 0.08f, side2 * 0.35f);
                shell.Box(sheet, middle, new Vector3(width + 1f, 0.1f, run), tilt);
                float gable = side2 * (halfWidth - 0.05f);
                shell.Quad(sheet, new Vector3(gable, height, -halfDepth), new Vector3(gable, height, halfDepth),
                    new Vector3(gable, height + rise, 0f), new Vector3(gable, height + rise, 0f), new Vector3(side2, 0f, 0f));
                shell.Quad(sheet, new Vector3(gable, height, -halfDepth), new Vector3(gable, height, halfDepth),
                    new Vector3(gable, height + rise, 0f), new Vector3(gable, height + rise, 0f), new Vector3(-side2, 0f, 0f));
            }

            for (float x = -halfWidth + 0.4f; x <= halfWidth; x += (width - 0.8f) / 4f)
            {
                shell.Box(rib, new Vector3(x, height - 0.05f, 0f), new Vector3(0.16f, 0.22f, depth - 0.3f));
                shell.Box(rib, new Vector3(x, height + rise * 0.5f, 0f), new Vector3(0.12f, rise, 0.12f));
                shell.Box(rib, new Vector3(x, height * 0.5f, halfDepth - 0.25f), new Vector3(0.2f, height, 0.2f));
            }

            shell.Box(rib, new Vector3(0f, height - 0.2f, -halfDepth), new Vector3(door + 2.2f, 0.4f, 0.3f));
            shell.Box(floor, new Vector3(0f, 0.01f, 0f), new Vector3(width - 0.3f, 0.02f, depth - 0.3f));
            MapKit.MeshObject("Warehouse", shell, root).transform.position = center;

            MapKit.Crate(root, center + new Vector3(-6f, 0f, 2f), new Vector3(2.2f, 1.2f, 1.4f), 12f);
            MapKit.Crate(root, center + new Vector3(5f, 0f, -1f), new Vector3(1.6f, 1.6f, 1.6f), -20f);
            MapKit.Crate(root, center + new Vector3(1f, 0f, 4f), new Vector3(3f, 1.1f, 1.2f), 0f);

            var zone = new GameObject("WarehouseZone");
            zone.transform.SetParent(root, false);
            zone.transform.position = center;
            zone.AddComponent<WarehouseZone>().Configure(new Vector3(width, height, depth));
        }

        // ---------------------------------------------------------------- Bitki örtüsü ve ufuk

        private Mesh pineMesh;
        private Material[] pineMaterials;

        private void CreatePine()
        {
            var builder = new ProceduralMeshBuilder();
            Material bark = MapKit.Paint(0.3f, 0.19f, 0.11f);
            Material needle = MapKit.Paint(0.11f, 0.24f, 0.13f);
            builder.Tube(bark, Vector3.zero, Vector3.up * 3f, 0.24f, 0.18f, 6, false);
            builder.Tube(needle, Vector3.up * 2f, Vector3.up * 5f, 2f, 0.3f, 8);
            builder.Tube(needle, Vector3.up * 3.8f, Vector3.up * 6.8f, 1.5f, 0.2f, 8);
            builder.Tube(needle, Vector3.up * 5.6f, Vector3.up * 8.4f, 1.05f, 0.02f, 8);
            pineMesh = builder.Build("Pine");
            pineMaterials = builder.Materials;
        }

        private void Pine(Vector3 position, float scale, bool collide)
        {
            // Büyük, orta ve genç çam karışık durur.
            double pick = random.NextDouble();
            string model = pick < 0.5 ? "PineA" : pick < 0.82 ? "PineB" : "PineC";
            GameObject tree = ArtLibrary.Place(model, root, 0.3f, 0.085f, 0.014f);
            if (tree == null)
            {
                if (pineMesh == null) CreatePine();
                tree = new GameObject("Pine");
                tree.transform.SetParent(root, false);
                tree.AddComponent<MeshFilter>().sharedMesh = pineMesh;
                var renderer = tree.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = pineMaterials;
                var lod = tree.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(0.015f, new Renderer[] { renderer }) });
                lod.RecalculateBounds();
            }

            tree.transform.SetPositionAndRotation(position + Vector3.down * 0.1f,
                Quaternion.Euler(Range(-2.5f, 2.5f), Range(0f, 360f), Range(-2.5f, 2.5f)));
            tree.transform.localScale = Vector3.one * scale;

            if (!collide) return;
            var trunk = tree.AddComponent<CapsuleCollider>();
            trunk.radius = 0.25f;
            trunk.height = 4f;
            trunk.center = new Vector3(0f, 2f, 0f);
            tree.AddComponent<SurfaceTag>().kind = SurfaceKind.Wood;
        }

        private void Shrub(float x, float z)
        {
            GameObject shrub = ArtLibrary.Place(random.Next(3) == 0 ? "ShrubA" : "ShrubB", root, 0.09f, 0.018f);
            if (shrub == null) return;
            shrub.transform.SetPositionAndRotation(MissionLayout.Ground(x, z), Quaternion.Euler(0f, Range(0f, 360f), 0f));
            shrub.transform.localScale = Vector3.one * Range(0.7f, 1.5f);
        }

        private static bool Clear(float x, float z)
        {
            if (x > -35f && x < 35f && z > -40f && z < 40f) return false;
            if (x > 52f && x < 112f && z > 2342f && z < 2418f) return false;
            float offset = x - MissionLayout.RoadX(z);
            if (Mathf.Abs(offset) < 11f) return false;
            // Tarla, sera ve silo tarafı açık kalır.
            return !(MissionLayout.AmbushWeight(z) > 0.3f && offset < 0f && offset > -130f);
        }

        private void BuildVegetation()
        {
            // Yol boyu: ormanlık yerlerde sık, açıklıklarda tek tük.
            int planted = 0;
            for (int i = 0; i < 4000 && planted < 760; i++)
            {
                float z = Range(-80f, 2650f);
                float x = MissionLayout.RoadX(z) + (i % 2 == 0 ? 1f : -1f) * Range(12.5f, 85f);
                if (!Clear(x, z) || random.NextDouble() > 0.06 + Woodland(x, z) * 0.94) continue;
                Pine(MissionLayout.Ground(x, z), Range(0.75f, 1.3f), false);
                planted++;
            }

            // Çamlık sırt: sık ve çarpışmalı
            for (int i = 0; i < 170; i++)
            {
                float x = Range(16f, 56f);
                float z = Range(2245f, 2440f);
                if (Clear(x, z)) Pine(MissionLayout.Ground(x, z), Range(0.8f, 1.25f), true);
            }

            for (int i = 0; i < 40; i++)
            {
                float x = Range(-60f, 60f);
                float z = i % 2 == 0 ? Range(-70f, -45f) : Range(40f, 90f);
                if (Mathf.Abs(x) > 14f || z < 0f) Pine(MissionLayout.Ground(x, z), Range(0.8f, 1.35f), false);
            }

            for (int i = 0; i < 620; i++)
            {
                bool slope = i % 5 == 0;
                float z = slope ? Range(2240f, 2430f) : Range(40f, 2650f);
                float x = slope ? Range(12f, 118f)
                    : MissionLayout.RoadX(z) + (i % 2 == 0 ? 1f : -1f) * (9.5f + 40f * Range(0f, 1f) * Range(0f, 1f));
                if (Mathf.Abs(x) < 36f && z < 40f) continue;
                if (x > 55f && x < 109f && z > 2345f && z < 2415f) continue;
                if (MissionLayout.AmbushWeight(z) > 0.3f && x < MissionLayout.RoadX(z) - 9f && z > 2258f && z < 2312f) continue;
                Shrub(x, z);
            }

            for (int i = 0; i < 260; i++)
            {
                float z = Range(120f, 2640f);
                float x = MissionLayout.RoadX(z) + (i % 2 == 0 ? 1f : -1f) * Range(9.5f, 60f);
                if (Clear(x, z)) Rock(MissionLayout.Ground(x, z), Range(0.2f, 1.1f), false);
            }
        }

        /// <summary>
        /// Uzak yamaçların ormanı: her 128 m'lik dilimde yüzlerce ağaç kartı tek
        /// mesh'e toplanır; çizim çağrısı sayısı artmadan tepeler ağaçla kaplanır.
        /// </summary>
        private void BuildFarForest()
        {
            string[] species = { "PineA", "PineB" };
            foreach (string name in species)
            {
                ArtModel card = ArtLibrary.Model(name + "_lod2");
                if (card == null) return;
                for (int side = -1; side <= 1; side += 2)
                for (float slab = -128f; slab < 2700f; slab += 128f)
                {
                    var parts = new List<CombineInstance>();
                    for (int i = 0; i < 190; i++)
                    {
                        float z = slab + Range(0f, 128f);
                        float x = MissionLayout.RoadX(z) + side * Range(86f, 330f);
                        if (Mathf.Abs(x) > 378f || !Clear(x, z) || x < -215f && z > 2170f && z < 2530f) continue;
                        if (random.NextDouble() > 0.25 + Woodland(x, z) * 0.75) continue;
                        parts.Add(new CombineInstance
                        {
                            mesh = card.Mesh,
                            transform = Matrix4x4.TRS(MissionLayout.Ground(x, z) + Vector3.down * 0.3f,
                                Quaternion.Euler(0f, Range(0f, 360f), 0f), Vector3.one * Range(0.8f, 1.5f))
                        });
                    }

                    if (parts.Count == 0) continue;
                    MeshRenderer forest = Combined("FarForest", parts, card.Materials[0], root);
                    forest.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
        }

        // Arazinin dışındaki sıradağlar: kenar yüksekliğinden başlayıp sırtlara yükselir.
        private const float EdgeX = 376f, EdgeNear = -120f, EdgeFar = 2744f;

        private static float RidgeHeight(float x, float z)
        {
            float edgeX = Mathf.Clamp(x, -EdgeX, EdgeX);
            float edgeZ = Mathf.Clamp(z, EdgeNear, EdgeFar);
            float distance = Mathf.Sqrt((x - edgeX) * (x - edgeX) + (z - edgeZ) * (z - edgeZ));
            float broad = 1f - Mathf.Abs(Noise(x, z, 0.0021f) * 2f - 1f);
            float sharp = 1f - Mathf.Abs(Noise(x, z, 0.0068f, 70f) * 2f - 1f);
            float ridge = broad * broad * 190f + sharp * sharp * 70f + Noise(x, z, 0.02f, 5f) * 22f;
            return MissionLayout.Height(edgeX, edgeZ) - 1.2f + Step(0f, 480f, distance) * (40f + ridge);
        }

        private void BuildHorizon()
        {
            Material ground = MapKit.Surface("Ground", 0.36f, 0.42f, 0.4f);
            var holder = new GameObject("Mountains").transform;
            holder.SetParent(root, false);
            Ridge(holder, ground, -1330f, -EdgeX, -1100f, 3700f);
            Ridge(holder, ground, EdgeX, 1330f, -1100f, 3700f);
            Ridge(holder, ground, -EdgeX, EdgeX, -1100f, EdgeNear);
            Ridge(holder, ground, -EdgeX, EdgeX, EdgeFar, 3700f);

            MountainForest(holder, -EdgeX - 480f, -EdgeX, -600f, EdgeFar + 480f);
            MountainForest(holder, EdgeX, EdgeX + 480f, -600f, EdgeFar + 480f);
            MountainForest(holder, -EdgeX, EdgeX, -600f, EdgeNear);
            MountainForest(holder, -EdgeX, EdgeX, EdgeFar, EdgeFar + 480f);
        }

        private static float RidgeWood(float x, float z) => Step(0.3f, 0.52f, Noise(x, z, 0.008f, 20f));

        /// <summary>Dağ eteklerini örten seyrek ama iri ağaç kartları.</summary>
        private void MountainForest(Transform parent, float x0, float x1, float z0, float z1)
        {
            ArtModel card = ArtLibrary.Model("PineB_lod2");
            if (card == null) return;
            const float tile = 240f;
            for (float tx = x0; tx < x1 - 1f; tx += tile)
            for (float tz = z0; tz < z1 - 1f; tz += tile)
            {
                var parts = new List<CombineInstance>();
                for (int i = 0; i < 330; i++)
                {
                    float x = tx + Range(0f, tile);
                    float z = tz + Range(0f, tile);
                    if (x > x1 || z > z1) continue;
                    float height = RidgeHeight(x, z);
                    if (height > 190f || random.NextDouble() > 0.12 + RidgeWood(x, z) * 0.88) continue;
                    parts.Add(new CombineInstance
                    {
                        mesh = card.Mesh,
                        transform = Matrix4x4.TRS(new Vector3(x, height - 0.8f, z),
                            Quaternion.Euler(0f, Range(0f, 360f), 0f), Vector3.one * Range(1.1f, 1.9f))
                    });
                }

                if (parts.Count == 0) continue;
                Combined("MountainForest", parts, card.Materials[0], parent).shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private static void Ridge(Transform parent, Material ground, float x0, float x1, float z0, float z1)
        {
            const float cell = 34f;
            const int perTile = 20;
            int columns = Mathf.CeilToInt((x1 - x0) / cell);
            int rows = Mathf.CeilToInt((z1 - z0) / cell);
            float stepX = (x1 - x0) / columns;
            float stepZ = (z1 - z0) / rows;
            for (int c = 0; c < columns; c += perTile)
            for (int r = 0; r < rows; r += perTile)
            {
                int width = Mathf.Min(perTile, columns - c);
                int depth = Mathf.Min(perTile, rows - r);
                var points = new Vector3[width + 1, depth + 1];
                var normals = new Vector3[width + 1, depth + 1];
                var paint = new Color32[width + 1, depth + 1];
                for (int i = 0; i <= width; i++)
                for (int j = 0; j <= depth; j++)
                {
                    float x = x0 + (c + i) * stepX;
                    float z = z0 + (r + j) * stepZ;
                    points[i, j] = new Vector3(x, RidgeHeight(x, z), z);
                    normals[i, j] = new Vector3(RidgeHeight(x - 12f, z) - RidgeHeight(x + 12f, z), 24f,
                        RidgeHeight(x, z - 12f) - RidgeHeight(x, z + 12f)).normalized;
                    // Etekler otlu ve ormanlık, sırtlar ve dik yüzler kayadır.
                    float steep = 1f - normals[i, j].y;
                    float bare = Mathf.Max(Step(0.28f, 0.48f, steep), Step(150f, 260f, points[i, j].y))
                                 * Step(0.35f, 0.65f, Noise(x, z, 0.015f, 60f));
                    paint[i, j] = new Color(0.04f, RidgeWood(x, z) * 0.35f * (1f - bare), bare * 0.85f, 1f);
                }

                var builder = new ProceduralMeshBuilder();
                builder.Grid(ground, points, normals, paint);
                MapKit.MeshObject("Ridge", builder, parent).GetComponent<MeshRenderer>().shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
    }
}
