using Joak.Player;
using Joak.Weapons;
using UnityEngine;

namespace Joak.AI
{
    public enum EnemyRole { Assault, Defender, BedShooter, FalseSurrender }

    /// <summary>
    /// Pusucu: siper alır, kalkıp ateş eder, yandan dolanır, pikap kasasından atış
    /// yapar, gerekirse depoya kaçar ya da teslim olur gibi yapıp tabanca çeker.
    /// </summary>
    public sealed class EnemyAI : NpcCombatant
    {
        private enum State { Guard, Combat, Retreat, Surrender }

        public EnemyRole role = EnemyRole.Assault;
        public string group;
        [Min(1f)] public float surrenderDistance = 9f;

        private State state = State.Guard;
        private Vector3 home;
        private Vector3 coverPoint;
        private bool hasCover;
        private float repositionTimer;
        private float peekTimer;
        private bool peeking = true;
        private float surrenderTimer;
        private bool surrendered;

        public void Join(string groupId)
        {
            EnemyForces.Remove(group, this);
            group = groupId;
            EnemyForces.Register(group, this);
        }

        private void Start()
        {
            home = transform.position;
            repositionTimer = Random.Range(0.5f, 2f);
        }

        public void Retreat(Vector3 rallyPoint, string newGroup)
        {
            if (!Health.IsAlive || Agent == null) return;
            Join(newGroup);
            state = State.Retreat;
            coverPoint = rallyPoint + new Vector3(Random.Range(-6f, 6f), 0f, Random.Range(-6f, 6f));
            HoldFire = true;
            CoverFinder.Release(this);
        }

        protected override void Think()
        {
            peekTimer -= 0.28f;
            repositionTimer -= 0.28f;

            if (role == EnemyRole.FalseSurrender && !surrendered && TrySurrender()) return;

            switch (state)
            {
                case State.Guard:
                    if (Alerted) state = State.Combat;
                    break;
                case State.Combat:
                    Fight();
                    break;
                case State.Retreat:
                    Crouching = false;
                    MoveTo(coverPoint, 5.4f);
                    if (Near(coverPoint, 2f))
                    {
                        state = State.Combat;
                        role = EnemyRole.Defender;
                        home = transform.position;
                        hasCover = false;
                        HoldFire = false;
                    }

                    break;
                case State.Surrender:
                    Surrender();
                    break;
            }
        }

        private void Fight()
        {
            if (role == EnemyRole.BedShooter)
            {
                Peek();
                return;
            }

            if (repositionTimer <= 0f)
            {
                repositionTimer = Random.Range(5f, 10f);
                Vector3 anchor = role == EnemyRole.Defender ? home : transform.position;

                // Ara sıra tehdidin yanından dolanmayı dener.
                if (role == EnemyRole.Assault && Random.value < 0.35f)
                {
                    Vector3 toThreat = ThreatPosition - transform.position;
                    toThreat.y = 0f;
                    Vector3 side = Vector3.Cross(Vector3.up, toThreat.normalized) * (Random.value < 0.5f ? -1f : 1f);
                    anchor = transform.position + side * 10f + toThreat.normalized * 5f;
                }

                hasCover = CoverFinder.TryFind(this, anchor, ThreatPosition, 8f, out coverPoint);
            }

            if (hasCover && !Near(coverPoint, 0.8f))
            {
                Crouching = false;
                MoveTo(coverPoint, 4.2f);
                return;
            }

            StopMoving();
            Peek();
        }

        private void Peek()
        {
            if (peekTimer <= 0f)
            {
                peeking = !peeking || Suppression < 0.4f && !Crouching;
                peekTimer = peeking ? Random.Range(1.8f, 3.2f) : Random.Range(0.8f, 1.8f) + Suppression;
            }

            Crouching = (hasCover || role == EnemyRole.BedShooter) && !peeking;
            HoldFire = Crouching;
        }

        private bool TrySurrender()
        {
            if (Target == null || !TargetVisible || Target.team != Team.Jandarma
                || !Near(Target.transform.position, surrenderDistance)) return false;

            surrendered = true;
            state = State.Surrender;
            surrenderTimer = 2.4f;
            StopMoving();
            Crouching = false;
            HoldFire = true;
            Health.IgnoredByAi = true;
            Rig.HandsUp = true;
            return true;
        }

        private void Surrender()
        {
            StopMoving();
            surrenderTimer -= 0.28f;
            if (surrenderTimer > 0f) return;

            Rig.HandsUp = false;
            Health.IgnoredByAi = false;
            Equip(WeaponId.Pistol);
            HoldFire = false;
            role = EnemyRole.Defender;
            home = transform.position;
            state = State.Combat;
        }

        protected override void OnDied(HealthSystem health, DamageInfo info)
        {
            base.OnDied(health, info);
            if (Rig != null) Rig.HandsUp = false;
            EnemyForces.ReportDeath(group, this);
        }

        /// <summary>Yerdeki tüfek alınınca modelden kaldırılır.</summary>
        public bool TryLoot()
        {
            if (Health.IsAlive || weaponModel == null || Weapon.Data.id != WeaponId.AssaultRifle
                || !weaponModel.gameObject.activeSelf) return false;
            weaponModel.gameObject.SetActive(false);
            return true;
        }

        private void OnDestroy() => EnemyForces.Remove(group, this);
    }
}
