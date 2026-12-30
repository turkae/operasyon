using Joak.Core;
using UnityEngine;

namespace Joak.Weapons
{
    /// <summary>Rigidbody kullanmayan hafif kovan fiziği: düşer, seker, durur.</summary>
    public sealed class ShellCasing : MonoBehaviour
    {
        private Vector3 velocity;
        private Vector3 spin;
        private int bounces;
        private float floorHeight;
        private bool resting;

        public void Launch(Vector3 initialVelocity)
        {
            velocity = initialVelocity;
            spin = Random.insideUnitSphere * 900f;
            bounces = 0;
            resting = false;
            int mask = Physics.DefaultRaycastLayers & ~LayerMask.GetMask("Player", "Squad", "Enemy");
            floorHeight = Physics.Raycast(transform.position, Vector3.down, out RaycastHit hit, 5f, mask,
                QueryTriggerInteraction.Ignore)
                ? hit.point.y
                : transform.position.y - 1.4f;
        }

        private void Update()
        {
            if (resting) return;

            float delta = Time.deltaTime;
            velocity += Physics.gravity * delta;
            Vector3 position = transform.position + velocity * delta;
            transform.Rotate(spin * delta, Space.Self);

            if (position.y <= floorHeight + 0.01f && velocity.y < 0f)
            {
                position.y = floorHeight + 0.01f;
                if (bounces == 0 && AudioManager.Instance != null)
                    AudioManager.Instance.PlayAt(Sfx.ShellDrop, position, 0.35f, 0.15f);

                bounces++;
                velocity = new Vector3(velocity.x * 0.45f, -velocity.y * 0.3f, velocity.z * 0.45f);
                spin *= 0.4f;
                resting = bounces >= 3;
            }

            transform.position = position;
        }
    }
}
