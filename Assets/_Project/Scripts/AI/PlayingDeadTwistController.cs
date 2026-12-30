using Joak.Core;
using Joak.Player;
using Joak.Weapons;
using Joak.World;
using UnityEngine;

namespace Joak.AI
{
    /// <summary>
    /// "Canlıymış!" anı: yerde ölü sanılan düşman doğrulup tabanca çeker,
    /// sağ kalan asker fark edip indirir.
    /// </summary>
    [RequireComponent(typeof(HealthSystem))]
    public sealed class PlayingDeadTwistController : MonoBehaviour
    {
        public AmbushPatrolAI shooter;
        [Min(0f)] public float riseDelay = 2.5f;
        [Min(0.2f)] public float shootDelay = 1.1f;
        [Min(1f)] public float guaranteeAfter = 4f;

        private HealthSystem health;
        private CharacterRig rig;
        private float timer;
        private bool rising;
        private bool engaged;

        public void Configure(CharacterRig characterRig, AmbushPatrolAI survivor)
        {
            rig = characterRig;
            shooter = survivor;
            rig.Lying = true;
            health = GetComponent<HealthSystem>();
            health.team = Team.Neutral;
            health.IgnoredByAi = true;
            health.Died += OnDied;
        }

        private void OnDestroy()
        {
            if (health != null) health.Died -= OnDied;
        }

        private void Update()
        {
            MissionDirector director = MissionDirector.Instance;
            if (rig == null || !health.IsAlive || director == null
                || !director.IsWaitingFor(MissionSignal.PlayingDeadNeutralized)) return;

            timer += Time.deltaTime;
            if (!rising && timer >= riseDelay)
            {
                rising = true;
                rig.Lying = false;
                rig.Aiming = true;
                health.team = Team.Hostile;
            }

            if (rising && !engaged && timer >= riseDelay + shootDelay && shooter != null)
            {
                engaged = true;
                shooter.ForceTarget(health);
            }

            // Asker ıskalasa bile sahne kilitlenmez.
            if (rising && timer >= riseDelay + guaranteeAfter)
            {
                health.ApplyDamage(new DamageInfo
                {
                    amount = health.maxHealth * 10f,
                    point = health.AimPoint,
                    direction = -transform.forward,
                    attacker = shooter != null ? shooter.gameObject : null,
                    attackerTeam = Team.Jandarma
                });
            }
        }

        private void OnDied(HealthSystem _, DamageInfo info)
        {
            rig.Lying = false;
            rig.Dead = true;
            var body = GetComponent<Collider>();
            if (body != null) body.enabled = false;
            if (shooter != null) shooter.ForceTarget(null);
            if (MissionDirector.Instance != null)
                MissionDirector.Instance.Report(MissionSignal.PlayingDeadNeutralized);
        }
    }
}
