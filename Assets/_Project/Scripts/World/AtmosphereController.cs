using Joak.Core;
using UnityEngine;

namespace Joak.World
{
    /// <summary>
    /// Güneş ve katmanlı vadi sisi. Özel shader'lar için global değerleri,
    /// URP Lit malzemeler için RenderSettings sisini birlikte günceller.
    /// </summary>
    [ExecuteAlways]
    public sealed class AtmosphereController : MonoBehaviour
    {
        private static readonly int FogColorId = Shader.PropertyToID("_TacticalFogColor");
        private static readonly int FogSunColorId = Shader.PropertyToID("_TacticalFogSunColor");
        private static readonly int FogParamsId = Shader.PropertyToID("_TacticalFogParams");

        private static readonly int SunDirectionId = Shader.PropertyToID("_JoakSunDirection");

        public Light sun;
        public Color fogColor = new Color(0.69f, 0.74f, 0.77f);
        public Color fogSunColor = new Color(0.96f, 0.86f, 0.67f);
        [Range(0f, 0.02f)] public float baseDensity = 0.0022f;
        [Range(0.001f, 0.2f)] public float heightFalloff = 0.035f;
        public float baseHeight;
        [Min(0f)] public float startDistance = 15f;

        private float currentDensity = -1f;
        private float targetMultiplier = 1f;
        private bool subscribed;

        private void OnEnable()
        {
            currentDensity = baseDensity;
            Apply();
        }

        private void Start()
        {
            if (!Application.isPlaying || MissionDirector.Instance == null) return;
            MissionDirector.Instance.PhaseChanged += OnPhaseChanged;
            subscribed = true;
            OnPhaseChanged(MissionDirector.Instance.Phase);
        }

        private void OnDestroy()
        {
            if (subscribed && MissionDirector.Instance != null)
                MissionDirector.Instance.PhaseChanged -= OnPhaseChanged;
        }

        private void OnPhaseChanged(MissionPhase phase)
        {
            switch (phase)
            {
                case MissionPhase.AmbushIntro:
                case MissionPhase.Intervention:
                case MissionPhase.RidgeAssault:
                    targetMultiplier = 1.35f;
                    break;
                case MissionPhase.Briefing:
                    targetMultiplier = 0.7f;
                    break;
                default:
                    targetMultiplier = 1f;
                    break;
            }
        }

        private void Update()
        {
            float target = baseDensity * targetMultiplier;
            currentDensity = Application.isPlaying
                ? Mathf.MoveTowards(currentDensity, target, baseDensity * 0.15f * Time.deltaTime)
                : baseDensity;
            Apply();
        }

        private void Apply()
        {
            float density = currentDensity < 0f ? baseDensity : currentDensity;
            Shader.SetGlobalColor(FogColorId, fogColor.linear);
            Shader.SetGlobalColor(FogSunColorId, fogSunColor.linear);
            Shader.SetGlobalVector(FogParamsId, new Vector4(density, heightFalloff, baseHeight, startDistance));

            if (sun != null) Shader.SetGlobalVector(SunDirectionId, -sun.transform.forward);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.64f, 0.73f, 0.86f);
            RenderSettings.ambientEquatorColor = new Color(0.60f, 0.61f, 0.60f);
            RenderSettings.ambientGroundColor = new Color(0.42f, 0.38f, 0.31f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogDensity = density * 0.9f;
            if (sun != null) RenderSettings.sun = sun;
        }
    }
}
