using System.Collections.Generic;
using UnityEngine;

namespace Joak.Core
{
    public enum Sfx
    {
        BattleRifleShot,
        AssaultRifleShot,
        PistolShot,
        SuppressedShot,
        SniperShot,
        ShellDrop,
        DryFire,
        Reload,
        ImpactMetal,
        ImpactGlass,
        ImpactDirt,
        Explosion,
        RadioOpen,
        RadioClose,
        UiClick
    }

    public enum LoopSound
    {
        ArmoredEngine,
        Siren,
        HelicopterRotor,
        ForestWind,
        DistantFirefight
    }

    /// <summary>Havuzlanmış tek seferlik sesler ve döngü kaynakları.</summary>
    public sealed class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        [SerializeField, Range(8, 48)] private int voices = 24;

        private readonly Dictionary<Sfx, AudioClip> sfxCache = new Dictionary<Sfx, AudioClip>();
        private readonly Dictionary<LoopSound, AudioClip> loopCache = new Dictionary<LoopSound, AudioClip>();
        private AudioSource[] sources;
        private int cursor;
        private AudioSource wind;
        private AudioSource firefight;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;
            sources = new AudioSource[voices];
            for (int i = 0; i < voices; i++)
            {
                var child = new GameObject("Voice_" + i);
                child.transform.SetParent(transform, false);
                var source = child.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.rolloffMode = AudioRolloffMode.Logarithmic;
                source.minDistance = 6f;
                source.maxDistance = 450f;
                sources[i] = source;
            }
        }

        private void Start()
        {
            // Sentez maliyeti çatışma sırasında değil, açılışta ödenir.
            foreach (Sfx id in System.Enum.GetValues(typeof(Sfx))) GetClip(id);

            wind = CreateLoop(LoopSound.ForestWind, transform, false, 0.25f);
            wind.Play();
            firefight = CreateLoop(LoopSound.DistantFirefight, transform, false, 0f);

            if (MissionDirector.Instance != null)
            {
                MissionDirector.Instance.PhaseChanged += OnPhaseChanged;
                MissionDirector.Instance.ObjectiveChanged += OnObjectiveChanged;
            }
        }

        private void OnDestroy()
        {
            if (MissionDirector.Instance != null)
            {
                MissionDirector.Instance.PhaseChanged -= OnPhaseChanged;
                MissionDirector.Instance.ObjectiveChanged -= OnObjectiveChanged;
            }

            if (Instance == this) Instance = null;
        }

        private void OnPhaseChanged(MissionPhase phase)
        {
            if (phase != MissionPhase.Convoy) SetFirefight(0f);
        }

        private void OnObjectiveChanged(string objective)
        {
            var director = MissionDirector.Instance;
            if (director != null && director.IsWaitingFor(MissionSignal.ConvoyArrived)) SetFirefight(0.7f);
        }

        private void SetFirefight(float volume)
        {
            if (firefight == null) return;
            firefight.volume = volume * SfxVolume;
            if (volume <= 0f) firefight.Stop();
            else if (!firefight.isPlaying) firefight.Play();
        }

        private static float SfxVolume =>
            GameManager.Instance != null ? GameManager.Instance.Settings.sfxVolume : 1f;

        private static AssetBindings Bindings =>
            GameManager.Instance != null ? GameManager.Instance.Bindings : null;

        public AudioClip GetClip(Sfx id)
        {
            if (sfxCache.TryGetValue(id, out AudioClip clip)) return clip;
            clip = Bindings != null ? Bindings.FindSfx(id) : null;
            if (clip == null) clip = ProceduralAudio.Create(id);
            sfxCache[id] = clip;
            return clip;
        }

        public AudioClip GetClip(LoopSound id)
        {
            if (loopCache.TryGetValue(id, out AudioClip clip)) return clip;
            clip = Bindings != null ? Bindings.FindLoop(id) : null;
            if (clip == null) clip = ProceduralAudio.Create(id);
            loopCache[id] = clip;
            return clip;
        }

        public void Play2D(Sfx id, float volume = 1f)
        {
            Emit(id, Vector3.zero, volume, 0f, 0f);
        }

        public void PlayAt(Sfx id, Vector3 position, float volume = 1f, float pitchJitter = 0.05f)
        {
            Emit(id, position, volume, 1f, pitchJitter);
        }

        private void Emit(Sfx id, Vector3 position, float volume, float spatial, float pitchJitter)
        {
            if (sources == null || sources.Length == 0) return;

            AudioSource source = null;
            for (int i = 0; i < sources.Length; i++)
            {
                int index = (cursor + i) % sources.Length;
                if (sources[index] != null && !sources[index].isPlaying)
                {
                    source = sources[index];
                    cursor = (index + 1) % sources.Length;
                    break;
                }
            }

            if (source == null)
            {
                source = sources[cursor];
                cursor = (cursor + 1) % sources.Length;
                if (source == null) return;
                source.Stop();
            }

            source.transform.position = position;
            source.spatialBlend = spatial;
            source.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
            source.volume = Mathf.Clamp01(volume) * SfxVolume;
            source.clip = GetClip(id);
            source.Play();
        }

        /// <summary>Araç, siren ve rotor için döngü kaynağı oluşturur; Play çağrısı sahibine aittir.</summary>
        public AudioSource CreateLoop(LoopSound id, Transform parent, bool spatial = true, float volume = 1f)
        {
            var child = new GameObject("Loop_" + id);
            child.transform.SetParent(parent != null ? parent : transform, false);
            var source = child.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.clip = GetClip(id);
            source.volume = volume * SfxVolume;
            source.spatialBlend = spatial ? 1f : 0f;
            source.dopplerLevel = id == LoopSound.HelicopterRotor || id == LoopSound.Siren ? 1f : 0.2f;
            source.minDistance = id == LoopSound.HelicopterRotor ? 25f : 8f;
            source.maxDistance = id == LoopSound.HelicopterRotor ? 900f : 300f;
            return source;
        }
    }
}
