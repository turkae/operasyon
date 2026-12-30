using System.Collections.Generic;
using Joak.Core;
using Joak.Player;
using Joak.Weapons;
using Joak.World;
using UnityEngine;
using UnityEngine.AI;

namespace Joak.AI
{
    /// <summary>
    /// Tüm yapay zekâ askerlerinin ortak tabanı: görme, duyma, baskı altında kalma,
    /// nişan alma, seri atış, şarjör ve ölüm.
    /// </summary>
    [RequireComponent(typeof(HealthSystem))]
    public abstract class NpcCombatant : MonoBehaviour
    {
        private const int MaxShootersOnCommander = 4;
        private static readonly HashSet<NpcCombatant> onCommander = new HashSet<NpcCombatant>();
        private static readonly RaycastHit[] hits = new RaycastHit[16];

        public float unawareRange = 35f;
        public float sightRange = 100f;
        public float spreadDegrees = 2.2f;
        public Vector2 reactionTime = new Vector2(0.35f, 0.8f);
        public Vector2Int burst = new Vector2Int(2, 5);
        public Vector2 burstPause = new Vector2(0.5f, 1.2f);
        public bool unlimitedAmmo = true;

        public HealthSystem Health { get; private set; }
        public CharacterRig Rig { get; private set; }
        public NavMeshAgent Agent { get; private set; }
        public HealthSystem Target { get; private set; }
        public bool TargetVisible { get; private set; }
        public bool Alerted { get; private set; }
        public float Suppression { get; private set; }
        public Vector3 ThreatPosition { get; private set; }
        public WeaponState Weapon { get; private set; }

        /// <summary>true iken hedef görülse bile ateş edilmez.</summary>
        public bool HoldFire { get; set; }
        protected bool Crouching { get; set; }
        protected bool Moving => Agent != null && Agent.enabled && Agent.velocity.sqrMagnitude > 0.2f;

        protected WeaponRig weaponModel;
        protected MuzzleFlashVFX muzzleFlash;
        private ShellEjection ejection;
        private HealthSystem forcedTarget;
        private float thinkTimer;
        private float reaction;
        private float pause;
        private int shotsLeft;

        protected virtual void Awake()
        {
            Health = GetComponent<HealthSystem>();
            thinkTimer = Random.value * 0.3f;
        }

        public void Initialize(CharacterRig rig, NavMeshAgent agent, WeaponId weapon)
        {
            Rig = rig;
            Agent = agent;
            ThreatPosition = transform.position + transform.forward * 20f;
            Equip(weapon);
        }

        protected virtual void OnEnable()
        {
            Health = GetComponent<HealthSystem>();
            Health.Damaged += OnDamaged;
            Health.Died += OnDied;
            Ballistics.ShotHeard += OnShotHeard;
            Ballistics.BulletPassed += OnBulletPassed;
        }

        protected virtual void OnDisable()
        {
            Health.Damaged -= OnDamaged;
            Health.Died -= OnDied;
            Ballistics.ShotHeard -= OnShotHeard;
            Ballistics.BulletPassed -= OnBulletPassed;
            onCommander.Remove(this);
            CoverFinder.Release(this);
        }

        public void Equip(WeaponId id)
        {
            if (Rig == null) return;
            if (weaponModel != null) Destroy(weaponModel.gameObject);

            WeaponData data = WeaponData.Default(id);
            weaponModel = ProceduralWeaponBuilder.Build(id,
                Rig.weaponMount != null ? Rig.weaponMount : Rig.transform);
            muzzleFlash = weaponModel.muzzle.gameObject.AddComponent<MuzzleFlashVFX>();
            muzzleFlash.Configure(data.flashSize);
            ejection = weaponModel.gameObject.AddComponent<ShellEjection>();
            ejection.port = weaponModel.ejectionPort;
            Weapon = new WeaponState(data);
            Rig.SetWeapon(weaponModel);
        }

        /// <summary>Senaryo anları için hedefi elle atar; null serbest bırakır.</summary>
        public void ForceTarget(HealthSystem target)
        {
            forcedTarget = target;
            thinkTimer = 0f;
            if (target == null) return;
            Alerted = true;
            HoldFire = false;
        }

        public void Alert(Vector3 threat)
        {
            Alerted = true;
            ThreatPosition = threat;
        }

        protected virtual void Update()
        {
            if (Rig == null || Weapon == null || !Health.IsAlive) return;

            float delta = Time.deltaTime;
            if (delta <= 0f) return;

            Suppression = Mathf.MoveTowards(Suppression, 0f, delta * 0.35f);
            Weapon.Tick(delta);
            pause -= delta;
            reaction -= delta;

            thinkTimer -= delta;
            if (thinkTimer <= 0f)
            {
                thinkTimer = 0.25f + Random.value * 0.08f;
                AcquireTarget();
                Think();
            }

            UpdateAim(delta);
            UpdateFiring();

            Health.Posture = Crouching ? 0.68f : 1f;
            Rig.Crouched = Crouching;
            Rig.ReloadProgress = Weapon.ReloadProgress;
            Rig.Speed = Moving ? Agent.velocity.magnitude : 0f;
            Rig.Aiming = Target != null && TargetVisible && !HoldFire;
        }

        /// <summary>Saniyede yaklaşık dört kez çağrılan karar adımı.</summary>
        protected abstract void Think();

        private void AcquireTarget()
        {
            HealthSystem best = null;
            float bestScore = float.MaxValue;
            float range = Alerted ? sightRange : unawareRange;

            if (forcedTarget != null && forcedTarget.IsAlive)
            {
                best = forcedTarget;
            }
            else
            {
                var all = HealthSystem.All;
                for (int i = 0; i < all.Count; i++)
                {
                    HealthSystem other = all[i];
                    if (!other.IsAlive || other.IgnoredByAi || other.team == Health.team
                        || other.team == Team.Neutral) continue;

                    float distance = Vector3.Distance(transform.position, other.transform.position);
                    if (distance > range) continue;

                    float score = distance;
                    if (other == Target) score -= 8f;
                    if (other.isCommander && !onCommander.Contains(this) && onCommander.Count >= MaxShootersOnCommander)
                        score += 60f;
                    if (score >= bestScore || !CanSee(other)) continue;
                    bestScore = score;
                    best = other;
                }
            }

            if (best != Target)
            {
                onCommander.Remove(this);
                reaction = Random.Range(reactionTime.x, reactionTime.y);
                shotsLeft = 0;
            }

            Target = best;
            TargetVisible = best != null && CanSee(best);
            if (!TargetVisible) return;

            Alerted = true;
            ThreatPosition = best.transform.position;
        }

        public bool CanSee(HealthSystem other)
        {
            Vector3 eye = transform.position + Vector3.up * (1.6f * Health.Posture);
            return !SmokeGrenade.Blocks(eye, other.AimPoint) && Clear(eye, other.AimPoint, other.transform);
        }

        private bool Clear(Vector3 from, Vector3 to, Transform ignored)
        {
            Vector3 step = to - from;
            int count = Physics.RaycastNonAlloc(from, step.normalized, hits, step.magnitude,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Transform hit = hits[i].transform;
                if (hit.IsChildOf(transform) || (ignored != null && hit.IsChildOf(ignored))) continue;
                return false;
            }

            return true;
        }

        private void UpdateAim(float delta)
        {
            bool aiming = Target != null && TargetVisible;
            if (Agent != null && Agent.enabled) Agent.updateRotation = !aiming;
            if (!aiming)
            {
                Rig.AimPitch = 0f;
                return;
            }

            Vector3 to = Target.AimPoint - (transform.position + Vector3.up * (1.4f * Health.Posture));
            var flat = new Vector3(to.x, 0f, to.z);
            if (flat.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(flat),
                    420f * delta);
            Rig.AimPitch = -Mathf.Atan2(to.y, flat.magnitude) * Mathf.Rad2Deg;
        }

        protected virtual void UpdateFiring()
        {
            if (Weapon.Magazine == 0 && !Weapon.IsReloading)
            {
                if (unlimitedAmmo && Weapon.Reserve <= 0) Weapon.AddReserve(Weapon.Data.magazineSize);
                if (!Weapon.TryStartReload()) OnOutOfAmmo();
                return;
            }

            if (HoldFire || Target == null || !TargetVisible || !Target.IsAlive || reaction > 0f) return;
            if (Vector3.Angle(transform.forward, Vector3.ProjectOnPlane(Target.AimPoint - transform.position, Vector3.up)) > 12f)
                return;

            if (Target.isCommander)
            {
                if (!onCommander.Contains(this) && onCommander.Count >= MaxShootersOnCommander) return;
                onCommander.Add(this);
            }

            if (shotsLeft <= 0)
            {
                if (pause > 0f) return;
                shotsLeft = Random.Range(burst.x, burst.y + 1);
            }

            if (!Weapon.TryConsumeRound()) return;
            Shoot(Target.AimPoint, spreadDegrees * (1f + Suppression) * (Moving ? 1.8f : 1f));
            shotsLeft--;
            if (shotsLeft <= 0) pause = Random.Range(burstPause.x, burstPause.y);
        }

        protected void Shoot(Vector3 aimPoint, float spread)
        {
            Vector3 origin = weaponModel.muzzle.position;
            Vector3 chest = transform.position + Vector3.up * (1.4f * Health.Posture);
            if (!Clear(chest, origin, null)) origin = chest;

            Vector3 direction = (aimPoint - origin).normalized;
            Vector2 cone = Random.insideUnitCircle * Mathf.Tan(spread * Mathf.Deg2Rad);
            direction = (direction + Quaternion.LookRotation(direction) * new Vector3(cone.x, cone.y, 0f)).normalized;

            if (Ballistics.Instance != null)
                Ballistics.Instance.Fire(origin, direction, Weapon.Data, gameObject, Health.team);
            muzzleFlash.Play();
            if (Weapon.Data.id != WeaponId.SniperRifle) ejection.Eject();
            Rig.Kick();
            if (AudioManager.Instance != null) AudioManager.Instance.PlayAt(Weapon.Data.fireSound, origin);
        }

        protected virtual void OnOutOfAmmo() { }

        protected bool MoveTo(Vector3 destination, float speed)
        {
            if (Agent == null || !Agent.enabled || !Agent.isOnNavMesh) return false;
            if (!NavMesh.SamplePosition(destination, out NavMeshHit sample, 3f, NavMesh.AllAreas)) return false;
            Agent.speed = speed;
            Agent.isStopped = false;
            Agent.SetDestination(sample.position);
            return true;
        }

        protected void StopMoving()
        {
            if (Agent != null && Agent.enabled && Agent.isOnNavMesh) Agent.isStopped = true;
        }

        protected bool Near(Vector3 point, float distance)
        {
            Vector3 offset = point - transform.position;
            offset.y = 0f;
            return offset.sqrMagnitude <= distance * distance;
        }

        private void OnShotHeard(Vector3 position, float radius, Team team)
        {
            if (team == Health.team || !Health.IsAlive) return;
            if ((position - transform.position).sqrMagnitude > radius * radius) return;
            Alerted = true;
            if (Target == null) ThreatPosition = position;
        }

        private void OnBulletPassed(Vector3 from, Vector3 to, Team team)
        {
            if (team == Health.team || !Health.IsAlive) return;
            Vector3 segment = to - from;
            float length = segment.sqrMagnitude;
            if (length < 0.01f) return;

            Vector3 chest = transform.position + Vector3.up;
            float t = Mathf.Clamp01(Vector3.Dot(chest - from, segment) / length);
            if ((from + segment * t - chest).sqrMagnitude > 2.25f) return;
            Alerted = true;
            Suppression = Mathf.Min(1.5f, Suppression + 0.2f);
        }

        private void OnDamaged(HealthSystem _, DamageInfo info)
        {
            Alert(info.attacker != null ? info.attacker.transform.position : transform.position - info.direction * 15f);
            Suppression = Mathf.Min(1.5f, Suppression + 0.5f);
        }

        protected virtual void OnDied(HealthSystem _, DamageInfo info)
        {
            onCommander.Remove(this);
            CoverFinder.Release(this);
            if (Agent != null) Agent.enabled = false;
            var body = GetComponent<Collider>();
            if (body != null) body.enabled = false;
            if (Rig != null) Rig.Dead = true;
        }
    }
}
