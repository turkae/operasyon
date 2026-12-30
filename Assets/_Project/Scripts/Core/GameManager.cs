using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Joak.Core
{
    public enum GameState { Playing, Paused, Completed, Failed }

    public enum QualityTier { Low, Medium, High }

    [Serializable]
    public sealed class GameSettings
    {
        public QualityTier quality = QualityTier.High;
        public bool dynamicResolution = true;
        [Range(0f, 1f)] public float masterVolume = 1f;
        [Range(0f, 1f)] public float sfxVolume = 1f;
        [Range(0f, 1f)] public float voiceVolume = 1f;
        public bool haptics = true;
        public bool gyroAim;
        public bool aimAssist = true;
        public bool adsOnHold;
        public bool sprintLock = true;
        public bool floatingJoystick = true;
        public bool commanderMask;
        [Range(0.2f, 3f)] public float lookSensitivity = 1f;
    }

    /// <summary>Oyun durumu, duraklatma, kalıcı ayarlar ve kare hızı yönetimi.</summary>
    [DefaultExecutionOrder(-100)]
    public sealed class GameManager : MonoBehaviour
    {
        private const string SettingsKey = "joak.settings.v1";

        public static GameManager Instance { get; private set; }

        public event Action<GameState> StateChanged;
        public event Action<GameSettings> SettingsChanged;

        [SerializeField] private AssetBindings bindings;
        [SerializeField, Range(0.5f, 1f)] private float minRenderScale = 0.7f;

        private float smoothedFrameTime = 1f / 60f;
        private float scaleTimer;
        private UniversalRenderPipelineAsset activePipeline;
        private float authoredRenderScale = 1f;

        public AssetBindings Bindings => bindings;
        public GameSettings Settings { get; private set; } = new GameSettings();
        public GameState State { get; private set; } = GameState.Playing;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            LoadSettings();
            ApplySettings();
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
            RestorePipelineScale();
            Time.timeScale = 1f;
            AudioListener.pause = false;
            Instance = null;
        }

        private void Update()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.Escape)) TogglePause();
#endif
            UpdateDynamicResolution();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused && State == GameState.Playing) Pause();
        }

        private void LoadSettings()
        {
            var loaded = new GameSettings();
            string json = PlayerPrefs.GetString(SettingsKey, string.Empty);
            if (!string.IsNullOrEmpty(json))
            {
                try { JsonUtility.FromJsonOverwrite(json, loaded); }
                catch (ArgumentException exception) { Debug.LogWarning($"[Ayar] Okunamadı: {exception.Message}"); }
            }

            Settings = loaded;
        }

        public void SaveSettings()
        {
            PlayerPrefs.SetString(SettingsKey, JsonUtility.ToJson(Settings));
            PlayerPrefs.Save();
            ApplySettings();
            SettingsChanged?.Invoke(Settings);
        }

        private void ApplySettings()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = Settings.quality == QualityTier.Low ? 30 : 60;
            AudioListener.volume = Settings.masterVolume;
            QualitySettings.skinWeights = SkinWeights.FourBones;
            QualitySettings.lodBias = Settings.quality == QualityTier.Low ? 0.65f :
                Settings.quality == QualityTier.Medium ? 0.9f : 1.15f;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable;

            if (bindings == null) return;

            UniversalRenderPipelineAsset pipeline =
                Settings.quality == QualityTier.Low ? bindings.lowPipeline :
                Settings.quality == QualityTier.Medium ? bindings.mediumPipeline : bindings.highPipeline;
            if (pipeline == null) return;

            RestorePipelineScale();
            QualitySettings.renderPipeline = pipeline;
            activePipeline = pipeline;
            authoredRenderScale = pipeline.renderScale;
        }

        private void RestorePipelineScale()
        {
            if (activePipeline != null) activePipeline.renderScale = authoredRenderScale;
        }

        private void UpdateDynamicResolution()
        {
            if (activePipeline == null || State != GameState.Playing) return;
            if (!Settings.dynamicResolution)
            {
                activePipeline.renderScale = authoredRenderScale;
                return;
            }

            smoothedFrameTime = Mathf.Lerp(smoothedFrameTime, Time.unscaledDeltaTime, 0.05f);
            scaleTimer += Time.unscaledDeltaTime;
            if (scaleTimer < 1.5f) return;
            scaleTimer = 0f;

            float budget = 1f / Mathf.Max(30, Application.targetFrameRate);
            float scale = activePipeline.renderScale;
            if (smoothedFrameTime > budget * 1.12f) scale -= 0.05f;
            else if (smoothedFrameTime < budget * 1.03f) scale += 0.05f;
            activePipeline.renderScale = Mathf.Clamp(scale, minRenderScale, authoredRenderScale);
        }

        public void TogglePause()
        {
            if (State == GameState.Playing) Pause();
            else if (State == GameState.Paused) Resume();
        }

        public void Pause()
        {
            if (State != GameState.Playing) return;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            SetState(GameState.Paused);
        }

        public void Resume()
        {
            if (State != GameState.Paused) return;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            SetState(GameState.Playing);
        }

        public void HandleMissionCompleted() => SetState(GameState.Completed);

        public void HandleMissionFailed() => SetState(GameState.Failed);

        public void Restart()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private void SetState(GameState state)
        {
            if (State == state) return;
            State = state;
            StateChanged?.Invoke(state);
        }
    }
}
