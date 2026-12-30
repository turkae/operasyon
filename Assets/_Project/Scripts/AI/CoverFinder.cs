using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Joak.AI
{
    /// <summary>
    /// Tehdide karşı bel hizasını kapatan noktayı çevrede örnekleyerek bulur.
    /// Seçilen nokta sahiplenilir; iki karakter aynı sipere yığılmaz.
    /// </summary>
    public static class CoverFinder
    {
        private static readonly Dictionary<Object, Vector3> claims = new Dictionary<Object, Vector3>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => claims.Clear();

        public static void Release(Object owner)
        {
            if (!ReferenceEquals(owner, null)) claims.Remove(owner);
        }

        public static bool TryFind(Object owner, Vector3 around, Vector3 threat, float radius, out Vector3 point)
        {
            point = around;
            float best = float.MaxValue;
            int mask = Physics.DefaultRaycastLayers & ~LayerMask.GetMask("Player", "Squad", "Enemy", "Ragdoll", "Decal");
            float offset = Random.value * 36f;

            for (int ring = 1; ring <= 3; ring++)
            for (int i = 0; i < 10; i++)
            {
                Vector3 direction = Quaternion.Euler(0f, offset + i * 36f, 0f) * Vector3.forward;
                Vector3 candidate = around + direction * (radius * ring / 3f);
                if (!NavMesh.SamplePosition(candidate, out NavMeshHit sample, 1.2f, NavMesh.AllAreas)) continue;
                candidate = sample.position;

                Vector3 toThreat = threat - candidate;
                toThreat.y = 0f;
                if (toThreat.sqrMagnitude < 36f) continue;
                if (!Physics.Raycast(candidate + Vector3.up * 0.65f, toThreat.normalized, 1.5f, mask,
                        QueryTriggerInteraction.Ignore)) continue;
                if (IsClaimed(owner, candidate)) continue;

                bool canShootOver = !Physics.Raycast(candidate + Vector3.up * 1.6f, toThreat.normalized, 3f, mask,
                    QueryTriggerInteraction.Ignore);
                float score = (candidate - around).magnitude + (canShootOver ? 0f : 6f);
                if (score >= best) continue;
                best = score;
                point = candidate;
            }

            if (best == float.MaxValue) return false;
            claims[owner] = point;
            return true;
        }

        private static bool IsClaimed(Object owner, Vector3 point)
        {
            foreach (var claim in claims)
                if (claim.Key != owner && claim.Key != null && (claim.Value - point).sqrMagnitude < 1.4f) return true;
            return false;
        }
    }
}
