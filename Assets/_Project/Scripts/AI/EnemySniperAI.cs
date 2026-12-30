using Joak.Player;
using Joak.Weapons;
using UnityEngine;

namespace Joak.AI
{
    /// <summary>
    /// Sırt hattındaki keskin nişancı. Atıştan önce dürbün parıltısı görünür;
    /// oyuncunun siper alacak zamanı olur.
    /// </summary>
    public sealed class EnemySniperAI : NpcCombatant
    {
        public string group = EnemyForces.Ridge;
        [Min(0.5f)] public float aimTime = 2f;
        [Min(0.5f)] public float cooldown = 3.5f;

        private float aimProgress;
        private float wait;
        private float glintTimer;
        private float hideTimer;
        private MuzzleFlashVFX glint;
        private Transform glintSource;

        public void Join(string groupId)
        {
            EnemyForces.Remove(group, this);
            group = groupId;
            EnemyForces.Register(group, this);
        }

        protected override void Awake()
        {
            base.Awake();
            unawareRange = 80f;
            sightRange = 260f;
            reactionTime = new Vector2(0.8f, 1.4f);
        }

        protected override void Think()
        {
            hideTimer -= 0.28f;
            Crouching = hideTimer > 0f || Suppression > 0.8f;
        }

        protected override void UpdateFiring()
        {
            float delta = Time.deltaTime;
            wait -= delta;

            if (Weapon.Magazine == 0 && !Weapon.IsReloading)
            {
                if (Weapon.Reserve <= 0) Weapon.AddReserve(Weapon.Data.magazineSize);
                Weapon.TryStartReload();
            }

            if (HoldFire || Crouching || wait > 0f || Target == null || !TargetVisible || !Weapon.ReadyToFire)
            {
                aimProgress = Mathf.Max(0f, aimProgress - delta);
                return;
            }

            aimProgress += delta;
            glintTimer -= delta;
            if (glintTimer <= 0f)
            {
                glintTimer = Mathf.Lerp(0.45f, 0.1f, aimProgress / aimTime);
                Glint();
            }

            if (aimProgress < aimTime || !Weapon.TryConsumeRound()) return;

            // Hareket eden hedefi vurmak belirgin biçimde zorlaşır.
            var body = Target.GetComponent<CharacterController>();
            float motion = body != null ? Mathf.Clamp01(body.velocity.magnitude / 4f) : 0f;
            Shoot(Target.AimPoint, 0.15f + motion * 1.6f + Suppression);
            aimProgress = 0f;
            wait = cooldown;
            if (Random.value < 0.5f) hideTimer = Random.Range(2f, 4f);
        }

        private void Glint()
        {
            if (glintSource != weaponModel.sight)
            {
                glintSource = weaponModel.sight;
                glint = glintSource.gameObject.AddComponent<MuzzleFlashVFX>();
                glint.Configure(0.09f);
            }

            glint.Play();
        }

        protected override void OnDied(HealthSystem health, DamageInfo info)
        {
            base.OnDied(health, info);
            EnemyForces.ReportDeath(group, this);
        }

        private void OnDestroy() => EnemyForces.Remove(group, this);
    }
}
