using System;
using System.IO;
using Joak.AI;
using Joak.Core;
using Joak.Player;
using Joak.UI;
using Joak.Weapons;
using Joak.World;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Joak.EditorTools
{
    /// <summary>
    /// Tek menü komutuyla etiket/katman, URP, Volume, sahne ve Android ayarlarını kurar.
    /// Tekrar çalıştırılabilir: var olan varlıklar yeniden kullanılır.
    /// </summary>
    public static class AutoProjectSetup
    {
        private const string Root = "Assets/_Project";
        private const string Generated = Root + "/Generated";
        private const string RenderingDir = Generated + "/Rendering";
        private const string MaterialDir = Generated + "/Materials";
        private const string DataDir = Generated + "/Data";
        private const string SceneDir = Root + "/Scenes";
        private const string ScenePath = SceneDir + "/Mission.unity";

        private static readonly string[] Tags = { "Squad", "Enemy", "Patrol", "Vehicle", "Cover", "MissionAnchor" };

        private static readonly string[] Layers =
            { "Player", "Squad", "Enemy", "Vehicle", "Cover", "Terrain", "Projectile", "Ragdoll", "Decal", "Interactable" };

        [MenuItem("JOAK/Tek Tıkla Kurulum", priority = 0)]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError("[JOAK] Kurulum için önce Play modundan çıkın.");
                return;
            }

            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            foreach (string directory in new[] { RenderingDir, MaterialDir, DataDir, SceneDir })
                EnsureFolder(directory);

            ConfigureTagsAndLayers();
            ConfigurePhysics();
            ConfigurePlayer();

            AssetBindings bindings = BuildAssets();

            bool buildScene = !File.Exists(ScenePath) || Application.isBatchMode || EditorUtility.DisplayDialog(
                "JOAK Kurulum", "Görev sahnesi zaten var. Yeniden oluşturulsun mu?", "Yeniden oluştur", "Koru");
            if (buildScene) BuildScene(bindings);

            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[JOAK] Kurulum tamamlandı. Sahne: {ScenePath}");
        }

        internal static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        // ---------------------------------------------------------------- Etiket, katman, fizik

        private static SerializedObject LoadSettings(string path)
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(path);
            return assets.Length > 0 && assets[0] != null ? new SerializedObject(assets[0]) : null;
        }

        private static void ConfigureTagsAndLayers()
        {
            SerializedObject manager = LoadSettings("ProjectSettings/TagManager.asset");
            if (manager == null)
            {
                Debug.LogError("[JOAK] TagManager.asset açılamadı.");
                return;
            }

            SerializedProperty tags = manager.FindProperty("tags");
            foreach (string tag in Tags)
            {
                bool exists = false;
                for (int i = 0; i < tags.arraySize; i++)
                    exists |= tags.GetArrayElementAtIndex(i).stringValue == tag;
                if (exists) continue;
                tags.InsertArrayElementAtIndex(tags.arraySize);
                tags.GetArrayElementAtIndex(tags.arraySize - 1).stringValue = tag;
            }

            SerializedProperty layers = manager.FindProperty("layers");
            foreach (string layer in Layers)
            {
                bool exists = false;
                for (int i = 0; i < layers.arraySize; i++)
                    exists |= layers.GetArrayElementAtIndex(i).stringValue == layer;
                if (exists) continue;

                int free = -1;
                for (int i = 6; i < layers.arraySize && free < 0; i++)
                    if (string.IsNullOrEmpty(layers.GetArrayElementAtIndex(i).stringValue)) free = i;

                if (free < 0) Debug.LogWarning($"[JOAK] Boş katman yok: {layer}");
                else layers.GetArrayElementAtIndex(free).stringValue = layer;
            }

            manager.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Ignore(string first, string second)
        {
            int a = LayerMask.NameToLayer(first);
            int b = LayerMask.NameToLayer(second);
            if (a >= 0 && b >= 0) Physics.IgnoreLayerCollision(a, b, true);
        }

        private static void ConfigurePhysics()
        {
            Ignore("Projectile", "Projectile");
            foreach (string layer in Layers) Ignore("Decal", layer);
            Ignore("Ragdoll", "Player");
            Ignore("Ragdoll", "Squad");
            Ignore("Ragdoll", "Enemy");
        }

        // ---------------------------------------------------------------- Android Player Settings

        private static void ConfigurePlayer()
        {
            NamedBuildTarget android = NamedBuildTarget.Android;

            PlayerSettings.companyName = "JOAK";
            PlayerSettings.productName = "Sisli Viraj Operasyonu";
            PlayerSettings.SetApplicationIdentifier(android, "com.sisliviraj.operasyon");
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetManagedStrippingLevel(android, ManagedStrippingLevel.Low);
            PlayerSettings.SetMobileMTRendering(android, true);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)35;
            PlayerSettings.Android.renderOutsideSafeArea = true;
            PlayerSettings.Android.optimizedFramePacing = true;

            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android,
                new[] { GraphicsDeviceType.Vulkan, GraphicsDeviceType.OpenGLES3 });

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;

            // Hem eski Input API'si (geri tuşu, jiroskop) hem de Input System açık olsun.
            SerializedObject project = LoadSettings("ProjectSettings/ProjectSettings.asset");
            SerializedProperty handler = project?.FindProperty("activeInputHandler");
            if (handler != null && handler.intValue != 2 && handler.intValue != 0)
            {
                handler.intValue = 2;
                project.ApplyModifiedPropertiesWithoutUndo();
                Debug.LogWarning("[JOAK] Giriş ayarı değişti: Unity Editor'ı bir kez yeniden başlatın.");
            }
        }

        // ---------------------------------------------------------------- Render varlıkları

        private static AssetBindings BuildAssets()
        {
            UniversalRendererData basic = GetOrCreateRenderer("Renderer_Basic", false);
            UniversalRendererData full = GetOrCreateRenderer("Renderer_SSAO", true);

            UniversalRenderPipelineAsset low = GetOrCreatePipeline("URP_Low", basic, 0.75f, 1, 45f, 1, 1024, false);
            UniversalRenderPipelineAsset medium = GetOrCreatePipeline("URP_Medium", basic, 0.85f, 2, 70f, 2, 1024, true);
            UniversalRenderPipelineAsset high = GetOrCreatePipeline("URP_High", full, 1f, 4, 110f, 3, 2048, true);

            GraphicsSettings.defaultRenderPipeline = high;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = high;
            }

            QualitySettings.SetQualityLevel(current, true);

            string dialoguePath = DataDir + "/DialogueLibrary.asset";
            var dialogue = AssetDatabase.LoadAssetAtPath<DialogueLibrary>(dialoguePath);
            if (dialogue == null)
            {
                dialogue = ScriptableObject.CreateInstance<DialogueLibrary>();
                dialogue.FillWithDefaults();
                AssetDatabase.CreateAsset(dialogue, dialoguePath);
            }

            string bindingsPath = DataDir + "/AssetBindings.asset";
            var bindings = AssetDatabase.LoadAssetAtPath<AssetBindings>(bindingsPath);
            if (bindings == null)
            {
                bindings = ScriptableObject.CreateInstance<AssetBindings>();
                AssetDatabase.CreateAsset(bindings, bindingsPath);
            }

            bindings.lowPipeline = low;
            bindings.mediumPipeline = medium;
            bindings.highPipeline = high;
            bindings.volumeProfile = GetOrCreateVolumeProfile();
            bindings.art = ArtSetup.Build(DataDir + "/ArtLibrary.asset");
            bindings.glassHudMaterial = GetOrCreateMaterial("GlassHUD", "JOAK/UI/GlassHUD");
            bindings.bulletDecalMaterial = GetOrCreateMaterial("BulletDecal", "JOAK/BulletDecal");
            bindings.rotorBlurMaterial = GetOrCreateMaterial("RotorBlur", "JOAK/RotorBlur");
            bindings.dialogue = dialogue;
            bindings.particleMaterial = GetOrCreateMaterial("Particle", "JOAK/SoftParticle");
            bindings.flashMaterial = GetOrCreateMaterial("MuzzleFlash", "JOAK/SoftParticle");
            if (bindings.flashMaterial != null)
                bindings.flashMaterial.SetFloat("_DstBlend", (float)BlendMode.One);
            bindings.surfaceMaterial = GetOrCreateMaterial("Surface", "Universal Render Pipeline/Lit");
            EditorUtility.SetDirty(bindings);
            AssetDatabase.SaveAssets();
            return bindings;
        }

        private static UniversalRendererData GetOrCreateRenderer(string name, bool ambientOcclusion)
        {
            string path = $"{RenderingDir}/{name}.asset";
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<UniversalRendererData>();
                data.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>(
                    "Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
                AssetDatabase.CreateAsset(data, path);
#if !UNITY_6000_0_OR_NEWER
                ResourceReloader.ReloadAllNullIn(data, "Packages/com.unity.render-pipelines.universal");
#endif
                EditorUtility.SetDirty(data);
            }

            if (ambientOcclusion) AddAmbientOcclusion(data);
            return data;
        }

        private static void AddAmbientOcclusion(UniversalRendererData data)
        {
            // SSAO sınıfı URP içinde internal olduğu için tür adıyla oluşturulur.
            Type type = Type.GetType(
                "UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion, Unity.RenderPipelines.Universal.Runtime");
            if (type == null)
            {
                Debug.LogWarning("[JOAK] SSAO türü bulunamadı; renderer SSAO'suz bırakıldı.");
                return;
            }

            foreach (ScriptableRendererFeature existing in data.rendererFeatures)
                if (existing != null && existing.GetType() == type) return;

            var feature = (ScriptableRendererFeature)ScriptableObject.CreateInstance(type);
            feature.name = "SSAO";
            AssetDatabase.AddObjectToAsset(feature, data);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string _, out long localId);

            var serialized = new SerializedObject(data);
            SerializedProperty features = serialized.FindProperty("m_RendererFeatures");
            SerializedProperty map = serialized.FindProperty("m_RendererFeatureMap");
            features.arraySize++;
            features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = feature;
            map.arraySize++;
            map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;

            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(data);
        }

        private static UniversalRenderPipelineAsset GetOrCreatePipeline(string name, UniversalRendererData renderer,
            float renderScale, int msaa, float shadowDistance, int cascades, int shadowResolution, bool softShadows)
        {
            string path = $"{RenderingDir}/{name}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
            if (asset == null)
            {
                asset = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(asset, path);
            }

            asset.renderScale = renderScale;
            asset.msaaSampleCount = msaa;
            asset.shadowDistance = shadowDistance;
            asset.shadowCascadeCount = cascades;
            asset.supportsHDR = true;
            asset.useSRPBatcher = true;
            asset.supportsCameraDepthTexture = true;

            var serialized = new SerializedObject(asset);
            SetBool(serialized, "m_MainLightShadowsSupported", true);
            SetBool(serialized, "m_SoftShadowsSupported", softShadows);
            SetInt(serialized, "m_MainLightShadowmapResolution", shadowResolution);
            SetInt(serialized, "m_AdditionalLightsRenderingMode", (int)LightRenderingMode.PerPixel);
            SetInt(serialized, "m_AdditionalLightsPerObjectLimit", 4);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static void SetBool(SerializedObject target, string property, bool value)
        {
            SerializedProperty found = target.FindProperty(property);
            if (found != null) found.boolValue = value;
        }

        private static void SetInt(SerializedObject target, string property, int value)
        {
            SerializedProperty found = target.FindProperty(property);
            if (found != null) found.intValue = value;
        }

        internal static Material GetOrCreateMaterial(string name, string shaderName)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null)
            {
                Debug.LogError($"[JOAK] Shader bulunamadı: {shaderName}");
                return null;
            }

            if (ShaderUtil.ShaderHasError(shader))
                Debug.LogError($"[JOAK] Shader derleme hatası veriyor: {shaderName}");

            string path = $"{MaterialDir}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = shader;
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static VolumeProfile GetOrCreateVolumeProfile()
        {
            string path = RenderingDir + "/MissionVolume.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }

            Tonemapping tonemapping = GetOrAdd<Tonemapping>(profile);
            tonemapping.mode.Override(TonemappingMode.ACES);

            Bloom bloom = GetOrAdd<Bloom>(profile);
            bloom.threshold.Override(1.25f);
            bloom.intensity.Override(0.3f);
            bloom.scatter.Override(0.62f);

            ColorAdjustments color = GetOrAdd<ColorAdjustments>(profile);
            color.postExposure.Override(0.3f);
            color.contrast.Override(8f);
            color.saturation.Override(4f);

            SplitToning toning = GetOrAdd<SplitToning>(profile);
            toning.shadows.Override(new Color(0.42f, 0.48f, 0.56f));
            toning.highlights.Override(new Color(0.58f, 0.52f, 0.44f));
            toning.balance.Override(10f);

            Vignette vignette = GetOrAdd<Vignette>(profile);
            vignette.intensity.Override(0.22f);
            vignette.smoothness.Override(0.45f);

            EditorUtility.SetDirty(profile);
            return profile;
        }

        private static T GetOrAdd<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet(out T component)) return component;
            component = profile.Add<T>();
            component.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(component, profile);
            return component;
        }

        // ---------------------------------------------------------------- Sahne

        private static void BuildScene(AssetBindings bindings)
        {
            // Yeni sahne açılınca kullanılmayan varlık referansları düşebilir; yoldan yeniden yükle.
            string bindingsPath = AssetDatabase.GetAssetPath(bindings);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            bindings = AssetDatabase.LoadAssetAtPath<AssetBindings>(bindingsPath);

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.93f, 0.81f);
            sun.intensity = 2.5f;
            sun.shadows = LightShadows.Soft;
            sun.shadowNormalBias = 0.5f;
            sun.transform.rotation = Quaternion.Euler(35f, -35f, 0f);

            RenderSettings.skybox = ArtSetup.SkyMaterial();
            Cubemap reflection = ArtSetup.SkyReflection();
            if (reflection != null)
            {
                RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
                RenderSettings.customReflectionTexture = reflection;
                RenderSettings.reflectionIntensity = 0.9f;
            }

            var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = 60f;
            camera.nearClipPlane = 0.15f;
            camera.farClipPlane = 1400f;
            camera.allowHDR = true;
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.backgroundColor = new Color(0.66f, 0.74f, 0.82f);
            camera.transform.SetPositionAndRotation(new Vector3(0f, 3.5f, -14f), Quaternion.Euler(8f, 0f, 0f));
            cameraObject.AddComponent<AudioListener>();
            UniversalAdditionalCameraData cameraData = camera.GetUniversalAdditionalCameraData();
            cameraData.renderPostProcessing = true;

            var volume = new GameObject("Global Volume").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = bindings.volumeProfile;

            var systems = new GameObject("[Systems]");
            var manager = systems.AddComponent<GameManager>();
            systems.AddComponent<MissionDirector>();
            systems.AddComponent<AudioManager>();
            systems.AddComponent<HapticsManager>();
            systems.AddComponent<PoolManager>();
            systems.AddComponent<RadioDialogueSystem>();
            systems.AddComponent<Ballistics>();
            systems.AddComponent<SquadCommanderAI>();
            cameraObject.AddComponent<TPSCameraController>();
            var atmosphere = systems.AddComponent<AtmosphereController>();
            atmosphere.sun = sun;

            var serialized = new SerializedObject(manager);
            serialized.FindProperty("bindings").objectReferenceValue = bindings;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Transform world = new GameObject("[World]").transform;
            Anchor(world, AnchorId.BaseParking, new Vector3(0f, 0f, 0f), 8f, MissionSignal.None);
            Anchor(world, AnchorId.BaseExit, new Vector3(0f, 0f, 60f), 10f, MissionSignal.None);
            Anchor(world, AnchorId.HighwayStraight, new Vector3(60f, 0f, 700f), 30f, MissionSignal.ReachedOpenHighway);
            Anchor(world, AnchorId.FogApproach, new Vector3(20f, 6f, 1700f), 35f, MissionSignal.ReachedFogZone);
            Anchor(world, AnchorId.AmbushCurve, new Vector3(0f, 18f, 2300f), 30f, MissionSignal.ConvoyArrived);
            Anchor(world, AnchorId.PatrolVan, new Vector3(2f, 18f, 2318f), 8f, MissionSignal.ReturnedToPatrolVan);
            Anchor(world, AnchorId.LandingZone, new Vector3(-4f, 18f, 2285f), 12f, MissionSignal.None);
            Anchor(world, AnchorId.RidgeLine, new Vector3(38f, 30f, 2330f), 15f, MissionSignal.None);
            Anchor(world, AnchorId.DepotYard, new Vector3(70f, 42f, 2370f), 18f, MissionSignal.ReachedDepotYard);
            Anchor(world, AnchorId.DepotInterior, new Vector3(82f, 42f, 2385f), 6f, MissionSignal.EnteredDepot);

            var spawn = new GameObject("PlayerSpawn");
            spawn.transform.SetParent(world, false);
            spawn.transform.position = new Vector3(0f, 0.05f, -3f);
            spawn.AddComponent<PlayerSpawner>();

            var mission = new GameObject("MissionMap");
            mission.transform.SetParent(world, false);
            mission.AddComponent<ProceduralMissionMapBuilder>();
            mission.AddComponent<MissionPopulator>();
            mission.AddComponent<CinematicDirector>();
            systems.AddComponent<TacticalHUDController>();

            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        private static void Anchor(Transform parent, AnchorId id, Vector3 position, float radius, MissionSignal signal)
        {
            var anchorObject = new GameObject("Anchor_" + id) { tag = "MissionAnchor" };
            anchorObject.SetActive(false);
            anchorObject.transform.SetParent(parent, false);
            anchorObject.transform.position = position;
            var anchor = anchorObject.AddComponent<MissionAnchor>();
            anchor.id = id;
            anchor.radius = radius;
            anchor.arrivalSignal = signal;
            anchorObject.SetActive(true);
        }
    }
}
