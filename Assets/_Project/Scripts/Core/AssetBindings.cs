using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Joak.Core
{
    /// <summary>
    /// Harici model, ses ve render varlıkları için bağlantı yuvaları.
    /// Boş bırakılan her ses yuvası için AudioManager sesi prosedürel üretir.
    /// </summary>
    [CreateAssetMenu(menuName = "JOAK/Asset Bindings", fileName = "AssetBindings")]
    public sealed class AssetBindings : ScriptableObject
    {
        [Serializable]
        public struct SfxBinding
        {
            public Sfx id;
            public AudioClip clip;
        }

        [Serializable]
        public struct LoopBinding
        {
            public LoopSound id;
            public AudioClip clip;
        }

        [Header("Karakter Prefabları (isteğe bağlı)")]
        public GameObject commanderPrefab;
        public GameObject operatorPrefab;
        public GameObject patrolSoldierPrefab;
        public GameObject[] enemyPrefabs;

        [Header("Araç Prefabları (isteğe bağlı)")]
        public GameObject armoredCarrierPrefab;
        public GameObject patrolVanPrefab;
        public GameObject pickupPrefab;
        public GameObject helicopterPrefab;

        [Header("Silah ve Dünya Prefabları (isteğe bağlı)")]
        public GameObject battleRiflePrefab;
        public GameObject assaultRiflePrefab;
        public GameObject pistolPrefab;
        public GameObject warehousePrefab;
        public GameObject pineTreePrefab;

        [Header("Ses (boşsa prosedürel)")]
        public SfxBinding[] sfx;
        public LoopBinding[] loops;

        [Header("Render")]
        public UniversalRenderPipelineAsset lowPipeline;
        public UniversalRenderPipelineAsset mediumPipeline;
        public UniversalRenderPipelineAsset highPipeline;
        public VolumeProfile volumeProfile;
        public Material glassHudMaterial;
        public Material bulletDecalMaterial;
        public Material rotorBlurMaterial;
        public Material particleMaterial;
        public Material flashMaterial;
        [Tooltip("Prosedürel karakter ve silahların temel URP Lit malzemesi.")]
        public Material surfaceMaterial;

        [Header("Modeller")]
        public ArtLibrary art;

        [Header("Diyalog")]
        public DialogueLibrary dialogue;

        public AudioClip FindSfx(Sfx id)
        {
            if (sfx == null) return null;
            foreach (var binding in sfx)
                if (binding.id == id && binding.clip != null) return binding.clip;
            return null;
        }

        public AudioClip FindLoop(LoopSound id)
        {
            if (loops == null) return null;
            foreach (var binding in loops)
                if (binding.id == id && binding.clip != null) return binding.clip;
            return null;
        }
    }
}
