using System.Collections.Generic;
using Joak.Core;
using UnityEngine;

namespace Joak.AI
{
    /// <summary>
    /// Düşman grupları. Grup temizlenince görev sinyali gider; sırt grubu
    /// azalınca sağ kalanlar depoya kaçar.
    /// </summary>
    public static class EnemyForces
    {
        public const string Road = "road";
        public const string Ridge = "ridge";
        public const string Yard = "yard";
        public const string Depot = "depot";

        private static readonly Dictionary<string, List<NpcCombatant>> groups =
            new Dictionary<string, List<NpcCombatant>>();
        private static readonly List<NpcCombatant> fallen = new List<NpcCombatant>();

        /// <summary>Kaçanların toplandığı depo noktası; harita modülü ayarlar.</summary>
        public static Vector3? RallyPoint { get; set; }

        public static IReadOnlyList<NpcCombatant> Fallen => fallen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            groups.Clear();
            fallen.Clear();
            RallyPoint = null;
        }

        private static List<NpcCombatant> Group(string id)
        {
            if (!groups.TryGetValue(id, out var list)) groups[id] = list = new List<NpcCombatant>();
            list.RemoveAll(item => item == null);
            return list;
        }

        public static int AliveIn(string id) => Group(id).Count;

        public static void Register(string id, NpcCombatant member)
        {
            if (!string.IsNullOrEmpty(id) && !Group(id).Contains(member)) Group(id).Add(member);
        }

        public static void Remove(string id, NpcCombatant member)
        {
            if (!string.IsNullOrEmpty(id) && groups.TryGetValue(id, out var list)) list.Remove(member);
        }

        public static void ReportDeath(string id, NpcCombatant member)
        {
            fallen.RemoveAll(item => item == null);
            fallen.Add(member);
            if (string.IsNullOrEmpty(id)) return;

            var list = Group(id);
            if (!list.Remove(member)) return;

            bool retreats = id == Ridge && RallyPoint.HasValue && list.Count <= 3;
            if (retreats)
            {
                foreach (NpcCombatant survivor in list.ToArray())
                    if (survivor is EnemyAI enemy) enemy.Retreat(RallyPoint.Value, Yard);
            }

            if (list.Count == 0) Signal(id);
        }

        private static void Signal(string id)
        {
            if (MissionDirector.Instance == null) return;
            MissionSignal signal =
                id == Road ? MissionSignal.RoadHostilesCleared :
                id == Ridge ? MissionSignal.RidgeCleared :
                id == Yard ? MissionSignal.DepotYardCleared :
                id == Depot ? MissionSignal.DepotCleared : MissionSignal.None;
            MissionDirector.Instance.Report(signal);
        }
    }
}
