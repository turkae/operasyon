using System.Collections.Generic;
using Joak.Core;
using Joak.Weapons;
using Joak.World;
using UnityEngine;

namespace Joak.Player
{
    /// <summary>Sis bombası: bulut, yapay zekânın görüş hattını keser.</summary>
    public sealed class SmokeGrenade : MonoBehaviour
    {
        private const float Radius = 4f;
        private static readonly List<SmokeGrenade> clouds = new List<SmokeGrenade>();

        private Vector3 velocity;
        private float age;
        private float puffTimer;
        private bool landed;
        private Transform[] puffs;

        public static void Throw(Vector3 from, Vector3 direction)
        {
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            body.name = "SmokeGrenade";
            Collider shape = body.GetComponent<Collider>();
            shape.enabled = false;
            Destroy(shape);
            body.transform.position = from;
            body.transform.localScale = new Vector3(0.09f, 0.08f, 0.09f);
            body.GetComponent<MeshRenderer>().sharedMaterial = SurfaceMaterials.Get(new Color(0.2f, 0.25f, 0.18f));
            body.AddComponent<SmokeGrenade>().velocity = direction.normalized * 13f + Vector3.up * 3f;
        }

        /// <summary>Doğru parçası açık bir buluttan geçiyorsa true.</summary>
        public static bool Blocks(Vector3 from, Vector3 to)
        {
            Vector3 segment = to - from;
            float length = Mathf.Max(0.01f, segment.sqrMagnitude);
            foreach (SmokeGrenade cloud in clouds)
            {
                Vector3 center = cloud.transform.position + Vector3.up * 1.2f;
                float t = Mathf.Clamp01(Vector3.Dot(center - from, segment) / length);
                if ((from + segment * t - center).sqrMagnitude < Radius * Radius) return true;
            }

            return false;
        }

        private void Update()
        {
            float delta = Time.deltaTime;
            age += delta;

            if (!landed)
            {
                velocity += Physics.gravity * delta;
                Vector3 step = velocity * delta;
                if (Physics.Raycast(transform.position, step.normalized, out RaycastHit hit, step.magnitude + 0.05f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || age > 3f)
                {
                    landed = true;
                    age = 0f;
                    if (hit.collider != null) transform.position = hit.point;
                    clouds.Add(this);
                    BuildCloud();
                }
                else
                {
                    transform.position += step;
                }

                return;
            }

            puffTimer -= delta;
            float grow = Mathf.Clamp01(age / 1.5f) * Mathf.Clamp01((14f - age) / 2f);
            for (int i = 0; i < puffs.Length; i++)
            {
                float angle = i * 2.4f + age * 0.15f;
                puffs[i].position = transform.position + new Vector3(Mathf.Cos(angle) * (0.4f + i % 3),
                    0.7f + (i % 4) * 0.45f, Mathf.Sin(angle) * (0.4f + i % 3));
                puffs[i].localScale = Vector3.one * (3.2f * grow);
                if (Camera.main != null) puffs[i].rotation = Camera.main.transform.rotation;
            }

            if (age > 14f) Destroy(gameObject);
        }

        private void BuildCloud()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlayAt(Sfx.Reload, transform.position);
            Material material = CombatVfx.ParticleMaterial;
            puffs = new Transform[14];
            for (int i = 0; i < puffs.Length; i++)
            {
                var puff = new GameObject("Smoke");
                puff.AddComponent<MeshFilter>().sharedMesh = CombatVfx.Quad;
                var renderer = puff.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var block = new MaterialPropertyBlock();
                block.SetColor("_Color", new Color(0.72f, 0.74f, 0.75f, 0.75f));
                renderer.SetPropertyBlock(block);
                puffs[i] = puff.transform;
                puffs[i].localScale = Vector3.zero;
            }
        }

        private void OnDestroy()
        {
            clouds.Remove(this);
            if (puffs == null) return;
            foreach (Transform puff in puffs)
                if (puff != null) Destroy(puff.gameObject);
        }
    }
}
