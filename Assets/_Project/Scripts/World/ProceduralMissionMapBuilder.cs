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
            BuildHorizon();
            Physics.SyncTransforms();
        }

        private float Range(float min, float max) => min + (float)random.NextDouble() * (max - min);

        // ---------------------------------------------------------------- Arazi

        private static bool ActionArea(float x, float z) =>
            (Mathf.Abs(x) < 80f && z > -90f && z < 90f) || (x > -100f && x < 150f && z > 2190f && z < 2470f);

        private void BuildTerrain()
        {
            Material[] materials =
            {
                MapKit.Paint(0.30f, 0.36f, 0.17f), // 0 çimen
                MapKit.Paint(0.37f, 0.39f, 0.20f), // 1 kuru çimen
                MapKit.Paint(0.62f, 0.31f, 0.18f), // 2 kızıl toprak
                MapKit.Paint(0.36f, 0.24f, 0.14f), // 3 sürülmüş tarla
                MapKit.Paint(0.45f, 0.30f, 0.18f), // 4 tarla karığı
                MapKit.Paint(0.55f, 0.47f, 0.34f), // 5 çakıl / toprak
                MapKit.Paint(0.36f, 0.37f, 0.37f), // 6 karargah betonu
                MapKit.Paint(0.38f, 0.42f, 0.45f)  // 7 kayalık
            };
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
                Chunk(terrain, materials, x0, z0, cell, action || distance < 120f);
            }
        }

        private static int Zone(float x, float z, float height)
        {
            float offset = x - MissionLayout.RoadX(z);
            float distance = Mathf.Abs(offset);
            float noise = Mathf.PerlinNoise(x * 0.09f + 5f, z * 0.09f);

            if (x > -31f && x < 31f && z > -36f && z < 31f) return 6;
            if (x > 55f && x < 109f && z > 2345f && z < 2415f) return 5;
            if (distance < 8.5f) return 5;

            if (MissionLayout.AmbushWeight(z) > 0.5f)
            {
                if (offset > 0f && x < 125f) return noise > 0.68f ? 1 : 2;
                if (offset < -8f && offset > -17f && z > 2265f && z < 2305f) return 5;
                if (offset < -17f && offset > -75f) return Mathf.Repeat(x, 6f) < 3f ? 3 : 4;
            }

            if (distance > 100f && height > MissionLayout.RoadY(z) + 28f) return 7;
            return noise > 0.55f ? 1 : 0;
        }

        private static Vector3 Normal(float x, float z, float step) => new Vector3(
            MissionLayout.Height(x - step, z) - MissionLayout.Height(x + step, z), 2f * step,
            MissionLayout.Height(x, z - step) - MissionLayout.Height(x, z + step)).normalized;

        private void Chunk(Transform parent, Material[] materials, float x0, float z0, float cell, bool collide)
        {
            int cells = Mathf.RoundToInt(ChunkSize / cell);
            var builder = new ProceduralMeshBuilder();
            var points = new Vector3[cells + 1, cells + 1];
            var normals = new Vector3[cells + 1, cells + 1];
            for (int i = 0; i <= cells; i++)
            for (int j = 0; j <= cells; j++)
            {
                points[i, j] = MissionLayout.Ground(x0 + i * cell, z0 + j * cell);
                normals[i, j] = Normal(points[i, j].x, points[i, j].z, cell);
            }

            for (int i = 0; i < cells; i++)
            for (int j = 0; j < cells; j++)
            {
                Vector3 middle = (points[i, j] + points[i + 1, j + 1]) * 0.5f;
                Vector3 normal = (normals[i, j] + normals[i + 1, j + 1]).normalized;
                builder.Quad(materials[Zone(middle.x, middle.z, middle.y)],
                    points[i, j], points[i, j + 1], points[i + 1, j + 1], points[i + 1, j], normal);
            }

            // Farklı çözünürlükteki parçaların arasında boşluk görünmesin.
            Vector3 drop = Vector3.down * 3f;
            for (int i = 0; i < cells; i++)
            {
                Skirt(builder, materials[0], points[i, 0], points[i + 1, 0], drop, Vector3.back);
                Skirt(builder, materials[0], points[i, cells], points[i + 1, cells], drop, Vector3.forward);
                Skirt(builder, materials[0], points[0, i], points[0, i + 1], drop, Vector3.left);
                Skirt(builder, materials[0], points[cells, i], points[cells, i + 1], drop, Vector3.right);
            }

            GameObject chunk = MapKit.MeshObject("Chunk", builder, parent);
            if (!collide) return;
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
            Material asphalt = MapKit.Paint(0.13f, 0.135f, 0.145f, 0.2f);
            Material yellow = MapKit.Paint(0.85f, 0.66f, 0.08f);
            Material white = MapKit.Paint(0.82f, 0.82f, 0.8f);

            for (float z = 30f; z < MissionLayout.RoadEnd; z += 160f)
            {
                float end = Mathf.Min(MissionLayout.RoadEnd, z + 160f);
                var builder = new ProceduralMeshBuilder();
                Ribbon(builder, asphalt, z, end, 0f, MissionLayout.RoadHalfWidth * 2f, 0f);
                Ribbon(builder, yellow, z, end, -0.18f, 0.13f, 0.012f);
                Ribbon(builder, yellow, z, end, 0.18f, 0.13f, 0.012f);
                Ribbon(builder, white, z, end, -5.6f, 0.14f, 0.012f);
                Ribbon(builder, white, z, end, 5.6f, 0.14f, 0.012f);
                MapKit.MeshObject("Road", builder, root);
            }
        }

        private void BuildGuardrails()
        {
            Material steel = MapKit.Paint(0.62f, 0.65f, 0.68f, 0.45f);
            for (int side = -1; side <= 1; side += 2)
            for (float z = 160f; z < 2180f; z += 120f)
            {
                var builder = new ProceduralMeshBuilder();
                float end = Mathf.Min(2180f, z + 120f);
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

        // ---------------------------------------------------------------- Karargah

        private void BuildBase()
        {
            Material concrete = MapKit.Paint(0.55f, 0.54f, 0.51f);
            Material wire = MapKit.Paint(0.25f, 0.27f, 0.28f, 0.4f);

            Wall(concrete, wire, new Vector3(-31f, 0f, -36f), new Vector3(31f, 0f, -36f));
            Wall(concrete, wire, new Vector3(-31f, 0f, -36f), new Vector3(-31f, 0f, 31f));
            Wall(concrete, wire, new Vector3(31f, 0f, -36f), new Vector3(31f, 0f, 31f));
            Wall(concrete, wire, new Vector3(-31f, 0f, 31f), new Vector3(-9f, 0f, 31f));
            Wall(concrete, wire, new Vector3(9f, 0f, 31f), new Vector3(31f, 0f, 31f));

            Building(new Vector3(0f, 0f, -28f), new Vector3(34f, 15f, 10f));
            Material blue = MapKit.Paint(0.08f, 0.2f, 0.42f, 0.25f);
            MapKit.Container(root, new Vector3(-25f, 0f, -8f), 0f, blue.color, null);
            MapKit.Container(root, new Vector3(-25f, 0f, 0f), 0f, blue.color, null);
            MapKit.Container(root, new Vector3(-25f, 2.6f, -4f), 0f, blue.color * 0.85f, null);
            MapKit.Container(root, new Vector3(25f, 0f, -10f), 0f, blue.color, null);
            MapKit.Sign(root, new Vector3(15f, 0f, 24f), 180f, "JANDARMA", new Color(0.05f, 0.18f, 0.42f), 5f);

            for (int i = 0; i < 4; i++)
            {
                MapKit.JerseyBarrier(root, new Vector3(-11f, 0f, 14f + i * 3f), 90f);
                MapKit.JerseyBarrier(root, new Vector3(11f, 0f, 14f + i * 3f), 90f);
            }
        }

        private void Wall(Material concrete, Material wire, Vector3 from, Vector3 to)
        {
            Vector3 step = to - from;
            float yaw = Mathf.Atan2(step.x, step.z) * Mathf.Rad2Deg + 90f;
            MapKit.Block(root, concrete, (from + to) * 0.5f, new Vector3(step.magnitude, 2.4f, 0.4f), yaw);
            MapKit.Fence(root, wire, from + Vector3.up * 2.4f, to + Vector3.up * 2.4f, 0.9f);
        }

        private void Building(Vector3 position, Vector3 size)
        {
            var builder = new ProceduralMeshBuilder();
            Material body = MapKit.Paint(0.17f, 0.18f, 0.2f, 0.2f);
            Material glass = MapKit.Paint(0.22f, 0.34f, 0.44f, 0.8f);
            Material trim = MapKit.Paint(0.38f, 0.39f, 0.4f);
            builder.Box(body, new Vector3(0f, size.y * 0.5f, 0f), size);
            builder.Box(trim, new Vector3(0f, size.y + 0.2f, 0f), new Vector3(size.x + 0.6f, 0.4f, size.z + 0.6f));
            for (int floor = 0; floor < 4; floor++)
            for (int i = 0; i < 10; i++)
                builder.Box(glass, new Vector3(-size.x * 0.45f + i * size.x * 0.1f, 2f + floor * 3.4f, size.z * 0.5f + 0.02f),
                    new Vector3(1.7f, 1.6f, 0.06f));
            BlockLettering.Add(builder, MapKit.Paint(0.92f, 0.92f, 0.9f), "JANDARMA",
                new Vector3(0f, size.y - 0.7f, size.z * 0.5f + 0.08f), Quaternion.Euler(0f, 180f, 0f), 9f);
            GameObject target = MapKit.MeshObject("HeadquartersBuilding", builder, root);
            target.transform.position = position;
            MapKit.Collide(target, new Vector3(0f, size.y * 0.5f, 0f), size, SurfaceKind.Ground, "Default");
        }

        // ---------------------------------------------------------------- Yol kenarı ve pusu virajı

        private void BuildRoadside()
        {
            var green = new Color(0.03f, 0.32f, 0.16f);
            float[] at = { 260f, 880f, 1500f };
            string[] text = { "YUVA 12", "VADİ 8", "VİRAJ 2" };
            for (int i = 0; i < at.Length; i++)
                MapKit.Sign(root, MissionLayout.RoadPoint(at[i], 9f), 0f, text[i], green, 4.5f);
            MapKit.Sign(root, MissionLayout.RoadPoint(2185f, 8.5f), 0f, "50", new Color(0.93f, 0.93f, 0.9f), 1.8f);
        }

        private void BuildAmbush()
        {
            Material wood = MapKit.Paint(0.4f, 0.27f, 0.14f);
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
            Material silo = MapKit.Paint(0.7f, 0.72f, 0.74f, 0.45f);
            for (int i = 0; i < 3; i++)
            {
                var builder = new ProceduralMeshBuilder();
                builder.Tube(silo, Vector3.zero, Vector3.up * 24f, 4f, 4f, 16);
                builder.Tube(silo, Vector3.up * 24f, Vector3.up * 27f, 4f, 0.4f, 16);
                MapKit.MeshObject("Silo", builder, root).transform.position =
                    MissionLayout.Ground(-105f - i * 10f, 2255f + i * 6f);
            }

            // Uzak şehir
            Material[] city = { MapKit.Paint(0.62f, 0.62f, 0.63f), MapKit.Paint(0.52f, 0.55f, 0.6f), MapKit.Paint(0.66f, 0.58f, 0.5f) };
            var skyline = new ProceduralMeshBuilder();
            for (int i = 0; i < 90; i++)
            {
                float x = Range(-370f, -230f);
                float z = Range(2180f, 2520f);
                float height = Range(6f, 26f);
                skyline.Box(city[i % city.Length], new Vector3(x, MissionLayout.Height(x, z) + height * 0.5f - 1f, z),
                    new Vector3(Range(6f, 14f), height, Range(6f, 14f)));
            }

            MapKit.MeshObject("City", skyline, root);

            // Yamaç kayaları: hem siper hem doku
            Material rock = MapKit.Paint(0.46f, 0.4f, 0.35f);
            for (int i = 0; i < 40; i++)
            {
                float x = Range(13f, 52f);
                float z = Range(2262f, 2400f);
                Rock(rock, MissionLayout.Ground(x, z), Range(0.7f, 1.7f));
            }

            Rock(rock, MissionLayout.Ground(12f, 2303f), 1.4f);
            Rock(rock, MissionLayout.Ground(-9.5f, 2296f), 1.1f);
        }

        private static Vector3 Offset(float z, float lateral)
        {
            Vector3 point = MissionLayout.RoadPoint(z, lateral);
            point.y = MissionLayout.Height(point.x, point.z);
            return point;
        }

        private void Rock(Material material, Vector3 position, float size)
        {
            var builder = new ProceduralMeshBuilder();
            builder.Ellipsoid(material, new Vector3(0f, size * 0.35f, 0f), new Vector3(size, size * 0.75f, size * 0.85f), 7, 5);
            GameObject rock = MapKit.MeshObject("Rock", builder, root);
            rock.transform.SetPositionAndRotation(position, Quaternion.Euler(Range(-8f, 8f), Range(0f, 360f), Range(-8f, 8f)));
            MapKit.Collide(rock, new Vector3(0f, size * 0.45f, 0f), new Vector3(size * 1.6f, size * 1.1f, size * 1.4f),
                SurfaceKind.Ground);
        }

        // ---------------------------------------------------------------- Depo kampı

        private void BuildDepot()
        {
            Warehouse(new Vector3(86f, 42f, 2388f), 22f, 16f, 5.5f);

            MapKit.Container(root, new Vector3(64f, 42f, 2387f), 20f, new Color(0.16f, 0.3f, 0.17f), "SVK 116");
            MapKit.Container(root, new Vector3(101f, 42f, 2368f), 0f, new Color(0.16f, 0.3f, 0.17f), "SVK 204");

            var drum = new Color(0.5f, 0.1f, 0.06f);
            var blue = new Color(0.08f, 0.2f, 0.42f);
            MapKit.Barrels(root, new Vector3(66f, 42f, 2366f), 4, drum);
            MapKit.Barrels(root, new Vector3(75f, 42f, 2372f), 3, blue);
            MapKit.Barrels(root, new Vector3(92f, 42f, 2364f), 4, drum);
            MapKit.Barrels(root, new Vector3(84f, 42f, 2358f), 2, blue);
            MapKit.Barrels(root, new Vector3(94f, 42f, 2392f), 4, drum);
            MapKit.Barrels(root, new Vector3(78f, 42f, 2386f), 2, blue);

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
            Material plank = MapKit.Paint(0.46f, 0.33f, 0.2f);
            MapKit.Block(root, plank, new Vector3(61f, 42f, 2402f), new Vector3(4f, 2.6f, 4f), 0f, SurfaceKind.Wood);
            MapKit.Block(root, MapKit.Paint(0.3f, 0.12f, 0.09f), new Vector3(61f, 44.6f, 2402f), new Vector3(4.8f, 0.3f, 4.8f), 0f, SurfaceKind.Wood);
        }

        /// <summary>Oluklu sac depo; güney cephesinde geniş kapı açıklığı.</summary>
        private void Warehouse(Vector3 center, float width, float depth, float height)
        {
            Material sheet = MapKit.Paint(0.36f, 0.45f, 0.54f, 0.35f);
            Material rib = MapKit.Paint(0.28f, 0.36f, 0.45f, 0.3f);
            Material floor = MapKit.Paint(0.3f, 0.3f, 0.29f);
            float halfWidth = width * 0.5f;
            float halfDepth = depth * 0.5f;
            const float door = 7f;

            void WallPart(Vector3 offset, Vector3 size)
            {
                var builder = new ProceduralMeshBuilder();
                builder.Box(sheet, Vector3.zero, size);
                bool alongX = size.x > size.z;
                float length = alongX ? size.x : size.z;
                for (float p = -length * 0.5f + 0.4f; p < length * 0.5f; p += 0.8f)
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

            var shell = new ProceduralMeshBuilder();
            shell.Box(rib, new Vector3(0f, height + 0.15f, 0f), new Vector3(width + 1f, 0.3f, depth + 1f));
            shell.Box(floor, new Vector3(0f, 0.01f, 0f), new Vector3(width - 0.3f, 0.02f, depth - 0.3f));
            MapKit.MeshObject("WarehouseRoof", shell, root).transform.position = center;

            Material crate = MapKit.Paint(0.5f, 0.36f, 0.18f);
            MapKit.Block(root, crate, center + new Vector3(-6f, 0f, 2f), new Vector3(2.2f, 1.2f, 1.4f), 12f, SurfaceKind.Wood);
            MapKit.Block(root, crate, center + new Vector3(5f, 0f, -1f), new Vector3(1.6f, 1.6f, 1.6f), -20f, SurfaceKind.Wood);
            MapKit.Block(root, crate, center + new Vector3(1f, 0f, 4f), new Vector3(3f, 1.1f, 1.2f), 0f, SurfaceKind.Wood);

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
            var tree = new GameObject("Pine");
            tree.transform.SetParent(root, false);
            tree.transform.SetPositionAndRotation(position + Vector3.down * 0.15f, Quaternion.Euler(0f, Range(0f, 360f), 0f));
            tree.transform.localScale = Vector3.one * scale;
            tree.AddComponent<MeshFilter>().sharedMesh = pineMesh;
            var renderer = tree.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = pineMaterials;
            var lod = tree.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(0.015f, new Renderer[] { renderer }) });
            lod.RecalculateBounds();

            if (!collide) return;
            var trunk = tree.AddComponent<CapsuleCollider>();
            trunk.radius = 0.25f;
            trunk.height = 4f;
            trunk.center = new Vector3(0f, 2f, 0f);
            tree.AddComponent<SurfaceTag>().kind = SurfaceKind.Wood;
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
            CreatePine();

            for (int i = 0; i < 900; i++)
            {
                float z = Range(-80f, 2650f);
                float side = i % 2 == 0 ? 1f : -1f;
                float x = MissionLayout.RoadX(z) + side * Range(12f, 90f);
                if (Clear(x, z)) Pine(MissionLayout.Ground(x, z), Range(0.8f, 1.5f), false);
            }

            // Çamlık sırt: sık ve çarpışmalı
            for (int i = 0; i < 170; i++)
            {
                float x = Range(16f, 56f);
                float z = Range(2245f, 2440f);
                if (Clear(x, z)) Pine(MissionLayout.Ground(x, z), Range(0.9f, 1.4f), true);
            }

            for (int i = 0; i < 40; i++)
            {
                float x = Range(-60f, 60f);
                float z = i % 2 == 0 ? Range(-70f, -45f) : Range(40f, 90f);
                if (Mathf.Abs(x) > 14f || z < 0f) Pine(MissionLayout.Ground(x, z), Range(0.9f, 1.6f), false);
            }
        }

        private void BuildHorizon()
        {
            Material near = MapKit.Paint(0.3f, 0.37f, 0.42f);
            Material far = MapKit.Paint(0.45f, 0.53f, 0.61f);
            var builder = new ProceduralMeshBuilder();
            for (float z = -400f; z < 3100f; z += 170f)
            for (int side = -1; side <= 1; side += 2)
            {
                var position = new Vector3(side * Range(430f, 520f), -10f, z + Range(-60f, 60f));
                builder.Tube(side > 0 ? near : far, position, position + Vector3.up * Range(90f, 190f),
                    Range(140f, 220f), 4f, 7, false);
            }

            MapKit.MeshObject("Mountains", builder, root);
        }
    }
}
