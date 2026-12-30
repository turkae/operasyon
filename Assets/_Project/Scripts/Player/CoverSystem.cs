using UnityEngine;

namespace Joak.Player
{
    /// <summary>Bel hizasında engel, baş hizasında boşluk varsa alçak siper sayar.</summary>
    public sealed class CoverSystem : MonoBehaviour
    {
        [SerializeField] private float reach = 0.95f;

        public bool InCover { get; private set; }
        public bool LowCover { get; private set; }

        private float timer;
        private int mask;

        private void Awake()
        {
            mask = Physics.DefaultRaycastLayers;
            foreach (string layer in new[] { "Player", "Squad", "Enemy", "Ragdoll", "Decal", "Projectile" })
            {
                int index = LayerMask.NameToLayer(layer);
                if (index >= 0) mask &= ~(1 << index);
            }
        }

        public void Tick(Vector3 facing)
        {
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            timer = 0.12f;

            facing.y = 0f;
            facing.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, facing);

            InCover = false;
            LowCover = false;
            Probe(facing);
            Probe(right);
            Probe(-right);
            Probe(-facing);
        }

        private void Probe(Vector3 direction)
        {
            if (LowCover) return;

            Vector3 feet = transform.position;
            if (!Physics.Raycast(feet + Vector3.up * 0.6f, direction, reach, mask, QueryTriggerInteraction.Ignore))
                return;

            InCover = true;
            LowCover = !Physics.Raycast(feet + Vector3.up * 1.65f, direction, reach + 0.3f, mask,
                QueryTriggerInteraction.Ignore);
        }
    }
}
