using Joak.Player;
using Joak.Weapons;
using Joak.World;
using UnityEngine;
using UnityEngine.AI;

namespace Joak.AI
{
    /// <summary>Yapay zekâ askerlerini tüm bileşenleriyle kurar.</summary>
    public static class NpcFactory
    {
        private static (GameObject, CharacterRig, NavMeshAgent) Body(string name, string layerName,
            Vector3 position, Quaternion rotation, CharacterLook look, Team team, float health, bool mobile)
        {
            bool onMesh = NavMesh.SamplePosition(position, out NavMeshHit sample, 3f, NavMesh.AllAreas);
            if (mobile && onMesh) position = sample.position;

            var root = new GameObject(name);
            int layer = LayerMask.NameToLayer(layerName);
            if (layer >= 0) root.layer = layer;
            root.transform.SetPositionAndRotation(position, rotation);

            var capsule = root.AddComponent<CapsuleCollider>();
            capsule.radius = 0.3f;
            capsule.height = 1.82f;
            capsule.center = new Vector3(0f, 0.91f, 0f);

            var vitals = root.AddComponent<HealthSystem>();
            vitals.team = team;
            vitals.maxHealth = health;
            vitals.Restore();

            NavMeshAgent agent = null;
            if (mobile && onMesh)
            {
                agent = root.AddComponent<NavMeshAgent>();
                agent.radius = 0.32f;
                agent.height = 1.8f;
                agent.acceleration = 16f;
                agent.angularSpeed = 540f;
                agent.stoppingDistance = 0.3f;
            }

            CharacterRig rig = ProceduralCharacterRigBuilder.Build(look, root.transform);
            return (root, rig, agent);
        }

        public static JOAKOperatorAI Operator(Vector3 position, Quaternion rotation, SquadGroup group, int slot,
            SquadCommanderAI commander)
        {
            var (root, rig, agent) = Body("Operator_" + (slot + 2), "Squad", position, rotation,
                CharacterLook.Operator, Team.Jandarma, 130f, true);
            var vitals = root.GetComponent<HealthSystem>();
            vitals.countsAsSquad = true;
            vitals.armor = 0.55f;

            var ai = root.AddComponent<JOAKOperatorAI>();
            ai.group = group;
            ai.slot = slot;
            ai.Initialize(rig, agent, WeaponId.BattleRifle);
            if (commander != null) commander.Register(ai);
            return ai;
        }

        public static EnemyAI Enemy(Vector3 position, Quaternion rotation, EnemyRole role, string group)
        {
            // Pikap kasasındaki atıcı yerinden kımıldamaz.
            var (root, rig, agent) = Body("Enemy_" + group, "Enemy", position, rotation, CharacterLook.Hostile,
                Team.Hostile, 100f, role != EnemyRole.BedShooter);
            var ai = root.AddComponent<EnemyAI>();
            ai.role = role;
            ai.spreadDegrees = 3f;
            ai.Initialize(rig, agent, WeaponId.AssaultRifle);
            if (role == EnemyRole.BedShooter) ai.Equip(WeaponId.SuppressedPistol);
            ai.Join(group);
            return ai;
        }

        public static EnemySniperAI Sniper(Vector3 position, Quaternion rotation, string group)
        {
            var (root, rig, _) = Body("Sniper", "Enemy", position, rotation, CharacterLook.Hostile,
                Team.Hostile, 90f, false);
            var ai = root.AddComponent<EnemySniperAI>();
            ai.Initialize(rig, null, WeaponId.SniperRifle);
            ai.Join(group);
            return ai;
        }

        public static AmbushPatrolAI Patrol(Vector3 position, Quaternion rotation, PatrolRole role,
            string fallsOnLine = "intro_05")
        {
            var (root, rig, agent) = Body("Patrol_" + role, "Squad", position, rotation,
                CharacterLook.PatrolSoldier, Team.Jandarma, 120f, true);
            root.GetComponent<HealthSystem>().essential = true;

            var ai = root.AddComponent<AmbushPatrolAI>();
            ai.role = role;
            ai.fallsOnLine = fallsOnLine;
            ai.Initialize(rig, agent, WeaponId.Pistol);

            if (role == PatrolRole.Survivor)
            {
                var rescue = root.AddComponent<MissionInteractable>();
                rescue.prompt = "Askeri kurtar";
                rescue.signal = Core.MissionSignal.SurvivorRescued;
            }

            return ai;
        }

        public static PlayingDeadTwistController PlayingDead(Vector3 position, Quaternion rotation,
            AmbushPatrolAI survivor)
        {
            var (root, rig, _) = Body("PlayingDead", "Enemy", position, rotation, CharacterLook.Hostile,
                Team.Neutral, 60f, false);
            rig.SetWeapon(ProceduralWeaponBuilder.Build(WeaponId.Pistol, rig.weaponMount));
            var twist = root.AddComponent<PlayingDeadTwistController>();
            twist.Configure(rig, survivor);
            return twist;
        }
    }
}
