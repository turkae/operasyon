using System.Collections.Generic;
using Joak.AI;
using Joak.Core;
using Joak.Player;
using Joak.Vehicles;
using Joak.Weapons;
using UnityEngine;

namespace Joak.World
{
    /// <summary>
    /// Haritayı kurar ve görevdeki herkesi yerleştirir: tim, konvoy, devriye,
    /// pusucular ve tahliye helikopteri.
    /// </summary>
    [RequireComponent(typeof(ProceduralMissionMapBuilder))]
    public sealed class MissionPopulator : MonoBehaviour
    {
        public static MissionPopulator Instance { get; private set; }

        public EjderYalcinController Lead { get; private set; }
        public BlackHawkEvacController Helicopter { get; private set; }
        public AmbushPatrolAI Survivor { get; private set; }
        public Transform PatrolVan { get; private set; }
        public PlayerController Player => spawner != null ? spawner.Player : null;

        private readonly List<AmbushPatrolAI> wounded = new List<AmbushPatrolAI>();
        private readonly List<NpcCombatant> standoff = new List<NpcCombatant>();
        private readonly Dictionary<string, List<NpcCombatant>> hostiles = new Dictionary<string, List<NpcCombatant>>();
        private PlayerSpawner spawner;
        private PlayingDeadTwistController twist;
        private bool engaged;

        private void Awake() => Instance = this;

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (MissionDirector.Instance != null) MissionDirector.Instance.PhaseChanged -= OnPhase;
        }

        private void Start()
        {
            GetComponent<ProceduralMissionMapBuilder>().Build();
            var navigation = gameObject.AddComponent<RuntimeNavMesh>();
            navigation.Build(new Bounds(new Vector3(0f, 3f, 0f), new Vector3(80f, 14f, 100f)));
            navigation.Build(new Bounds(new Vector3(30f, 32f, 2335f), new Vector3(190f, 50f, 250f)));
            EnemyForces.RallyPoint = new Vector3(72f, 42f, 2364f);
            spawner = FindFirstObjectByType<PlayerSpawner>();

            SpawnBase();
            SpawnAmbush();
            SpawnEnemies();
            Helicopter = BlackHawkEvacController.Create(transform, MissionLayout.RoadPoint(2285f), 0f);

            if (MissionDirector.Instance != null)
            {
                MissionDirector.Instance.PhaseChanged += OnPhase;
                OnPhase(MissionDirector.Instance.Phase);
            }
        }

        // ---------------------------------------------------------------- Karargah

        private EjderYalcinController Carrier(Vector3 position, bool lead, int seats)
        {
            VehicleRig rig = ProceduralVehicleBuilder.Armored(transform);
            rig.transform.position = position + Vector3.up * 0.09f;
            var controller = rig.gameObject.AddComponent<EjderYalcinController>();
            controller.Configure(rig, lead, seats);
            controller.MakeInteractable();
            return controller;
        }

        private void SpawnBase()
        {
            Lead = Carrier(new Vector3(0f, 0f, 14f), true, 3);
            EjderYalcinController second = Carrier(new Vector3(-7f, 0f, 10f), false, 4);
            EjderYalcinController third = Carrier(new Vector3(7f, 0f, 10f), false, 3);
            float gap = 17f;
            foreach (EjderYalcinController vehicle in new[] { second, third })
            {
                var follower = vehicle.gameObject.AddComponent<ConvoyFollowerAI>();
                follower.leader = Lead;
                follower.gap = gap;
                gap += 17f;
            }

            SquadCommanderAI squad = SquadCommanderAI.Instance;
            if (squad == null) return;
            squad.SetTransports(new ISquadTransport[] { Lead, second, third });

            Quaternion facing = Quaternion.Euler(0f, 180f, 0f);
            for (int i = 0; i < 10; i++)
            {
                SquadGroup group = i < 4 ? SquadGroup.Green : i < 8 ? SquadGroup.Yellow : SquadGroup.Support;
                NpcFactory.Operator(new Vector3(-6.75f + i * 1.5f, 0f, 3f), facing, group, i, squad);
            }
        }

        // ---------------------------------------------------------------- Pusu yeri

        private static Vector3 At(float x, float z) => MissionLayout.Ground(x, z) + Vector3.up * 0.1f;

        private void SpawnAmbush()
        {
            Vector3 van = MissionLayout.RoadPoint(2318f, 3.2f);
            PatrolVan = DobloPropController.Create(transform, van, 158f).transform;

            Survivor = NpcFactory.Patrol(At(van.x + 2.6f, 2318.5f), Quaternion.Euler(0f, -40f, 0f), PatrolRole.Survivor);
            wounded.Add(NpcFactory.Patrol(At(van.x + 2.4f, 2314.5f), Quaternion.Euler(0f, 30f, 0f), PatrolRole.Wounded, "intro_05"));
            wounded.Add(NpcFactory.Patrol(At(van.x + 3.4f, 2321f), Quaternion.Euler(0f, 150f, 0f), PatrolRole.Wounded, "intro_06"));
            twist = NpcFactory.PlayingDead(At(MissionLayout.RoadX(2311f) - 3.5f, 2311f), Quaternion.Euler(0f, 70f, 0f), Survivor);
        }

        private NpcCombatant Track(NpcCombatant enemy, string group, bool holdsUntilArrival = false)
        {
            if (!hostiles.TryGetValue(group, out List<NpcCombatant> list)) hostiles[group] = list = new List<NpcCombatant>();
            list.Add(enemy);
            if (holdsUntilArrival) standoff.Add(enemy);
            return enemy;
        }

        private void SpawnEnemies()
        {
            Quaternion south = Quaternion.Euler(0f, 180f, 0f);
            Quaternion west = Quaternion.Euler(0f, 270f, 0f);

            // Yol: 10 yaya + 4 pikap kasasında
            Vector2[] road =
            {
                new Vector2(-9f, 2334f), new Vector2(-11f, 2326f), new Vector2(-4f, 2342f), new Vector2(5f, 2340f),
                new Vector2(9f, 2332f), new Vector2(-14f, 2344f), new Vector2(1f, 2352f), new Vector2(-9f, 2356f),
                new Vector2(9f, 2352f)
            };
            for (int i = 0; i < road.Length; i++)
                Track(NpcFactory.Enemy(At(road[i].x, road[i].y), south, i % 3 == 0 ? EnemyRole.Defender : EnemyRole.Assault,
                    EnemyForces.Road), EnemyForces.Road, true);
            Track(NpcFactory.Enemy(At(-8f, 2318f), Quaternion.Euler(0f, 100f, 0f), EnemyRole.FalseSurrender,
                EnemyForces.Road), EnemyForces.Road, true);

            var pickups = new[]
            {
                PickupEnemyController.Create(transform, MissionLayout.RoadPoint(2338f, -3.6f), 65f, new Color(0.5f, 0.42f, 0.28f)),
                PickupEnemyController.Create(transform, MissionLayout.RoadPoint(2356f, 2.4f), 110f, new Color(0.75f, 0.75f, 0.72f))
            };
            foreach (PickupEnemyController pickup in pickups)
                foreach (EnemyAI shooter in pickup.Crew(EnemyForces.Road))
                    Track(shooter, EnemyForces.Road, true);

            // Çamlık sırt: 10 pusucu + 2 keskin nişancı
            Vector2[] ridge =
            {
                new Vector2(20f, 2304f), new Vector2(24f, 2318f), new Vector2(19f, 2331f), new Vector2(29f, 2339f),
                new Vector2(25f, 2352f), new Vector2(34f, 2312f), new Vector2(37f, 2328f), new Vector2(32f, 2362f),
                new Vector2(42f, 2346f), new Vector2(44f, 2366f)
            };
            for (int i = 0; i < ridge.Length; i++)
                Track(NpcFactory.Enemy(At(ridge[i].x, ridge[i].y), west, i % 2 == 0 ? EnemyRole.Defender : EnemyRole.Assault,
                    EnemyForces.Ridge), EnemyForces.Ridge, true);
            Track(NpcFactory.Sniper(At(46f, 2298f), west, EnemyForces.Ridge), EnemyForces.Ridge, true);
            Track(NpcFactory.Sniper(At(48f, 2338f), west, EnemyForces.Ridge), EnemyForces.Ridge, true);

            // Depo bahçesi
            Vector2[] yard =
            {
                new Vector2(64f, 2364f), new Vector2(69f, 2374f), new Vector2(78f, 2362f), new Vector2(85f, 2370f),
                new Vector2(90f, 2356f), new Vector2(97f, 2372f), new Vector2(66f, 2395f), new Vector2(101f, 2386f),
                new Vector2(72f, 2352f)
            };
            foreach (Vector2 spot in yard)
                Track(NpcFactory.Enemy(At(spot.x, spot.y), west, EnemyRole.Defender, EnemyForces.Yard), EnemyForces.Yard);

            // Depo içi
            Vector2[] depot =
            {
                new Vector2(78f, 2392f), new Vector2(83f, 2394f), new Vector2(91f, 2389f), new Vector2(94f, 2383f),
                new Vector2(88f, 2393f), new Vector2(77f, 2384f)
            };
            foreach (Vector2 spot in depot)
                Track(NpcFactory.Enemy(At(spot.x, spot.y), south, EnemyRole.Defender, EnemyForces.Depot), EnemyForces.Depot);
            Track(NpcFactory.Enemy(At(86f, 2386f), south, EnemyRole.FalseSurrender, EnemyForces.Depot), EnemyForces.Depot);
        }

        /// <summary>
        /// Oyuncu gelene kadar yoldaki çatışma sürer ama kimse ölmez; tim varınca gerçek olur.
        /// </summary>
        private void OnPhase(MissionPhase phase)
        {
            bool fight = phase >= MissionPhase.Intervention;
            if (fight && engaged) return;
            engaged = fight;

            foreach (NpcCombatant enemy in standoff)
            {
                if (enemy == null) continue;
                enemy.Health.Invulnerable = !fight;
                enemy.spreadDegrees = fight ? 3f : 9f;
            }

            if (Survivor != null) Survivor.Health.Invulnerable = !fight;
        }

        // ---------------------------------------------------------------- Hedef işareti

        /// <summary>HUD'daki hedef işaretinin dünya konumu.</summary>
        public bool TryGetObjective(out Vector3 position)
        {
            position = default;
            MissionDirector director = MissionDirector.Instance;
            if (director == null) return false;

            switch (director.AwaitedSignal)
            {
                case MissionSignal.SquadBoarded: position = Lead.transform.position; return true;
                case MissionSignal.ReachedOpenHighway: return Anchor(AnchorId.HighwayStraight, out position);
                case MissionSignal.ReachedFogZone: return Anchor(AnchorId.FogApproach, out position);
                case MissionSignal.ConvoyArrived: return Anchor(AnchorId.AmbushCurve, out position);
                case MissionSignal.RoadHostilesCleared: return Nearest(EnemyForces.Road, out position);
                case MissionSignal.SurvivorRescued: position = Survivor.transform.position; return true;
                case MissionSignal.RidgeCleared: return Nearest(EnemyForces.Ridge, out position);
                case MissionSignal.ReachedDepotYard: return Anchor(AnchorId.DepotYard, out position);
                case MissionSignal.DepotYardCleared: return Nearest(EnemyForces.Yard, out position);
                case MissionSignal.EnteredDepot: return Anchor(AnchorId.DepotInterior, out position);
                case MissionSignal.DepotCleared: return Nearest(EnemyForces.Depot, out position);
                case MissionSignal.ReturnedToPatrolVan: return Anchor(AnchorId.PatrolVan, out position);
                case MissionSignal.PlayingDeadNeutralized:
                    if (twist == null) return false;
                    position = twist.transform.position;
                    return true;
                case MissionSignal.HelicopterLanded: return Anchor(AnchorId.LandingZone, out position);
                case MissionSignal.WoundedLoaded:
                    return Player != null && Player.GetComponent<InteractionController>().Carried != null
                        ? Door(out position)
                        : NextWounded(out position);
                default: return false;
            }
        }

        private bool Door(out Vector3 position)
        {
            position = Helicopter.DoorPosition;
            return true;
        }

        private bool NextWounded(out Vector3 position)
        {
            foreach (AmbushPatrolAI soldier in wounded)
            {
                var carry = soldier.GetComponent<Carryable>();
                if (carry == null || carry.Delivered) continue;
                position = soldier.transform.position;
                return true;
            }

            position = default;
            return false;
        }

        private static bool Anchor(AnchorId id, out Vector3 position)
        {
            bool found = MissionAnchor.TryGet(id, out MissionAnchor anchor);
            position = found ? anchor.transform.position : default;
            return found;
        }

        private bool Nearest(string group, out Vector3 position)
        {
            position = default;
            Transform from = MissionAnchor.PlayerFocus;
            float best = float.MaxValue;
            foreach (var pair in hostiles)
            foreach (NpcCombatant enemy in pair.Value)
            {
                // Depoya kaçan sırt adamları yeni gruplarında aranır.
                if (enemy == null || !enemy.Health.IsAlive || GroupOf(enemy, pair.Key) != group) continue;
                float distance = from != null ? (enemy.transform.position - from.position).sqrMagnitude : 0f;
                if (distance >= best) continue;
                best = distance;
                position = enemy.transform.position;
            }

            return best < float.MaxValue;
        }

        private static string GroupOf(NpcCombatant enemy, string fallback) =>
            enemy is EnemyAI ai ? ai.group : fallback;
    }
}
