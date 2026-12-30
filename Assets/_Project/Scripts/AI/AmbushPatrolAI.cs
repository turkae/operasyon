using Joak.Core;
using Joak.Player;
using Joak.Weapons;
using UnityEngine;

namespace Joak.AI
{
    public enum PatrolRole { Survivor, Wounded }

    /// <summary>
    /// Pusuya düşen asayiş devriyesi. İki asker vurulup yerde kalır; sağ kalan
    /// tabancayla direnir, mermisi bitince ölü düşmandan AK alır, kurtarılınca selam verir.
    /// </summary>
    public sealed class AmbushPatrolAI : NpcCombatant
    {
        public PatrolRole role = PatrolRole.Survivor;
        [Tooltip("Yaralının vurulduğu replik kimliği.")]
        public string fallsOnLine = "intro_05";

        private Vector3 post;
        private EnemyAI lootSource;
        private float peekTimer;
        private float saluteTimer;
        private bool peeking = true;
        private bool down;
        private bool subscribed;

        public bool IsDown => down;

        protected override void Awake()
        {
            base.Awake();
            unlimitedAmmo = false;
            spreadDegrees = 2.6f;
            burst = new Vector2Int(1, 2);
            burstPause = new Vector2(0.8f, 1.8f);
        }

        private void Start()
        {
            post = transform.position;
            if (MissionDirector.Instance != null)
            {
                MissionDirector.Instance.SignalReceived += OnSignal;
                MissionDirector.Instance.PhaseChanged += OnPhase;
            }

            if (RadioDialogueSystem.Instance != null) RadioDialogueSystem.Instance.LineStarted += OnLine;
            subscribed = true;
        }

        private void OnDestroy()
        {
            if (!subscribed) return;
            if (MissionDirector.Instance != null)
            {
                MissionDirector.Instance.SignalReceived -= OnSignal;
                MissionDirector.Instance.PhaseChanged -= OnPhase;
            }

            if (RadioDialogueSystem.Instance != null) RadioDialogueSystem.Instance.LineStarted -= OnLine;
        }

        private void OnLine(DialogueLine line)
        {
            if (role == PatrolRole.Wounded && line.id == fallsOnLine) Fall();
        }

        private void OnPhase(MissionPhase phase)
        {
            // Sinematik atlanmış olsa da yaralılar yerde olur.
            if (role == PatrolRole.Wounded && phase != MissionPhase.AmbushIntro) Fall();
        }

        private void OnSignal(MissionSignal signal)
        {
            if (signal == MissionSignal.SurvivorRescued && role == PatrolRole.Survivor) saluteTimer = 3f;
        }

        public void Fall()
        {
            if (down || Rig == null) return;
            down = true;
            StopMoving();
            if (Agent != null) Agent.enabled = false;
            var body = GetComponent<Collider>();
            if (body != null) body.enabled = false;

            Health.team = Team.Neutral;
            HoldFire = true;
            Rig.Lying = true;
            Rig.Speed = 0f;
            Rig.Crouched = false;
            Rig.Aiming = false;
            if (weaponModel != null) weaponModel.gameObject.SetActive(false);
            if (GetComponent<Carryable>() == null) gameObject.AddComponent<Carryable>();
        }

        protected override void Update()
        {
            if (down) return;
            base.Update();

            if (Rig == null) return;
            saluteTimer -= Time.deltaTime;
            Rig.Salute = saluteTimer > 0f;
        }

        protected override void Think()
        {
            if (lootSource != null)
            {
                Loot();
                return;
            }

            if (Vector3.Distance(transform.position, post) > 1f && MoveTo(post, 4f)) return;
            StopMoving();

            peekTimer -= 0.28f;
            if (peekTimer <= 0f)
            {
                peeking = !peeking;
                peekTimer = peeking ? Random.Range(1.5f, 2.5f) : Random.Range(1f, 2f);
            }

            Crouching = !peeking && Alerted && saluteTimer <= 0f;
            HoldFire = Crouching || !Alerted || saluteTimer > 0f;
        }

        protected override void OnOutOfAmmo()
        {
            if (lootSource != null) return;

            float nearest = 30f * 30f;
            foreach (NpcCombatant body in EnemyForces.Fallen)
            {
                if (!(body is EnemyAI enemy) || enemy.Weapon.Data.id != WeaponId.AssaultRifle) continue;
                float distance = (enemy.transform.position - transform.position).sqrMagnitude;
                if (distance >= nearest) continue;
                nearest = distance;
                lootSource = enemy;
            }
        }

        private void Loot()
        {
            HoldFire = true;
            Crouching = false;
            if (!Near(lootSource.transform.position, 1.4f) && MoveTo(lootSource.transform.position, 4.5f)) return;

            if (lootSource.TryLoot())
            {
                Equip(WeaponId.AssaultRifle);
                unlimitedAmmo = true;
                burst = new Vector2Int(2, 4);
            }

            lootSource = null;
        }
    }
}
