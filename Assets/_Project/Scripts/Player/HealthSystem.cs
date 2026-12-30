using System;
using System.Collections.Generic;
using Joak.Core;
using Joak.Weapons;
using UnityEngine;

namespace Joak.Player
{
    /// <summary>Can, bölgesel hasar, yenilenme ve görev istatistiği bildirimi.</summary>
    [DisallowMultipleComponent]
    public sealed class HealthSystem : MonoBehaviour, IDamageable
    {
        private static readonly List<HealthSystem> all = new List<HealthSystem>();
        public static IReadOnlyList<HealthSystem> All => all;

        public Team team = Team.Jandarma;
        [Min(1f)] public float maxHealth = 100f;
        public bool isCommander;
        public bool countsAsSquad;
        public bool regenerates;
        [Tooltip("Senaryo gereği hayatta kalır; canı 1'in altına inmez.")]
        public bool essential;
        [Range(0.1f, 1f)] public float armor = 1f;

        /// <summary>Teslim olan veya ölü taklidi yapan; AI kendiliğinden hedef almaz.</summary>
        public bool IgnoredByAi { get; set; }
        /// <summary>Oyuncu gelmeden önceki senaryo çatışmasında hasar işlenmez.</summary>
        public bool Invulnerable { get; set; }
        /// <summary>1 ayakta, daha küçük değer çömelmiş duruş.</summary>
        public float Posture { get; set; } = 1f;
        public float Health { get; private set; }
        public bool IsAlive { get; private set; } = true;
        public Team Team => team;
        public Vector3 AimPoint => transform.position + Vector3.up * (1.25f * Posture);

        /// <summary>İsabet işareti gibi genel dinleyiciler için.</summary>
        public static event Action<HealthSystem, DamageInfo> AnyDamaged;
        public event Action<HealthSystem, DamageInfo> Damaged;
        public event Action<HealthSystem, DamageInfo> Died;

        private float regenTimer;

        private void Awake() => Health = maxHealth;

        private void OnEnable() => all.Add(this);

        private void OnDisable() => all.Remove(this);

        public void Restore()
        {
            Health = maxHealth;
            IsAlive = true;
        }

        private void Update()
        {
            if (!regenerates || !IsAlive || Health >= maxHealth) return;
            regenTimer -= Time.deltaTime;
            if (regenTimer <= 0f) Health = Mathf.Min(maxHealth, Health + 14f * Time.deltaTime);
        }

        public void ApplyDamage(in DamageInfo info)
        {
            if (!IsAlive || Invulnerable) return;

            float height = (info.point.y - transform.position.y) / Mathf.Max(0.1f, Posture);
            float multiplier = height > 1.55f ? 2.6f : height < 0.85f ? 0.7f : armor;
            Health = Mathf.Max(essential ? 1f : 0f, Health - info.amount * multiplier);
            regenTimer = 5f;

            if (isCommander && HapticsManager.Instance != null) HapticsManager.Instance.Damage();
            Damaged?.Invoke(this, info);
            AnyDamaged?.Invoke(this, info);

            if (Health <= 0f) Die(info);
        }

        private void Die(in DamageInfo info)
        {
            IsAlive = false;
            MissionDirector director = MissionDirector.Instance;
            if (director != null)
            {
                if (team == Team.Hostile && info.attackerTeam == Team.Jandarma) director.RegisterEnemyNeutralized();
                if (countsAsSquad) director.RegisterSquadCasualty();
                if (isCommander) director.NotifyPlayerDown();
            }

            Died?.Invoke(this, info);
        }
    }
}
