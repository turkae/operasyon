using System;
using System.Collections.Generic;
using UnityEngine;

namespace Joak.Core
{
    public enum MissionPhase
    {
        None,
        AmbushIntro,
        Briefing,
        Convoy,
        Intervention,
        RidgeAssault,
        DepotRaid,
        Regroup,
        Evacuation,
        Complete,
        Failed
    }

    /// <summary>Oynanış sistemlerinin görev akışına bildirdiği olaylar.</summary>
    public enum MissionSignal
    {
        None,
        SquadOrderedToBoard,
        SquadBoarded,
        ReachedOpenHighway,
        ReachedFogZone,
        ConvoyArrived,
        SquadDismounted,
        RoadHostilesCleared,
        SurvivorRescued,
        RidgeCleared,
        ReachedDepotYard,
        DepotYardCleared,
        EnteredDepot,
        DepotCleared,
        ReturnedToPatrolVan,
        PlayingDeadNeutralized,
        RadioCallPressed,
        HelicopterLanded,
        WoundedLoaded,
        HelicopterDeparted
    }

    [Serializable]
    public struct MissionResult
    {
        public int enemiesNeutralized;
        public int personnelRescued;
        public int personnelTotal;
        public int squadCasualties;
        public float durationSeconds;
    }

    /// <summary>
    /// Dokuz aşamalı görevin durum makinesi. Her aşama sıralı adımlardan oluşur;
    /// adım ya bir sinyal bekler ya da replikleri bitince kendiliğinden ilerler.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class MissionDirector : MonoBehaviour
    {
        private sealed class Step
        {
            public MissionPhase phase;
            public string objective;
            public string[] lines;
            public MissionSignal signal;
            public int count = 1;
            public float minSeconds;
        }

        public static MissionDirector Instance { get; private set; }

        public const int SquadSize = 11;
        public const int PersonnelToRescue = 3;

        public event Action<MissionPhase> PhaseChanged;
        public event Action<string> ObjectiveChanged;
        public event Action<MissionSignal> SignalReceived;
        public event Action<int> SquadStrengthChanged;
        public event Action<MissionResult> MissionCompleted;

        [SerializeField] private bool autoStart = true;
        [SerializeField] private bool showDebugOverlay = true;

        private readonly List<Step> steps = new List<Step>();
        private readonly Dictionary<MissionSignal, int> signalCounts = new Dictionary<MissionSignal, int>();
        private int stepIndex = -1;
        private float stepElapsed;
        private float missionTime;
        private int enemiesNeutralized;
        private int personnelRescued;
        private int squadCasualties;
        private bool running;

        public MissionPhase Phase { get; private set; } = MissionPhase.None;
        public string Objective { get; private set; } = string.Empty;
        public int SquadStrength => SquadSize - squadCasualties;
        public MissionSignal AwaitedSignal =>
            running && stepIndex >= 0 && stepIndex < steps.Count ? steps[stepIndex].signal : MissionSignal.None;
        public bool CanSkipCinematic => running && Phase == MissionPhase.AmbushIntro;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;
            BuildSteps();
        }

        private void Start()
        {
            if (autoStart) Begin();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Add(MissionPhase phase, string objective, MissionSignal signal,
            int count, float minSeconds, params string[] lines)
        {
            steps.Add(new Step
            {
                phase = phase,
                objective = objective,
                signal = signal,
                count = count,
                minSeconds = minSeconds,
                lines = lines
            });
        }

        private void BuildSteps()
        {
            steps.Clear();

            Add(MissionPhase.AmbushIntro, "Pusu!", MissionSignal.None, 0, 4f,
                "intro_01", "intro_02", "intro_03", "intro_04", "intro_05", "intro_06", "intro_07");

            Add(MissionPhase.Briefing, "Brifingi dinle", MissionSignal.None, 0, 3f,
                "brief_01", "brief_02", "brief_03", "brief_04");
            Add(MissionPhase.Briefing, "Time araçlara binme emri ver", MissionSignal.SquadOrderedToBoard, 1, 0f);
            Add(MissionPhase.Briefing, "Lider zırhlı araca bin", MissionSignal.SquadBoarded, 1, 0f);

            Add(MissionPhase.Convoy, "Konvoyu otoyola çıkar", MissionSignal.ReachedOpenHighway, 1, 0f,
                "board_01", "board_02");
            Add(MissionPhase.Convoy, "Pusu bölgesine ilerle", MissionSignal.ReachedFogZone, 1, 0f,
                "convoy_01", "convoy_02");
            Add(MissionPhase.Convoy, "Sireni kapat ve virajı yakala", MissionSignal.ConvoyArrived, 1, 0f,
                "convoy_03", "convoy_04", "convoy_05", "convoy_06");

            Add(MissionPhase.Intervention, "Araçtan in", MissionSignal.SquadDismounted, 1, 0f, "intervene_01");
            Add(MissionPhase.Intervention, "Yoldaki pusucuları etkisiz hale getir", MissionSignal.RoadHostilesCleared, 1, 0f);
            Add(MissionPhase.Intervention, "Sağ kalan askeri kurtar", MissionSignal.SurvivorRescued, 1, 0f);

            Add(MissionPhase.RidgeAssault, "Çamlık sırtı temizle", MissionSignal.RidgeCleared, 1, 0f,
                "intervene_02", "intervene_03", "ridge_01", "ridge_02");

            Add(MissionPhase.DepotRaid, "Depoya ilerle", MissionSignal.ReachedDepotYard, 1, 0f, "ridge_03");
            Add(MissionPhase.DepotRaid, "Depo bahçesini temizle", MissionSignal.DepotYardCleared, 1, 0f, "depot_01");
            Add(MissionPhase.DepotRaid, "Depoya baskın yap", MissionSignal.EnteredDepot, 1, 0f, "depot_02");
            Add(MissionPhase.DepotRaid, "Depoyu temizle", MissionSignal.DepotCleared, 1, 0f, "depot_03");

            Add(MissionPhase.Regroup, "Devriye aracının yanına dön", MissionSignal.ReturnedToPatrolVan, 1, 0f,
                "depot_04", "regroup_01");
            Add(MissionPhase.Regroup, "Dikkat!", MissionSignal.PlayingDeadNeutralized, 1, 0f, "twist_01");
            Add(MissionPhase.Regroup, "Personel sayımı", MissionSignal.None, 0, 2f,
                "twist_02", "twist_03", "twist_04", "roll_start",
                "roll_01", "roll_02", "roll_03", "roll_04", "roll_05", "roll_06",
                "roll_07", "roll_08", "roll_09", "roll_10", "roll_11", "roll_end");

            Add(MissionPhase.Evacuation, "Telsizle helikopter çağır", MissionSignal.RadioCallPressed, 1, 0f);
            Add(MissionPhase.Evacuation, "Helikopterin inişini bekle", MissionSignal.HelicopterLanded, 1, 0f,
                "evac_01", "evac_02", "evac_03");
            Add(MissionPhase.Evacuation, "Yaralıları helikoptere yükle (2)", MissionSignal.WoundedLoaded, 2, 0f);
            Add(MissionPhase.Evacuation, "Helikopteri uğurla", MissionSignal.HelicopterDeparted, 1, 0f, "evac_04");

            Add(MissionPhase.Complete, "Operasyon tamamlandı", MissionSignal.None, 0, 3f, "complete_01");
        }

        public void Begin()
        {
            signalCounts.Clear();
            missionTime = 0f;
            enemiesNeutralized = 0;
            personnelRescued = 0;
            squadCasualties = 0;
            running = true;
            EnterStep(0);
        }

        public bool IsWaitingFor(MissionSignal signal)
        {
            return running && signal != MissionSignal.None && stepIndex >= 0 && stepIndex < steps.Count
                   && steps[stepIndex].signal == signal;
        }

        /// <summary>
        /// Sinyaller birikimlidir: adımdan önce gelen bir olay (ör. erken temizlenen
        /// bölge) adım başladığında sayılır.
        /// </summary>
        public void Report(MissionSignal signal)
        {
            if (!running || signal == MissionSignal.None) return;

            signalCounts.TryGetValue(signal, out int value);
            signalCounts[signal] = value + 1;

            if (signal == MissionSignal.SurvivorRescued || signal == MissionSignal.WoundedLoaded)
                personnelRescued = Mathf.Min(PersonnelToRescue, personnelRescued + 1);

            SignalReceived?.Invoke(signal);
        }

        public void RegisterEnemyNeutralized()
        {
            if (running) enemiesNeutralized++;
        }

        public void RegisterSquadCasualty()
        {
            if (!running) return;
            squadCasualties = Mathf.Min(SquadSize - 1, squadCasualties + 1);
            SquadStrengthChanged?.Invoke(SquadStrength);
        }

        public void NotifyPlayerDown()
        {
            if (!running) return;
            running = false;
            SetPhase(MissionPhase.Failed);
            SetObjective("Operasyon başarısız");
            var radio = RadioDialogueSystem.Instance;
            if (radio != null)
            {
                radio.Clear();
                radio.Enqueue("fail_01");
            }

            if (GameManager.Instance != null) GameManager.Instance.HandleMissionFailed();
        }

        public void SkipCinematic()
        {
            if (!CanSkipCinematic) return;
            if (RadioDialogueSystem.Instance != null) RadioDialogueSystem.Instance.Clear();
            int next = stepIndex;
            while (next < steps.Count && steps[next].phase == MissionPhase.AmbushIntro) next++;
            EnterStep(next);
        }

        public MissionResult BuildResult()
        {
            return new MissionResult
            {
                enemiesNeutralized = enemiesNeutralized,
                personnelRescued = personnelRescued,
                personnelTotal = PersonnelToRescue,
                squadCasualties = squadCasualties,
                durationSeconds = missionTime
            };
        }

        private void Update()
        {
            if (!running || stepIndex < 0 || stepIndex >= steps.Count) return;

            float delta = Time.deltaTime;
            missionTime += delta;
            stepElapsed += delta;

            Step step = steps[stepIndex];
            if (stepElapsed < step.minSeconds) return;

            if (step.signal == MissionSignal.None)
            {
                var radio = RadioDialogueSystem.Instance;
                if (radio != null && radio.IsBusy) return;
            }
            else
            {
                signalCounts.TryGetValue(step.signal, out int value);
                if (value < step.count) return;
            }

            if (stepIndex == steps.Count - 1) Finish();
            else EnterStep(stepIndex + 1);
        }

        private void EnterStep(int index)
        {
            if (index < 0 || index >= steps.Count) return;

            stepIndex = index;
            stepElapsed = 0f;
            Step step = steps[index];
            SetPhase(step.phase);
            SetObjective(step.objective);
            if (RadioDialogueSystem.Instance != null) RadioDialogueSystem.Instance.EnqueueSequence(step.lines);
        }

        private void Finish()
        {
            running = false;
            MissionCompleted?.Invoke(BuildResult());
            if (GameManager.Instance != null) GameManager.Instance.HandleMissionCompleted();
        }

        private void SetPhase(MissionPhase phase)
        {
            if (Phase == phase) return;
            Phase = phase;
            PhaseChanged?.Invoke(phase);
        }

        private void SetObjective(string objective)
        {
            Objective = objective;
            ObjectiveChanged?.Invoke(objective);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private void OnGUI()
        {
            if (!showDebugOverlay || stepIndex < 0) return;

            float scale = Mathf.Max(1f, Screen.height / 540f);
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            GUILayout.BeginArea(new Rect(12f, 12f, 300f, 190f), GUI.skin.box);
            GUILayout.Label($"Aşama: {Phase}  (adım {stepIndex + 1}/{steps.Count})");
            GUILayout.Label($"Görev: {Objective}");
            if (running && steps[stepIndex].signal != MissionSignal.None
                        && GUILayout.Button($"Test: {steps[stepIndex].signal}", GUILayout.Height(34f)))
                Report(steps[stepIndex].signal);
            if (CanSkipCinematic && GUILayout.Button("Atla", GUILayout.Height(34f)))
                SkipCinematic();
            if (!running && GameManager.Instance != null && GUILayout.Button("Yeniden başlat", GUILayout.Height(34f)))
                GameManager.Instance.Restart();
            GUILayout.EndArea();

            GUI.matrix = previous;
        }
#endif
    }
}
