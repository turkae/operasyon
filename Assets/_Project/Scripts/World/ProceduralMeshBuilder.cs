using System.Collections.Generic;
using UnityEngine;

namespace Joak.World
{
    /// <summary>
    /// Kutu, koni gövde ve elipsoit parçalarını tek mesh'te birleştirir. Malzeme
    /// başına bir alt mesh; her parça tek bir kemiğe bağlanır.
    /// </summary>
    public sealed class ProceduralMeshBuilder
    {
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<Vector2> uvs = new List<Vector2>();
        private readonly List<Color32> colors = new List<Color32>();
        private readonly List<BoneWeight> weights = new List<BoneWeight>();
        private readonly List<Material> materials = new List<Material>();
        private readonly List<List<int>> triangles = new List<List<int>>();

        /// <summary>Sonraki parçaların bağlanacağı kemik.</summary>
        public int Bone { get; set; }

        /// <summary>Sonraki köşelerin rengi (zemin malzemesinde katman ağırlığı).</summary>
        public Color32 Paint { get; set; } = new Color32(255, 255, 255, 255);

        public Material[] Materials => materials.ToArray();

        private List<int> Indices(Material material)
        {
            int index = materials.IndexOf(material);
            if (index < 0)
            {
                index = materials.Count;
                materials.Add(material);
                triangles.Add(new List<int>());
            }

            return triangles[index];
        }

        private int Vertex(Vector3 position, Vector3 normal)
        {
            vertices.Add(position);
            normals.Add(normal);
            colors.Add(Paint);
            uvs.Add(Unwrap(position, normal));
            weights.Add(new BoneWeight { boneIndex0 = Bone, weight0 = 1f });
            return vertices.Count - 1;
        }

        /// <summary>Metre cinsinden kutu izdüşümü; döşenebilir dokular her yüzeyde aynı ölçekte kalır.</summary>
        private static Vector2 Unwrap(Vector3 p, Vector3 n)
        {
            float x = Mathf.Abs(n.x), y = Mathf.Abs(n.y), z = Mathf.Abs(n.z);
            if (y >= x && y >= z) return new Vector2(p.x, p.z);
            return x > z ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y);
        }

        /// <summary>Doku koordinatı elle verilen dörtgen (yol, tabela).</summary>
        public void Quad(Material material, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal,
            Vector2 uvA, Vector2 uvB, Vector2 uvC, Vector2 uvD)
        {
            int start = vertices.Count;
            Quad(material, a, b, c, d, normal);
            uvs[start] = uvA;
            uvs[start + 1] = uvB;
            uvs[start + 2] = uvC;
            uvs[start + 3] = uvD;
        }

        /// <summary>Köşe normalleri paylaşılan düzgün yüzey ızgarası (arazi, dağlar).</summary>
        public void Grid(Material material, Vector3[,] points, Vector3[,] pointNormals, Color32[,] paint)
        {
            int width = points.GetLength(0);
            int depth = points.GetLength(1);
            int start = vertices.Count;
            for (int i = 0; i < width; i++)
            for (int j = 0; j < depth; j++)
            {
                Paint = paint[i, j];
                Vertex(points[i, j], pointNormals[i, j]);
            }

            List<int> list = Indices(material);
            for (int i = 0; i < width - 1; i++)
            for (int j = 0; j < depth - 1; j++)
            {
                int a = start + i * depth + j;
                Triangle(list, a, a + 1, a + depth + 1);
                Triangle(list, a, a + depth + 1, a + depth);
            }
        }

        /// <summary>Sarım yönü verilen normale göre düzeltilir.</summary>
        private void Triangle(List<int> list, int a, int b, int c)
        {
            Vector3 face = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
            bool flip = Vector3.Dot(face, normals[a] + normals[b] + normals[c]) < 0f;
            list.Add(a);
            list.Add(flip ? c : b);
            list.Add(flip ? b : c);
        }

        public void Quad(Material material, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
        {
            List<int> list = Indices(material);
            int i = Vertex(a, normal);
            int j = Vertex(b, normal);
            int k = Vertex(c, normal);
            int l = Vertex(d, normal);
            Triangle(list, i, j, k);
            Triangle(list, i, k, l);
        }

        public void Box(Material material, Vector3 center, Vector3 size, Quaternion rotation)
        {
            Vector3 x = rotation * new Vector3(size.x * 0.5f, 0f, 0f);
            Vector3 y = rotation * new Vector3(0f, size.y * 0.5f, 0f);
            Vector3 z = rotation * new Vector3(0f, 0f, size.z * 0.5f);
            Face(material, center, x, y, z);
            Face(material, center, -x, y, z);
            Face(material, center, y, x, z);
            Face(material, center, -y, x, z);
            Face(material, center, z, x, y);
            Face(material, center, -z, x, y);
        }

        public void Box(Material material, Vector3 center, Vector3 size) =>
            Box(material, center, size, Quaternion.identity);

        private void Face(Material material, Vector3 center, Vector3 outward, Vector3 u, Vector3 v)
        {
            Vector3 origin = center + outward;
            Quad(material, origin - u - v, origin - u + v, origin + u + v, origin + u - v, outward.normalized);
        }

        public void Tube(Material material, Vector3 from, Vector3 to, float fromRadius, float toRadius,
            int sides = 8, bool caps = true)
        {
            Vector3 axis = (to - from).normalized;
            Vector3 side = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            Vector3 other = Vector3.Cross(axis, side);
            List<int> list = Indices(material);
            int start = vertices.Count;

            for (int i = 0; i <= sides; i++)
            {
                float angle = i / (float)sides * Mathf.PI * 2f;
                Vector3 radial = side * Mathf.Cos(angle) + other * Mathf.Sin(angle);
                Vertex(from + radial * fromRadius, radial);
                Vertex(to + radial * toRadius, radial);
                // Doku silindirin çevresine metre ölçeğinde sarılır.
                float around = angle * Mathf.Max(fromRadius, toRadius);
                uvs[uvs.Count - 2] = new Vector2(around, 0f);
                uvs[uvs.Count - 1] = new Vector2(around, Vector3.Distance(from, to));
            }

            for (int i = 0; i < sides; i++)
            {
                int a = start + i * 2;
                Triangle(list, a, a + 1, a + 3);
                Triangle(list, a, a + 3, a + 2);
            }

            if (!caps) return;
            Cap(list, from, -axis, side, other, fromRadius, sides);
            Cap(list, to, axis, side, other, toRadius, sides);
        }

        private void Cap(List<int> list, Vector3 center, Vector3 normal, Vector3 side, Vector3 other,
            float radius, int sides)
        {
            int middle = Vertex(center, normal);
            for (int i = 0; i <= sides; i++)
            {
                float angle = i / (float)sides * Mathf.PI * 2f;
                Vertex(center + (side * Mathf.Cos(angle) + other * Mathf.Sin(angle)) * radius, normal);
            }

            for (int i = 0; i < sides; i++) Triangle(list, middle, middle + 1 + i, middle + 2 + i);
        }

        public void Ellipsoid(Material material, Vector3 center, Vector3 radii, int segments = 10, int rings = 7)
        {
            List<int> list = Indices(material);
            int start = vertices.Count;
            for (int ring = 0; ring <= rings; ring++)
            {
                float latitude = Mathf.PI * ring / rings - Mathf.PI * 0.5f;
                for (int s = 0; s <= segments; s++)
                {
                    float longitude = Mathf.PI * 2f * s / segments;
                    var unit = new Vector3(Mathf.Cos(latitude) * Mathf.Cos(longitude), Mathf.Sin(latitude),
                        Mathf.Cos(latitude) * Mathf.Sin(longitude));
                    var normal = new Vector3(unit.x / radii.x, unit.y / radii.y, unit.z / radii.z).normalized;
                    Vertex(center + Vector3.Scale(unit, radii), normal);
                }
            }

            int stride = segments + 1;
            for (int ring = 0; ring < rings; ring++)
            for (int s = 0; s < segments; s++)
            {
                int a = start + ring * stride + s;
                Triangle(list, a, a + stride, a + stride + 1);
                Triangle(list, a, a + stride + 1, a + 1);
            }
        }

        public Mesh Build(string name, Matrix4x4[] bindposes = null)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            if (vertices.Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.subMeshCount = triangles.Count;
            for (int i = 0; i < triangles.Count; i++) mesh.SetTriangles(triangles[i], i);

            if (bindposes != null)
            {
                mesh.boneWeights = weights.ToArray();
                mesh.bindposes = bindposes;
            }

            foreach (Material material in materials)
            {
                if (material == null || !material.HasProperty("_BumpMap") || material.GetTexture("_BumpMap") == null) continue;
                mesh.RecalculateTangents();
                break;
            }

            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
