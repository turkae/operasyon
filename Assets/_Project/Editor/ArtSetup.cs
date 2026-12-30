using System.Collections.Generic;
using System.IO;
using Joak.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Joak.EditorTools
{
    /// <summary>
    /// Art klasörünü oyuna bağlar: doku içe aktarma ayarları, her model için malzeme ve
    /// ArtLibrary varlığı. Malzemeler burada oluşturulduğu için shader varyantları APK'da kalır.
    /// Dosya adları: X_d renk, X_n normal, X_m maske (R metal, G AO, A pürüzsüzlük).
    /// </summary>
    internal static class ArtSetup
    {
        public const string TextureDir = "Assets/_Project/Art/Textures";
        private const string MeshDir = "Assets/_Project/Art/Meshes";
        private const string Stamp = "joak-art-1";
        private const float LeafCutoff = 0.4f;

        private static readonly HashSet<string> Characters = new HashSet<string>
            { "Commander", "Operator", "Patrol", "HostileA", "HostileB", "HostileC" };

        // ---------------------------------------------------------------- Doku ayarları

        private static bool IsCutout(string name) =>
            name.EndsWith("_Far_d") || name == "PineNeedles_d" || name == "Shrub_d" || name == "Grass_d" || name == "Road_d";

        public static void Configure(TextureImporter importer)
        {
            string name = Path.GetFileNameWithoutExtension(importer.assetPath);
            bool sky = name == "Sky";
            bool reflection = name == "SkyReflection";
            bool normal = name.EndsWith("_n");
            bool cutout = IsCutout(name);

            importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = !normal && !name.EndsWith("_m");
            importer.isReadable = false;
            importer.alphaIsTransparency = cutout;
            importer.maxTextureSize = 2048;
            importer.anisoLevel = name.StartsWith("Ground") || name.StartsWith("Road") || name.StartsWith("Yard") ? 6 : 2;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Bilinear;
            importer.mipmapEnabled = !sky;
            importer.npotScale = sky ? TextureImporterNPOTScale.None : TextureImporterNPOTScale.ToNearest;

            if (cutout)
            {
                // Uzak mip'lerde yaprakların erimemesi için kesim oranı korunur.
                importer.mipMapsPreserveCoverage = name != "Road_d";
                importer.alphaTestReferenceValue = LeafCutoff;
            }

            if (sky) importer.wrapModeV = TextureWrapMode.Clamp;
            if (name.StartsWith("Road_")) importer.wrapModeU = TextureWrapMode.Clamp;
            if (name.EndsWith("_Far_d")) importer.wrapMode = TextureWrapMode.Clamp;

            if (reflection)
            {
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.textureShape = TextureImporterShape.TextureCube;
                settings.generateCubemap = TextureImporterGenerateCubemap.Cylindrical;
                settings.cubemapConvolution = TextureImporterCubemapConvolution.Specular;
                settings.seamlessCubemap = true;
                importer.SetTextureSettings(settings);
            }

            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android",
                overridden = true,
                maxTextureSize = 2048,
                format = sky || cutout && name.EndsWith("_Far_d") ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.ASTC_6x6,
                compressionQuality = 50
            });
            importer.userData = Stamp;
        }

        /// <summary>İlk içe aktarma eklenti derlenmeden yapıldıysa ayarları şimdi uygular.</summary>
        private static void ConfigureTextures()
        {
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (string guid in AssetDatabase.FindAssets("t:Texture", new[] { TextureDir }))
                {
                    var importer = AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid)) as TextureImporter;
                    if (importer == null || importer.userData == Stamp) continue;
                    Configure(importer);
                    importer.SaveAndReimport();
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
        }

        private static Texture2D Texture(string name)
        {
            foreach (string extension in new[] { ".jpg", ".png" })
            {
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TextureDir}/{name}{extension}");
                if (texture != null) return texture;
            }

            return null;
        }

        // ---------------------------------------------------------------- Malzemeler

        private static Material Lit(string name, string textures, float smoothness, float tile = 0f, Color? tint = null)
        {
            Material material = AutoProjectSetup.GetOrCreateMaterial(name, "Universal Render Pipeline/Lit");
            if (material == null) return null;
            Texture2D albedo = Texture(textures + "_d");
            Texture2D normal = Texture(textures + "_n");
            Texture2D mask = Texture(textures + "_m");
            if (albedo == null) Debug.LogError($"[JOAK] Doku bulunamadı: {textures}_d");

            material.SetTexture("_BaseMap", albedo);
            material.SetColor("_BaseColor", tint ?? Color.white);
            material.SetTexture("_BumpMap", normal);
            material.SetFloat("_BumpScale", 1f);
            CoreUtils.SetKeyword(material, "_NORMALMAP", normal != null);
            material.SetTexture("_MetallicGlossMap", mask);
            CoreUtils.SetKeyword(material, "_METALLICSPECGLOSSMAP", mask != null);
            material.SetTexture("_OcclusionMap", mask);
            CoreUtils.SetKeyword(material, "_OCCLUSIONMAP", mask != null);
            material.SetFloat("_OcclusionStrength", 1f);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", mask != null ? 1f : smoothness);
            // Döşenen yüzeylerde doku koordinatı metredir.
            material.SetTextureScale("_BaseMap", tile > 0f ? Vector2.one / tile : Vector2.one);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material Foliage(string name, float wind, float translucency)
        {
            Material material = AutoProjectSetup.GetOrCreateMaterial(name, "JOAK/Foliage");
            if (material == null) return null;
            Texture2D texture = Texture(name + "_d");
            if (texture == null) Debug.LogError($"[JOAK] Doku bulunamadı: {name}_d");
            material.SetTexture("_BaseMap", texture);
            material.SetFloat("_Cutoff", LeafCutoff);
            material.SetFloat("_Wind", wind);
            material.SetFloat("_Translucency", translucency);
            material.renderQueue = (int)RenderQueue.AlphaTest;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material Ground(string name, bool rock)
        {
            Material material = AutoProjectSetup.GetOrCreateMaterial(name, "JOAK/Ground");
            if (material == null) return null;
            foreach (string layer in new[] { "Grass", "Forest", "Soil", "Rock" })
            {
                material.SetTexture($"_{layer}Map", Texture($"Ground{layer}_d"));
                material.SetTexture($"_{layer}Normal", Texture($"Ground{layer}_n"));
            }

            material.SetFloat("_RockBase", rock ? 1f : 0f);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material Road()
        {
            Material material = Lit("Road", "Road", 0.24f);
            if (material == null) return null;
            material.SetFloat("_AlphaClip", 1f);
            material.SetFloat("_Cutoff", 0.5f);
            material.EnableKeyword("_ALPHATEST_ON");
            material.SetOverrideTag("RenderType", "TransparentCutout");
            material.renderQueue = (int)RenderQueue.AlphaTest;
            return material;
        }

        public static Material SkyMaterial()
        {
            Material material = AutoProjectSetup.GetOrCreateMaterial("Sky", "JOAK/PhotoSky");
            if (material == null) return null;
            material.SetTexture("_MainTex", Texture("Sky"));
            EditorUtility.SetDirty(material);
            return material;
        }

        public static Cubemap SkyReflection() =>
            AssetDatabase.LoadAssetAtPath<Cubemap>(TextureDir + "/SkyReflection.png");

        // ---------------------------------------------------------------- Kitaplık

        public static ArtLibrary Build(string path)
        {
            ConfigureTextures();

            var materials = new List<Material>
            {
                Ground("Ground", false),
                Ground("Rock", true),
                Road(),
                Lit("Bark", "Bark", 0.08f),
                Lit("Concrete", "Concrete", 0.16f, 4f),
                Lit("Facade", "Concrete", 0.2f, 4f, new Color(0.6f, 0.62f, 0.66f)),
                Lit("Yard", "Yard", 0.22f, 8f),
                Lit("Sheet", "Sheet", 0.38f, 2f),
                Lit("Planks", "Planks", 0.14f, 1.5f),
                Lit("City", "City", 0.2f, 12f),
                Foliage("PineNeedles", 0.07f, 0.45f),
                Foliage("Shrub", 0.05f, 0.5f),
                Foliage("Grass", 0.06f, 0.6f),
                Foliage("PineA_Far", 0f, 0.3f),
                Foliage("PineB_Far", 0f, 0.3f),
                Foliage("PineC_Far", 0f, 0.3f)
            };

            // Geri kalan her renk dokusu, aynı addaki modelin malzemesidir.
            var known = new HashSet<string>();
            foreach (Material material in materials)
                if (material != null) known.Add(material.name);
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { TextureDir }))
            {
                string name = Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(guid));
                if (!name.EndsWith("_d") || name.StartsWith("Ground")) continue;
                name = name.Substring(0, name.Length - 2);
                if (known.Add(name)) materials.Add(Lit(name, name, Characters.Contains(name) ? 0.18f : 0.3f));
            }

            var models = new List<TextAsset>();
            foreach (string guid in AssetDatabase.FindAssets("t:TextAsset", new[] { MeshDir }))
            {
                var model = AssetDatabase.LoadAssetAtPath<TextAsset>(AssetDatabase.GUIDToAssetPath(guid));
                if (model != null) models.Add(model);
            }

            var library = AssetDatabase.LoadAssetAtPath<ArtLibrary>(path);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<ArtLibrary>();
                AssetDatabase.CreateAsset(library, path);
            }

            materials.RemoveAll(material => material == null);
            library.models = models.ToArray();
            library.materials = materials.ToArray();
            EditorUtility.SetDirty(library);
            if (models.Count == 0) Debug.LogError($"[JOAK] Model bulunamadı: {MeshDir}");
            Debug.Log($"[JOAK] Sanat kitaplığı: {models.Count} model, {materials.Count} malzeme.");
            return library;
        }
    }

    /// <summary>Dokular ilk içe aktarmada doğru ayarla gelsin (iki kez sıkıştırma olmasın).</summary>
    internal sealed class ArtTextureImport : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (assetPath.StartsWith(ArtSetup.TextureDir)) ArtSetup.Configure((TextureImporter)assetImporter);
        }
    }
}
