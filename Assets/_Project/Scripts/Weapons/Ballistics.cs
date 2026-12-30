using System;
using System.Collections.Generic;
using Joak.Core;
using UnityEngine;

namespace Joak.Weapons
{
    /// <summary>
    /// Hız ve yerçekimi olan mermi simülasyonu. Her kare kat edilen parça ışınla
    /// taranır; hızlı mermi ince engelin içinden geçemez.
    /// </summary>
    public sealed class Ballistics : MonoBehaviour
    {
        private struct Bullet
        {
            public Vector3 position;
            public Vector3 velocity;
            public float travelled;
            public WeaponData weapon;
            public GameObject owner;
            public Team team;
            public LineRenderer tracer;
        }

        public static Ballistics Instance { get; private set; }

        /// <summary>AI'nin ateş sesini duyması için: konum, duyulma yarıçapı, takım.</summary>
        public static event Action<Vector3, float, Team> ShotHeard;

        /// <summary>AI'nin baskı altında kalması için: parçanın başı, sonu, atanın takımı.</summary>
        public static event Action<Vector3, Vector3, Team> BulletPassed;

        private readonly List<Bullet> bullets = new List<Bullet>(64);
        private readonly RaycastHit[] hits = new RaycastHit[16];
        private int mask;
        private int shotCounter;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;
            mask = Physics.DefaultRaycastLayers;
            foreach (string layer in new[] { "Projectile", "Ragdoll", "Decal" })
            {
                int index = LayerMask.NameToLayer(layer);
                if (index >= 0) mask &= ~(1 << index);
            }
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
            Instance = null;
            ShotHeard = null;
            BulletPassed = null;
        }

        public void Fire(Vector3 origin, Vector3 direction, WeaponData weapon, GameObject owner, Team team)
        {
            if (weapon == null) return;

            var bullet = new Bullet
            {
                position = origin,
                velocity = direction.normalized * weapon.muzzleVelocity,
                weapon = weapon,
                owner = owner,
                team = team
            };

            shotCounter++;
            if (weapon.tracerEvery > 0 && shotCounter % weapon.tracerEvery == 0)
                bullet.tracer = CombatVfx.SpawnTracer(origin);

            bullets.Add(bullet);
            ShotHeard?.Invoke(origin, weapon.noiseRadius, team);
        }

        private void Update()
        {
            float delta = Time.deltaTime;
            if (delta <= 0f) return;

            for (int i = bullets.Count - 1; i >= 0; i--)
            {
                Bullet bullet = bullets[i];
                bullet.velocity += Physics.gravity * delta;
                Vector3 step = bullet.velocity * delta;
                float length = step.magnitude;
                Vector3 direction = step / Mathf.Max(length, 0.0001f);

                bool done = FindHit(bullet, direction, length, out RaycastHit hit);
                Vector3 end = done ? hit.point : bullet.position + step;
                BulletPassed?.Invoke(bullet.position, end, bullet.team);

                if (bullet.tracer != null)
                {
                    bullet.tracer.SetPosition(0, end - direction * Mathf.Min(7f, bullet.travelled + length));
                    bullet.tracer.SetPosition(1, end);
                }

                if (done)
                {
                    Resolve(bullet, hit, direction, bullet.travelled + hit.distance);
                }
                else
                {
                    bullet.position = end;
                    bullet.travelled += length;
                    done = bullet.travelled >= bullet.weapon.range;
                }

                if (done)
                {
                    CombatVfx.ReleaseTracer(bullet.tracer);
                    bullets[i] = bullets[bullets.Count - 1];
                    bullets.RemoveAt(bullets.Count - 1);
                }
                else
                {
                    bullets[i] = bullet;
                }
            }
        }

        private bool FindHit(in Bullet bullet, Vector3 direction, float length, out RaycastHit nearest)
        {
            nearest = default;
            int count = Physics.RaycastNonAlloc(bullet.position, direction, hits, length, mask,
                QueryTriggerInteraction.Ignore);
            bool found = false;
            Transform ownerTransform = bullet.owner != null ? bullet.owner.transform : null;

            for (int i = 0; i < count; i++)
            {
                if (ownerTransform != null && hits[i].transform.IsChildOf(ownerTransform)) continue;
                if (found && hits[i].distance >= nearest.distance) continue;
                nearest = hits[i];
                found = true;
            }

            return found;
        }

        private static void Resolve(in Bullet bullet, in RaycastHit hit, Vector3 direction, float travelled)
        {
            var target = hit.collider.GetComponentInParent<IDamageable>();
            if (target != null)
            {
                // Dost ateşi mermiyi durdurur ama hasar vermez.
                if (target.Team != bullet.team && target.IsAlive)
                {
                    float falloff = Mathf.InverseLerp(bullet.weapon.range * 0.4f, bullet.weapon.range, travelled);
                    target.ApplyDamage(new DamageInfo
                    {
                        amount = bullet.weapon.damage * Mathf.Lerp(1f, 0.55f, falloff),
                        point = hit.point,
                        direction = direction,
                        attacker = bullet.owner,
                        attackerTeam = bullet.team
                    });
                }

                CombatVfx.Impact(hit.point, hit.normal, SurfaceKind.Flesh, null);
                return;
            }

            var tag = hit.collider.GetComponentInParent<SurfaceTag>();
            CombatVfx.Impact(hit.point, hit.normal, tag != null ? tag.kind : SurfaceKind.Ground, hit.transform);
        }
    }
}
