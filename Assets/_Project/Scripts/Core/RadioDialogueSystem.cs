using System;
using System.Collections.Generic;
using UnityEngine;

namespace Joak.Core
{
    /// <summary>
    /// Sıralı replik oynatıcı: telsiz açma/kapama sesi, altyazı olayları ve seslendirme yuvası.
    /// Zaman ölçeğine bağlıdır; oyun duraklatılınca durur.
    /// </summary>
    public sealed class RadioDialogueSystem : MonoBehaviour
    {
        public static RadioDialogueSystem Instance { get; private set; }

        public event Action<DialogueLine> LineStarted;
        public event Action<DialogueLine> LineFinished;

        [SerializeField] private float radioLeadIn = 0.18f;
        [SerializeField] private float gapBetweenLines = 0.25f;

        private readonly Queue<DialogueLine> queue = new Queue<DialogueLine>();
        private readonly Dictionary<string, DialogueLine> byId = new Dictionary<string, DialogueLine>();

        private enum State { Idle, LeadIn, Speaking, Gap }

        private State state = State.Idle;
        private DialogueLine current;
        private float timer;
        private AudioSource voiceSource;
        private GUIStyle subtitleStyle;

        public bool IsBusy => state != State.Idle || queue.Count > 0;
        /// <summary>HUD kendi altyazısını çiziyorsa true yapar.</summary>
        public bool ExternalSubtitles { get; set; }
        public DialogueLine CurrentLine => state == State.Speaking ? current : null;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;
            voiceSource = gameObject.AddComponent<AudioSource>();
            voiceSource.playOnAwake = false;
            voiceSource.spatialBlend = 0f;
        }

        private void Start()
        {
            var bindings = GameManager.Instance != null ? GameManager.Instance.Bindings : null;
            EnsureLoaded(bindings != null ? bindings.dialogue : null);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void EnsureLoaded(DialogueLibrary library)
        {
            if (byId.Count > 0) return;

            // Varsayılanlar önce yüklenir; asset'teki satırlar aynı kimliği ezer.
            foreach (var line in DialogueLibrary.CreateDefaultLines()) byId[line.id] = line;
            if (library == null || library.lines == null) return;
            foreach (var line in library.lines)
                if (line != null && !string.IsNullOrEmpty(line.id)) byId[line.id] = line;
        }

        public void Enqueue(string id)
        {
            if (byId.Count == 0)
            {
                var bindings = GameManager.Instance != null ? GameManager.Instance.Bindings : null;
                EnsureLoaded(bindings != null ? bindings.dialogue : null);
            }

            if (id != null && byId.TryGetValue(id, out var line)) queue.Enqueue(line);
            else Debug.LogWarning($"[Radio] Bilinmeyen replik: {id}");
        }

        public void EnqueueSequence(IEnumerable<string> ids)
        {
            if (ids == null) return;
            foreach (var id in ids) Enqueue(id);
        }

        public void Clear()
        {
            queue.Clear();
            if (voiceSource != null) voiceSource.Stop();
            if (state == State.Speaking && current != null) LineFinished?.Invoke(current);
            current = null;
            state = State.Idle;
        }

        private void Update()
        {
            if (state == State.Idle)
            {
                if (queue.Count > 0) Begin(queue.Dequeue());
                return;
            }

            timer -= Time.deltaTime;
            if (timer > 0f) return;

            switch (state)
            {
                case State.LeadIn:
                    Speak();
                    break;
                case State.Speaking:
                    if (current.overRadio) PlayCue(Sfx.RadioClose);
                    LineFinished?.Invoke(current);
                    state = State.Gap;
                    timer = gapBetweenLines;
                    break;
                case State.Gap:
                    current = null;
                    state = State.Idle;
                    break;
            }
        }

        private void Begin(DialogueLine line)
        {
            current = line;
            if (line.overRadio)
            {
                PlayCue(Sfx.RadioOpen);
                state = State.LeadIn;
                timer = radioLeadIn;
            }
            else
            {
                Speak();
            }
        }

        private void Speak()
        {
            state = State.Speaking;
            timer = current.ResolveDuration();
            if (current.voice != null)
            {
                voiceSource.volume = GameManager.Instance != null ? GameManager.Instance.Settings.voiceVolume : 1f;
                voiceSource.clip = current.voice;
                voiceSource.Play();
            }

            LineStarted?.Invoke(current);
        }

        private static void PlayCue(Sfx cue)
        {
            if (AudioManager.Instance != null) AudioManager.Instance.Play2D(cue, 0.6f);
        }

        /// <summary>HUD altyazı bileşeni abone değilken kullanılan yedek altyazı.</summary>
        private void OnGUI()
        {
            if (ExternalSubtitles || state != State.Speaking || current == null) return;

            if (subtitleStyle == null)
            {
                subtitleStyle = new GUIStyle(GUI.skin.box)
                {
                    alignment = TextAnchor.MiddleCenter,
                    wordWrap = true,
                    richText = true
                };
                subtitleStyle.normal.textColor = Color.white;
            }

            subtitleStyle.fontSize = Mathf.Max(14, Screen.height / 36);
            float width = Screen.width * 0.6f;
            var content = new GUIContent($"<color=#FFC640><b>{current.speaker}:</b></color> {current.text}");
            float height = subtitleStyle.CalcHeight(content, width) + 12f;
            GUI.Box(new Rect((Screen.width - width) * 0.5f, Screen.height * 0.8f - height * 0.5f, width, height),
                content, subtitleStyle);
        }
    }
}
