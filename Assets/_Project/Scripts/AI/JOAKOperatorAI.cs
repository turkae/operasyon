using Joak.Player;
using Joak.Weapons;
using UnityEngine;
using UnityEngine.AI;

namespace Joak.AI
{
    /// <summary>Tim askeri: verilen emri uygular, temas olunca siper alıp ateş eder.</summary>
    public sealed class JOAKOperatorAI : NpcCombatant
    {
        public SquadGroup group = SquadGroup.Green;
        [Range(0, 9)] public int slot;

        public SquadOrder Order { get; private set; } = SquadOrder.Follow;
        public bool IsAboard { get; private set; }

        private SquadCommanderAI commander;
        private Vector3 orderPoint;
        private Vector3 facing = Vector3.forward;
        private Vector3 coverPoint;
        private bool hasCover;
        private float coverTimer;
        private float boundTimer;
        private bool bounding = true;
        private ISquadTransport transport;
        private int seat;
        private bool boarding;

        public void Assign(SquadCommanderAI squad) => commander = squad;

        public void SetOrder(SquadOrder order, Vector3 point, Vector3 forward)
        {
            Order = order;
            orderPoint = point;
            facing = forward.sqrMagnitude > 0.01f ? forward.normalized : transform.forward;
            boarding = false;
            hasCover = false;
            coverTimer = 0f;
            CoverFinder.Release(this);
        }

        public void Board(ISquadTransport vehicle, int seatIndex)
        {
            if (vehicle == null || IsAboard || !Health.IsAlive) return;
            transport = vehicle;
            seat = seatIndex;
            boarding = true;
        }

        public void Dismount()
        {
            if (!IsAboard || transport == null) return;
            IsAboard = false;
            Transform door = transport.DoorFor(seat);
            transform.SetParent(null, true);
            Vector3 position = door.position;
            if (NavMesh.SamplePosition(position, out NavMeshHit sample, 3f, NavMesh.AllAreas)) position = sample.position;
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(Vector3.ProjectOnPlane(door.forward, Vector3.up)));
            gameObject.SetActive(true);
            if (Agent != null) Agent.enabled = true;
            SetOrder(SquadOrder.Follow, position, transform.forward);
        }

        protected override void Think()
        {
            if (boarding)
            {
                Embark();
                return;
            }

            HoldFire = commander != null && !commander.WeaponsFree;
            coverTimer -= 0.28f;
            boundTimer -= 0.28f;
            bool contact = Target != null && TargetVisible && !HoldFire;

            switch (Order)
            {
                case SquadOrder.Follow: Follow(contact); break;
                case SquadOrder.HoldAndFire: Hold(contact); break;
                case SquadOrder.Assault: Assault(contact); break;
                case SquadOrder.MoveToPoint: Station(orderPoint + Spread(1.6f), facing, contact); break;
                case SquadOrder.SecureArea: Secure(contact); break;
                default: Follow(contact); break;
            }
        }

        private void Follow(bool contact)
        {
            Transform leader = commander != null ? commander.Leader : null;
            if (leader == null)
            {
                StopMoving();
                return;
            }

            // İkili kol düzeni: komutanın arkasında sağlı sollu.
            var offset = new Vector3(slot % 2 == 0 ? -1.7f : 1.7f, 0f, -2f - slot / 2 * 1.7f);
            Vector3 spot = leader.position + leader.rotation * offset;
            float distance = Vector3.Distance(transform.position, spot);

            if (distance > (contact ? 9f : 1.6f))
            {
                Crouching = false;
                MoveTo(spot, distance > 8f ? 6.2f : 4.3f);
                return;
            }

            StopMoving();
            Crouching = contact && Suppression > 0.5f;
            if (!contact) Turn(leader.forward);
        }

        private void Hold(bool contact)
        {
            if (contact && coverTimer <= 0f && !hasCover)
            {
                coverTimer = 3f;
                hasCover = CoverFinder.TryFind(this, orderPoint, ThreatPosition, 8f, out coverPoint);
            }

            Vector3 spot = hasCover ? coverPoint : orderPoint + Spread(1.4f);
            if (!Near(spot, 0.9f) && MoveTo(spot, 4.6f))
            {
                Crouching = false;
                return;
            }

            StopMoving();
            Crouching = !contact || Suppression > 0.6f;
            if (!contact) Turn(facing);
        }

        private void Assault(bool contact)
        {
            if (boundTimer <= 0f)
            {
                bounding = !bounding;
                boundTimer = bounding ? Random.Range(1.6f, 2.6f) : Random.Range(1f, 2f);
            }

            Vector3 goal = orderPoint + Spread(2f);
            if (Near(goal, 1.5f))
            {
                Station(goal, facing, contact);
                return;
            }

            // Sıçrama: kısa koşu, ardından çömelip ateş.
            if (bounding || !contact)
            {
                Crouching = false;
                MoveTo(goal, 5.2f);
            }
            else
            {
                StopMoving();
                Crouching = true;
            }
        }

        private void Secure(bool contact)
        {
            float angle = slot * 36f * Mathf.Deg2Rad;
            var outward = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            Station(orderPoint + outward * 7f, outward, contact);
        }

        private void Station(Vector3 spot, Vector3 look, bool contact)
        {
            if (!Near(spot, 0.9f) && MoveTo(spot, 4.4f))
            {
                Crouching = false;
                return;
            }

            StopMoving();
            Crouching = Order == SquadOrder.SecureArea || Suppression > 0.5f;
            if (!contact) Turn(look);
        }

        private Vector3 Spread(float spacing)
        {
            int column = slot % 4;
            int row = slot / 4;
            Quaternion rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(facing, Vector3.up).normalized);
            return rotation * new Vector3((column - 1.5f) * spacing, 0f, -row * spacing);
        }

        private void Turn(Vector3 direction)
        {
            direction.y = 0f;
            if (!Moving && direction.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation,
                    Quaternion.LookRotation(direction), 80f);
        }

        private void Embark()
        {
            HoldFire = true;
            Crouching = false;
            Transform door = transport.DoorFor(seat);
            if (!Near(door.position, 1.3f) && MoveTo(door.position, 5f)) return;

            BoardNow();
        }

        /// <summary>Atanmış koltuğa hemen oturur.</summary>
        public void BoardNow()
        {
            if (!boarding || transport == null) return;
            boarding = false;
            IsAboard = true;
            CoverFinder.Release(this);
            if (Agent != null) Agent.enabled = false;
            transform.SetParent(transport.SeatFor(seat), false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            gameObject.SetActive(false);
            if (commander != null) commander.NotifyBoarded();
        }

        protected override void OnDied(HealthSystem health, DamageInfo info)
        {
            base.OnDied(health, info);
            if (commander != null) commander.NotifyRosterChanged();
        }
    }
}
