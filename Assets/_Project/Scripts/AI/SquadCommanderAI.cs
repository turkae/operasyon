using System;
using System.Collections.Generic;
using Joak.Core;
using Joak.Player;
using Joak.Weapons;
using UnityEngine;

namespace Joak.AI
{
    /// <summary>Tim emirleri, ateş serbestliği, araca biniş/iniş ve toplanma.</summary>
    public sealed class SquadCommanderAI : MonoBehaviour
    {
        public static SquadCommanderAI Instance { get; private set; }

        public event Action RosterChanged;
        public event Action<SquadGroup, SquadOrder> OrderIssued;

        private readonly List<JOAKOperatorAI> members = new List<JOAKOperatorAI>();
        private readonly List<ISquadTransport> transports = new List<ISquadTransport>();
        private bool dismounting;
        private SquadGroup? pendingDismount;
        private bool subscribed;

        public IReadOnlyList<JOAKOperatorAI> Members => members;
        public Transform Leader { get; set; }
        public bool WeaponsFree { get; private set; }
        public SquadGroup Selected { get; set; } = SquadGroup.All;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;
        }

        private void Start()
        {
            Ballistics.ShotHeard += OnShotHeard;
            if (MissionDirector.Instance != null)
            {
                MissionDirector.Instance.PhaseChanged += OnPhase;
                MissionDirector.Instance.ObjectiveChanged += OnObjective;
            }

            subscribed = true;
        }

        private void OnDestroy()
        {
            if (subscribed)
            {
                Ballistics.ShotHeard -= OnShotHeard;
                if (MissionDirector.Instance != null)
                {
                    MissionDirector.Instance.PhaseChanged -= OnPhase;
                    MissionDirector.Instance.ObjectiveChanged -= OnObjective;
                }
            }

            if (Instance == this) Instance = null;
        }

        public void Register(JOAKOperatorAI member)
        {
            if (member == null || members.Contains(member)) return;
            members.Add(member);
            member.Assign(this);
            NotifyRosterChanged();
        }

        public void SetTransports(IEnumerable<ISquadTransport> vehicles)
        {
            transports.Clear();
            if (vehicles != null) transports.AddRange(vehicles);
        }

        public int AliveIn(SquadGroup group)
        {
            int count = 0;
            foreach (JOAKOperatorAI member in members)
                if (member != null && member.Health.IsAlive && Includes(group, member)) count++;
            return count;
        }

        public void NotifyRosterChanged() => RosterChanged?.Invoke();

        private static bool Includes(SquadGroup group, JOAKOperatorAI member) =>
            group == SquadGroup.All || member.group == group;

        /// <summary>HUD ve kontroller buradan emir verir. Nokta, nişangahın gösterdiği yerdir.</summary>
        public void Issue(SquadGroup group, SquadOrder order)
        {
            if (order == SquadOrder.ToggleVehicle)
            {
                ToggleVehicle(group);
            }
            else
            {
                Vector3 point = Leader != null ? Leader.position : Vector3.zero;
                Vector3 forward = Leader != null ? Leader.forward : Vector3.forward;
                Camera view = Camera.main;
                if (view != null)
                {
                    forward = Vector3.ProjectOnPlane(view.transform.forward, Vector3.up).normalized;
                    bool aimed = order == SquadOrder.Assault || order == SquadOrder.MoveToPoint;
                    if (aimed && TryAimPoint(view, out Vector3 hit)) point = hit;
                }

                foreach (JOAKOperatorAI member in members)
                    if (member != null && member.Health.IsAlive && !member.IsAboard && Includes(group, member))
                        member.SetOrder(order, point, forward);
                if (order == SquadOrder.Assault) WeaponsFree = true;
            }

            OrderIssued?.Invoke(group, order);
        }

        private bool TryAimPoint(Camera view, out Vector3 point)
        {
            Ray ray = view.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            var found = Physics.RaycastAll(ray, 150f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            point = ray.GetPoint(30f);
            foreach (RaycastHit hit in found)
            {
                if (Leader != null && hit.transform.IsChildOf(Leader)) continue;
                if (hit.distance >= nearest) continue;
                nearest = hit.distance;
                point = hit.point;
            }

            return nearest < float.MaxValue;
        }

        private void ToggleVehicle(SquadGroup group)
        {
            MissionDirector director = MissionDirector.Instance;
            if (director != null && director.IsWaitingFor(MissionSignal.SquadOrderedToBoard))
                director.Report(MissionSignal.SquadOrderedToBoard);

            bool anyAboard = false;
            foreach (JOAKOperatorAI member in members)
                if (member != null && member.IsAboard && Includes(group, member)) anyAboard = true;

            if (anyAboard)
            {
                Dismount(group);
                return;
            }

            AssignSeats(group);
        }

        public void Dismount(SquadGroup group)
        {
            foreach (ISquadTransport vehicle in transports)
            {
                if (!vehicle.IsStopped)
                {
                    pendingDismount = group;
                    return;
                }

                vehicle.SetDoorsOpen(true);
            }

            pendingDismount = null;
            dismounting = true;
            foreach (JOAKOperatorAI member in members)
                if (member != null && Includes(group, member)) member.Dismount();
        }

        public void NotifyBoarded() => NotifyRosterChanged();

        /// <summary>Komutan araca binince geride kalanlar beklemeden yerleşir.</summary>
        public void BoardImmediately()
        {
            AssignSeats(SquadGroup.All);
            foreach (JOAKOperatorAI member in members)
                if (member != null) member.BoardNow();
        }

        private void AssignSeats(SquadGroup group)
        {
            if (transports.Count == 0) return;

            int vehicle = 0;
            int seat = 0;
            foreach (JOAKOperatorAI member in members)
            {
                if (member == null || !member.Health.IsAlive || !Includes(group, member)) continue;
                while (vehicle < transports.Count && seat >= transports[vehicle].SeatCount)
                {
                    vehicle++;
                    seat = 0;
                }

                if (vehicle >= transports.Count) break;
                transports[vehicle].SetDoorsOpen(true);
                member.Board(transports[vehicle], seat++);
            }
        }

        private void Update()
        {
            if (pendingDismount.HasValue) Dismount(pendingDismount.Value);
            if (dismounting)
            {
                dismounting = false;
                MissionDirector director = MissionDirector.Instance;
                if (director != null && director.IsWaitingFor(MissionSignal.SquadDismounted))
                    director.Report(MissionSignal.SquadDismounted);
            }

#if ENABLE_LEGACY_INPUT_MANAGER && (UNITY_EDITOR || UNITY_STANDALONE)
            // Editor kısayolları; telefonda HUD emir çekmecesi kullanılır.
            if (Input.GetKeyDown(KeyCode.Alpha0)) Selected = SquadGroup.All;
            if (Input.GetKeyDown(KeyCode.Alpha1)) Selected = SquadGroup.Green;
            if (Input.GetKeyDown(KeyCode.Alpha2)) Selected = SquadGroup.Yellow;
            if (Input.GetKeyDown(KeyCode.Alpha3)) Selected = SquadGroup.Support;
            if (Input.GetKeyDown(KeyCode.F)) Issue(Selected, SquadOrder.Follow);
            if (Input.GetKeyDown(KeyCode.G)) Issue(Selected, SquadOrder.HoldAndFire);
            if (Input.GetKeyDown(KeyCode.H)) Issue(Selected, SquadOrder.Assault);
            if (Input.GetKeyDown(KeyCode.J)) Issue(Selected, SquadOrder.MoveToPoint);
            if (Input.GetKeyDown(KeyCode.K)) Issue(Selected, SquadOrder.ToggleVehicle);
            if (Input.GetKeyDown(KeyCode.L)) Issue(Selected, SquadOrder.SecureArea);
#endif
        }

        private void OnShotHeard(Vector3 position, float radius, Team team)
        {
            if (WeaponsFree || Leader == null) return;
            // İlk temas: komutan ateş eder ya da yakında düşman ateşi duyulur.
            if (team == Team.Jandarma || (team == Team.Hostile && (position - Leader.position).sqrMagnitude < 80f * 80f))
                WeaponsFree = true;
        }

        private void OnPhase(MissionPhase phase)
        {
            switch (phase)
            {
                case MissionPhase.Briefing:
                case MissionPhase.Convoy:
                    WeaponsFree = false;
                    break;
                case MissionPhase.Intervention:
                case MissionPhase.RidgeAssault:
                case MissionPhase.DepotRaid:
                    WeaponsFree = true;
                    break;
                case MissionPhase.Evacuation:
                    Issue(SquadGroup.All, SquadOrder.SecureArea);
                    break;
            }
        }

        private void OnObjective(string _)
        {
            // Sayım adımı: tim komutanın çevresinde toplanır.
            MissionDirector director = MissionDirector.Instance;
            if (director != null && director.Phase == MissionPhase.Regroup
                && director.AwaitedSignal == MissionSignal.None)
                Issue(SquadGroup.All, SquadOrder.SecureArea);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private void OnGUI()
        {
            if (members.Count == 0) return;
            var style = new GUIStyle(GUI.skin.box)
                { fontSize = Mathf.Max(12, Screen.height / 45), alignment = TextAnchor.MiddleLeft };
            GUI.Box(new Rect(12f, Screen.height - style.fontSize * 3f - 12f, style.fontSize * 24f, style.fontSize * 3f),
                $" Seçili: {SquadLabels.Of(Selected)}  (0-3)\n Tim: {AliveIn(SquadGroup.All) + 1}/{MissionDirector.SquadSize}"
                + "   F G H J K L = emirler", style);
        }
#endif
    }
}
