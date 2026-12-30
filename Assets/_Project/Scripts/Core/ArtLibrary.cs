using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace Joak.Core
{
    /// <summary>
    /// Art klasöründeki modeller (.bytes) ve onlara ait hazır malzemeler. Kurulum
    /// komutu doldurur; boşsa oyun prosedürel şekillerle çalışmaya devam eder.
    /// </summary>
    public sealed class ArtLibrary : ScriptableObject
    {
        public TextAsset[] models = Array.Empty<TextAsset>();
        public Material[] materials = Array.Empty<Material>();

        private readonly Dictionary<string, TextAsset> modelIndex = new Dictionary<string, TextAsset>();
        private readonly Dictionary<string, Material> materialIndex = new Dictionary<string, Material>();
        private static readonly Dictionary<string, ArtModel> cache = new Dictionary<string, ArtModel>();

        public static ArtLibrary Current
        {
            get
            {
                AssetBindings bindings = GameManager.Instance != null ? GameManager.Instance.Bindings : null;
                return bindings != null ? bindings.art : null;
            }
        }

        private void Index()
        {
            if (modelIndex.Count > 0 || models == null) return;
            foreach (TextAsset model in models)
                if (model != null) modelIndex[model.name] = model;
            if (materials == null) return;
            foreach (Material material in materials)
                if (material != null) materialIndex[material.name] = material;
        }

        /// <summary>Hazır malzeme; yoksa null.</summary>
        public static Material Surface(string name)
        {
            ArtLibrary library = Current;
            if (library == null) return null;
            library.Index();
            return library.materialIndex.TryGetValue(name, out Material material) ? material : null;
        }

        /// <summary>Model; yoksa null. Aynı model sahnede tek mesh olarak paylaşılır.</summary>
        public static ArtModel Model(string name)
        {
            if (cache.TryGetValue(name, out ArtModel model) && model.Mesh != null) return model;
            ArtLibrary library = Current;
            if (library == null) return null;
            library.Index();
            if (!library.modelIndex.TryGetValue(name, out TextAsset asset)) return null;

            try
            {
                model = ArtModel.Read(name, asset.bytes);
            }
            catch (Exception exception) when (exception is FormatException || exception is ArgumentException)
            {
                Debug.LogError($"[JOAK] Model okunamadı: {name} ({exception.Message})");
                return null;
            }

            cache[name] = model;
            return model;
        }

        /// <summary>
        /// Modeli ayrıntı düzeyleriyle birlikte yerleştirir (ad, ad_lod1, ad_lod2).
        /// cuts: her düzeyin ekran yüksekliği eşiği.
        /// </summary>
        public static GameObject Place(string name, Transform parent, params float[] cuts)
        {
            ArtModel first = Model(name);
            if (first == null) return null;
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);

            var levels = new List<LOD>();
            for (int i = 0; i < Mathf.Max(1, cuts.Length); i++)
            {
                ArtModel model = i == 0 ? first : Model(name + "_lod" + i);
                if (model == null)
                {
                    // Son düzey yoksa eldeki en kaba model görünürlük sınırına kadar kullanılır.
                    if (levels.Count > 0)
                    {
                        LOD last = levels[levels.Count - 1];
                        last.screenRelativeTransitionHeight = cuts[i];
                        levels[levels.Count - 1] = last;
                    }

                    continue;
                }

                var part = new GameObject(i == 0 ? "Mesh" : "Mesh_lod" + i);
                part.transform.SetParent(root.transform, false);
                part.AddComponent<MeshFilter>().sharedMesh = model.Mesh;
                var renderer = part.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = model.Materials;
                if (i > 1) renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                levels.Add(new LOD(i < cuts.Length ? cuts[i] : 0.01f, new Renderer[] { renderer }));
            }

            if (cuts.Length > 0)
            {
                var group = root.AddComponent<LODGroup>();
                group.SetLODs(levels.ToArray());
                group.RecalculateBounds();
            }

            return root;
        }
    }

    /// <summary>
    /// Tools/ArtPipeline/export.py biçiminin okuyucusu: "JART", başlık uzunluğu, JSON
    /// başlık, köşe dizileri, alt mesh indeksleri. Eksenler Unity'ye göre yazılmıştır.
    /// </summary>
    public sealed class ArtModel
    {
        [Serializable]
        public sealed class Bone
        {
            public string name;
            public int parent;
            public float[] local;
            public float[] bind;
        }

#pragma warning disable 0649 // alanları JsonUtility doldurur
        [Serializable]
        private sealed class Header
        {
            public int vertexCount;
            public int[] indexCounts;
            public string[] materials;
            public bool skinned;
            public Bone[] bones;
        }
#pragma warning restore 0649

        public Mesh Mesh { get; private set; }
        public Material[] Materials { get; private set; }
        public Bone[] Bones { get; private set; }

        public static ArtModel Read(string name, byte[] data)
        {
            if (data == null || data.Length < 8 || data[0] != 'J' || data[1] != 'A' || data[2] != 'R' || data[3] != 'T')
                throw new FormatException("beklenmeyen biçim");
            int headerLength = BitConverter.ToInt32(data, 4);
            var header = JsonUtility.FromJson<Header>(Encoding.UTF8.GetString(data, 8, headerLength));
            int offset = 8 + headerLength;
            int count = header.vertexCount;

            T[] Take<T>(int length) where T : struct
            {
                int bytes = length * Marshal.SizeOf<T>();
                T[] result = MemoryMarshal.Cast<byte, T>(new ReadOnlySpan<byte>(data, offset, bytes)).ToArray();
                offset += bytes;
                return result;
            }

            var mesh = new Mesh { name = name };
            if (count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = Take<Vector3>(count);
            mesh.normals = Take<Vector3>(count);
            mesh.uv = Take<Vector2>(count);
            mesh.colors32 = Take<Color32>(count);

            if (header.skinned)
            {
                byte[] indices = Take<byte>(count * 4);
                Vector4[] weights = Take<Vector4>(count);
                var bound = new BoneWeight[count];
                for (int i = 0; i < count; i++)
                    bound[i] = new BoneWeight
                    {
                        boneIndex0 = indices[i * 4], boneIndex1 = indices[i * 4 + 1],
                        boneIndex2 = indices[i * 4 + 2], boneIndex3 = indices[i * 4 + 3],
                        weight0 = weights[i].x, weight1 = weights[i].y, weight2 = weights[i].z, weight3 = weights[i].w
                    };
                mesh.boneWeights = bound;
                var poses = new Matrix4x4[header.bones.Length];
                for (int i = 0; i < poses.Length; i++)
                    for (int cell = 0; cell < 16; cell++)
                        poses[i][cell / 4, cell % 4] = header.bones[i].bind[cell];
                mesh.bindposes = poses;
            }

            // Aynı malzemeyi kullanan parçalar tek çizim çağrısında toplanır.
            var names = new List<string>();
            var triangles = new List<List<int>>();
            for (int i = 0; i < header.indexCounts.Length; i++)
            {
                string material = header.materials[Mathf.Min(i, header.materials.Length - 1)];
                int slot = names.IndexOf(material);
                if (slot < 0)
                {
                    slot = names.Count;
                    names.Add(material);
                    triangles.Add(new List<int>());
                }

                triangles[slot].AddRange(Take<int>(header.indexCounts[i]));
            }

            mesh.subMeshCount = triangles.Count;
            for (int i = 0; i < triangles.Count; i++) mesh.SetTriangles(triangles[i], i);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();

            var materials = new Material[names.Count];
            for (int i = 0; i < materials.Length; i++) materials[i] = ArtLibrary.Surface(names[i]);
            return new ArtModel { Mesh = mesh, Materials = materials, Bones = header.bones };
        }
    }
}
