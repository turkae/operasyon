using Joak.Core;
using Joak.Weapons;
using UnityEngine;

namespace Joak.World
{
    /// <summary>Prosedürel sahne nesneleri için ortak kurucu yardımcılar.</summary>
    public static class MapKit
    {
        public static GameObject MeshObject(string name, ProceduralMeshBuilder builder, Transform parent)
        {
            var target = new GameObject(name);
            target.transform.SetParent(parent, false);
            target.AddComponent<MeshFilter>().sharedMesh = builder.Build(name);
            target.AddComponent<MeshRenderer>().sharedMaterials = builder.Materials;
            return target;
        }

        public static Material Paint(float r, float g, float b, float smoothness = 0.12f) =>
            SurfaceMaterials.Get(new Color(r, g, b), smoothness);

        /// <summary>Dokulu hazır malzeme; kurulum yapılmamışsa düz renk.</summary>
        public static Material Surface(string name, float r, float g, float b, float smoothness = 0.12f)
        {
            Material material = ArtLibrary.Surface(name);
            return material != null ? material : Paint(r, g, b, smoothness);
        }

        /// <summary>Hazır modeli yerleştirir; model yoksa null döner.</summary>
        public static GameObject Model(string name, Transform parent, Vector3 position, float yaw,
            float near = 0.12f, float far = 0.012f)
        {
            GameObject target = ArtLibrary.Place(name + "_Body", parent, near, far);
            if (target != null) target.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            return target;
        }

        private static void SetLayer(GameObject target, string layerName)
        {
            int layer = LayerMask.NameToLayer(layerName);
            if (layer >= 0) target.layer = layer;
        }

        public static BoxCollider Collide(GameObject target, Vector3 center, Vector3 size, SurfaceKind kind,
            string layerName = "Cover")
        {
            var box = target.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
            SetLayer(target, layerName);
            var tag = target.GetComponent<SurfaceTag>();
            if (tag == null) tag = target.AddComponent<SurfaceTag>();
            tag.kind = kind;
            return box;
        }

        /// <summary>Tabanı verilen noktada duran, çarpışmalı tek kutu.</summary>
        public static GameObject Block(Transform parent, Material material, Vector3 basePosition, Vector3 size,
            float yaw, SurfaceKind kind = SurfaceKind.Ground)
        {
            var builder = new ProceduralMeshBuilder();
            builder.Box(material, new Vector3(0f, size.y * 0.5f, 0f), size);
            GameObject target = MeshObject("Block", builder, parent);
            target.transform.SetPositionAndRotation(basePosition, Quaternion.Euler(0f, yaw, 0f));
            Collide(target, new Vector3(0f, size.y * 0.5f, 0f), size, kind);
            return target;
        }

        /// <summary>6 m yük konteyneri. green: depo kampındaki yeşil, numaralı olan.</summary>
        public static void Container(Transform parent, Vector3 position, float yaw, bool green)
        {
            GameObject target = Model(green ? "ContainerGreen" : "ContainerBlue", parent, position, yaw);
            if (target == null)
            {
                Color color = green ? new Color(0.16f, 0.3f, 0.17f) : new Color(0.08f, 0.2f, 0.42f);
                var builder = new ProceduralMeshBuilder();
                Material rib = SurfaceMaterials.Get(color * 0.75f, 0.2f);
                builder.Box(SurfaceMaterials.Get(color, 0.25f), new Vector3(0f, 1.3f, 0f), new Vector3(2.4f, 2.6f, 6f));
                for (int i = -6; i <= 6; i++)
                {
                    builder.Box(rib, new Vector3(1.22f, 1.3f, i * 0.44f), new Vector3(0.05f, 2.4f, 0.18f));
                    builder.Box(rib, new Vector3(-1.22f, 1.3f, i * 0.44f), new Vector3(0.05f, 2.4f, 0.18f));
                }

                target = MeshObject("Container", builder, parent);
                target.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            }

            Collide(target, new Vector3(0f, 1.3f, 0f), new Vector3(2.45f, 2.6f, 6f), SurfaceKind.Metal);
        }

        /// <summary>Palet üzerinde variller.</summary>
        public static void Barrels(Transform parent, Vector3 position, int count, bool red)
        {
            var target = new GameObject("Barrels");
            target.transform.SetParent(parent, false);
            target.transform.position = position;
            string model = red ? "BarrelRed" : "BarrelBlue";
            bool ready = Model("Pallet", target.transform, position, 0f) != null;
            for (int i = 0; ready && i < count; i++)
                Model(model, target.transform, position + BarrelSpot(i, 0.15f), i * 77f + position.x * 13f, 0.03f, 0.008f);

            if (!ready)
            {
                var builder = new ProceduralMeshBuilder();
                Material body = Paint(red ? 0.5f : 0.08f, red ? 0.1f : 0.2f, red ? 0.06f : 0.42f, 0.35f);
                builder.Box(Paint(0.45f, 0.32f, 0.17f), new Vector3(0f, 0.08f, 0f), new Vector3(1.5f, 0.16f, 1.5f));
                for (int i = 0; i < count; i++)
                    builder.Tube(body, BarrelSpot(i, 0.16f), BarrelSpot(i, 1.11f), 0.31f, 0.31f, 12);
                MeshObject("Shape", builder, target.transform);
            }

            Collide(target, new Vector3(0f, 0.56f, 0f), new Vector3(1.4f, 1.12f, 1.4f), SurfaceKind.Metal);
        }

        private static Vector3 BarrelSpot(int i, float y) => new Vector3((i % 2) * 0.68f - 0.34f, y, (i / 2) * 0.68f - 0.34f);

        /// <summary>Çaprazlı ahşap sandık; verilen ölçüye esnetilir.</summary>
        public static void Crate(Transform parent, Vector3 position, Vector3 size, float yaw)
        {
            GameObject target = Model("Crate", parent, position, yaw);
            if (target == null)
            {
                Block(parent, Paint(0.5f, 0.36f, 0.18f), position, size, yaw, SurfaceKind.Wood);
                return;
            }

            target.transform.localScale = size;
            Collide(target, new Vector3(0f, 0.5f, 0f), Vector3.one, SurfaceKind.Wood);
        }

        public static void JerseyBarrier(Transform parent, Vector3 position, float yaw)
        {
            GameObject target = Model("JerseyBarrier", parent, position, yaw);
            if (target == null)
            {
                var builder = new ProceduralMeshBuilder();
                Material concrete = Paint(0.6f, 0.59f, 0.55f);
                builder.Box(concrete, new Vector3(0f, 0.14f, 0f), new Vector3(2.4f, 0.28f, 0.66f));
                builder.Box(concrete, new Vector3(0f, 0.65f, 0f), new Vector3(2.4f, 0.76f, 0.3f));
                            target = MeshObject("JerseyBarrier", builder, parent);
                target.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            }

            Collide(target, new Vector3(0f, 0.52f, 0f), new Vector3(2.4f, 1.05f, 0.5f), SurfaceKind.Ground);
        }

        public static void HayBale(Transform parent, Vector3 position, float yaw)
        {
            GameObject target = Model("HayBale", parent, position, yaw);
            if (target == null)
            {
                var builder = new ProceduralMeshBuilder();
                builder.Tube(Paint(0.72f, 0.58f, 0.24f), new Vector3(-0.7f, 0.65f, 0f), new Vector3(0.7f, 0.65f, 0f),
                    0.65f, 0.65f, 12);
                            target = MeshObject("HayBale", builder, parent);
                target.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            }

            Collide(target, new Vector3(0f, 0.65f, 0f), new Vector3(1.4f, 1.25f, 1.2f), SurfaceKind.Wood);
        }

        /// <summary>Kırmızı hortum makarası römorku.</summary>
        public static void HoseReel(Transform parent, Vector3 position, float yaw)
        {
            GameObject target = Model("HoseReel", parent, position, yaw);
            if (target == null)
            {
                var builder = new ProceduralMeshBuilder();
                Material red = Paint(0.62f, 0.07f, 0.05f, 0.4f);
                Material dark = Paint(0.06f, 0.06f, 0.06f, 0.2f);
                builder.Box(red, new Vector3(0f, 0.45f, 0f), new Vector3(1.5f, 0.14f, 2.2f));
                builder.Tube(dark, new Vector3(-0.55f, 1.15f, 0f), new Vector3(0.55f, 1.15f, 0f), 0.55f, 0.55f, 14);
                builder.Tube(red, new Vector3(-0.66f, 1.15f, 0f), new Vector3(-0.55f, 1.15f, 0f), 0.75f, 0.75f, 14);
                builder.Tube(red, new Vector3(0.55f, 1.15f, 0f), new Vector3(0.66f, 1.15f, 0f), 0.75f, 0.75f, 14);
                builder.Box(red, new Vector3(0f, 0.45f, 1.45f), new Vector3(0.12f, 0.1f, 0.8f));
                builder.Tube(dark, new Vector3(-0.9f, 0.36f, -0.2f), new Vector3(-0.7f, 0.36f, -0.2f), 0.36f, 0.36f, 12);
                builder.Tube(dark, new Vector3(0.7f, 0.36f, -0.2f), new Vector3(0.9f, 0.36f, -0.2f), 0.36f, 0.36f, 12);
                            target = MeshObject("HoseReel", builder, parent);
                target.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            }

            Collide(target, new Vector3(0f, 0.95f, 0f), new Vector3(1.6f, 1.9f, 1.8f), SurfaceKind.Metal);
        }

        /// <summary>Direk ve iki yatay latadan çit.</summary>
        public static void Fence(Transform parent, Material material, Vector3 from, Vector3 to, float height,
            int rails = 2)
        {
            float length = Vector3.Distance(from, to);
            int count = Mathf.Max(1, Mathf.RoundToInt(length / 2.5f));
            var builder = new ProceduralMeshBuilder();
            for (int i = 0; i <= count; i++)
            {
                Vector3 post = Vector3.Lerp(from, to, i / (float)count);
                builder.Box(material, post + Vector3.up * height * 0.5f, rails > 2 ? new Vector3(0.05f, height, 0.05f) : new Vector3(0.12f, height, 0.12f));
                if (i == count) continue;
                Vector3 next = Vector3.Lerp(from, to, (i + 1) / (float)count);
                float thick = rails > 2 ? 0.012f : 0.05f; // sık ve ince sıra: dikenli tel
                for (int rail = 0; rail < rails; rail++)
                {
                    float at = height * Mathf.Lerp(0.95f, rails > 2 ? 0.25f : 0.5f, rail / Mathf.Max(1f, rails - 1f));
                    builder.Tube(material, post + Vector3.up * at, next + Vector3.up * at, thick, thick, 5, false);
                }
            }

            MeshObject("Fence", builder, parent);
        }

        /// <summary>model: tabelanın hazır modeli; yoksa blok harfli levha kurulur.</summary>
        public static void Sign(Transform parent, Vector3 position, float yaw, string model, string text, Color board,
            float width)
        {
            if (Model(model, parent, position, yaw) != null) return;
            var builder = new ProceduralMeshBuilder();
            Material post = Paint(0.4f, 0.42f, 0.44f);
            builder.Box(post, new Vector3(-width * 0.35f, 1.4f, 0f), new Vector3(0.12f, 2.8f, 0.12f));
            builder.Box(post, new Vector3(width * 0.35f, 1.4f, 0f), new Vector3(0.12f, 2.8f, 0.12f));
            builder.Box(SurfaceMaterials.Get(board), new Vector3(0f, 3.3f, 0f), new Vector3(width, 1.4f, 0.1f));
            BlockLettering.Add(builder, board.grayscale > 0.6f ? Paint(0.05f, 0.05f, 0.05f) : Paint(0.95f, 0.95f, 0.92f),
                text, new Vector3(0f, 3.3f, -0.07f), Quaternion.identity, width * 0.8f);
            GameObject target = MeshObject("Sign", builder, parent);
            target.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        }
    }
}
