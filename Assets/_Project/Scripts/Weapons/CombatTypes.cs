using UnityEngine;

namespace Joak.Weapons
{
    public enum Team { Jandarma, Hostile, Neutral }

    public enum SurfaceKind { Ground, Metal, Glass, Wood, Flesh }

    public struct DamageInfo
    {
        public float amount;
        public Vector3 point;
        public Vector3 direction;
        public GameObject attacker;
        public Team attackerTeam;
    }

    public interface IDamageable
    {
        Team Team { get; }
        bool IsAlive { get; }
        void ApplyDamage(in DamageInfo info);
    }
}
