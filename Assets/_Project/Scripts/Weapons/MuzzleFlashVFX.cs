using Joak.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Joak.Weapons
{
    /// <summary>Kısa ömürlü namlu alevi: çapraz düzlemler ve dinamik nokta ışık.</summary>
    public sealed class MuzzleFlashVFX : MonoBehaviour
    {
        private const float Duration = 0.045f;
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private Transform visual;
        private Light flash;
        private float remaining;
        private float size = 0.3f;

        public void Configure(float flashSize)
        {
            size = flashSize;
            Build();
            flash.range = Mathf.Max(1f, flashSize * 16f);
        }

        private void Build()
        {
            if (visual != null) return;

            visual = new GameObject("Flash").transform;
            visual.SetParent(transform, false);

            Material material = GameManager.Instance != null && GameManager.Instance.Bindings != null
                ? GameManager.Instance.Bindings.flashMaterial
                : null;
            if (material == null) material = CombatVfx.ParticleMaterial;

            var block = new MaterialPropertyBlock();
            block.SetColor(ColorId, new Color(1f, 0.72f, 0.3f, 1f));

            // İki boylamasına düzlem ve bir ön düzlem.
            Quaternion[] rotations = { Quaternion.Euler(0f, 90f, 0f), Quaternion.Euler(90f, 90f, 0f), Quaternion.identity };
            for (int i = 0; i < rotations.Length; i++)
            {
                var plane = new GameObject("Plane" + i);
                plane.transform.SetParent(visual, false);
                plane.transform.localRotation = rotations[i];
                plane.transform.localPosition = new Vector3(0f, 0f, i < 2 ? 0.45f : 0.1f);
                plane.transform.localScale = i < 2 ? new Vector3(1.2f, 0.5f, 1f) : new Vector3(0.7f, 0.7f, 1f);
                plane.AddComponent<MeshFilter>().sharedMesh = CombatVfx.Quad;
                var renderer = plane.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.SetPropertyBlock(block);
            }

            flash = gameObject.AddComponent<Light>();
            flash.type = LightType.Point;
            flash.color = new Color(1f, 0.7f, 0.35f);
            flash.intensity = 4f;
            flash.shadows = LightShadows.None;

            flash.enabled = false;
            visual.gameObject.SetActive(false);
        }

        public void Play()
        {
            Build();
            remaining = Duration;
            visual.localScale = Vector3.one * size * Random.Range(0.8f, 1.25f);
            visual.localRotation = Quaternion.Euler(0f, 0f, Random.value * 360f);
            visual.gameObject.SetActive(true);
            flash.enabled = size > 0.1f;
        }

        private void Update()
        {
            if (remaining <= 0f) return;
            remaining -= Time.deltaTime;
            if (remaining > 0f) return;
            visual.gameObject.SetActive(false);
            flash.enabled = false;
        }

        private void OnDisable()
        {
            remaining = 0f;
            if (visual != null) visual.gameObject.SetActive(false);
            if (flash != null) flash.enabled = false;
        }
    }
}
