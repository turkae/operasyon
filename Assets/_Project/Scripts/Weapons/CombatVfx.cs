using Joak.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Joak.Weapons
{
    /// <summary>Kurşun izi, toz, izli mermi ve boş kovan havuzları.</summary>
    public static class CombatVfx
    {
        private const string DecalKey = "vfx.decal";
        private const string PuffKey = "vfx.puff";
        private const string TracerKey = "vfx.tracer";
        private const string ShellKey = "vfx.shell";

        private static readonly int TypeId = Shader.PropertyToID("_Type");
        private static readonly int SeedId = Shader.PropertyToID("_Seed");
        private static readonly int FadeId = Shader.PropertyToID("_Fade");

        private static Mesh quad;
        private static Mesh casing;
        private static Material fallbackParticle;
        private static Material brass;
        private static MaterialPropertyBlock block;

        private static AssetBindings Bindings =>
            GameManager.Instance != null ? GameManager.Instance.Bindings : null;

        public static Material ParticleMaterial
        {
            get
            {
                if (Bindings != null && Bindings.particleMaterial != null) return Bindings.particleMaterial;
                if (fallbackParticle == null) fallbackParticle = new Material(Shader.Find("JOAK/SoftParticle"));
                return fallbackParticle;
            }
        }

        public static Mesh Quad
        {
            get
            {
                if (quad != null) return quad;
                quad = new Mesh { name = "JoakQuad" };
                quad.vertices = new[]
                {
                    new Vector3(-0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f),
                    new Vector3(0.5f, 0.5f, 0f), new Vector3(0.5f, -0.5f, 0f)
                };
                quad.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
                quad.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
                quad.colors = new[] { Color.white, Color.white, Color.white, Color.white };
                quad.triangles = new[] { 0, 1, 2, 0, 2, 3 };
                return quad;
            }
        }

        private static bool Ensure()
        {
            PoolManager pool = PoolManager.Instance;
            if (pool == null) return false;
            if (pool.IsRegistered(DecalKey)) return true;

            pool.Register(DecalKey, CreateDecal, 16, 120);
            pool.Register(PuffKey, CreatePuff, 8, 40);
            pool.Register(TracerKey, CreateTracer, 8, 40);
            pool.Register(ShellKey, CreateShell, 12, 48);
            return true;
        }

        private static GameObject CreateDecal()
        {
            var go = new GameObject("BulletDecal");
            go.AddComponent<MeshFilter>().sharedMesh = Quad;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            Material material = Bindings != null ? Bindings.bulletDecalMaterial : null;
            renderer.sharedMaterial = material != null ? material : new Material(Shader.Find("JOAK/BulletDecal"));
            return go;
        }

        private static GameObject CreatePuff()
        {
            var go = new GameObject("ImpactPuff");
            var particles = go.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = particles.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.2f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 2.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
            main.gravityModifier = 0.25f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 16;

            ParticleSystem.EmissionModule emission = particles.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 9) });

            ParticleSystem.ShapeModule shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 28f;
            shape.radius = 0.02f;

            var fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0f, 1f) });
            ParticleSystem.ColorOverLifetimeModule color = particles.colorOverLifetime;
            color.enabled = true;
            color.color = fade;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = ParticleMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        private static GameObject CreateTracer()
        {
            var go = new GameObject("Tracer");
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = ParticleMaterial;
            line.positionCount = 2;
            line.startWidth = 0.035f;
            line.endWidth = 0.05f;
            line.startColor = new Color(1f, 0.55f, 0.15f, 0.2f);
            line.endColor = new Color(1f, 0.9f, 0.55f, 0.95f);
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.useWorldSpace = true;
            return go;
        }

        private static GameObject CreateShell()
        {
            if (casing == null)
            {
                GameObject source = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                casing = source.GetComponent<MeshFilter>().sharedMesh;
                source.SetActive(false);
                Object.Destroy(source);
            }

            if (brass == null)
            {
                Material surface = Bindings != null ? Bindings.surfaceMaterial : null;
                brass = surface != null
                    ? new Material(surface)
                    : new Material(Shader.Find("Universal Render Pipeline/Lit"));
                brass.color = new Color(0.78f, 0.58f, 0.22f);
                brass.SetFloat("_Metallic", 0.9f);
                brass.SetFloat("_Smoothness", 0.6f);
            }

            var go = new GameObject("Shell");
            var model = new GameObject("Model");
            model.transform.SetParent(go.transform, false);
            model.transform.localScale = new Vector3(0.012f, 0.026f, 0.012f);
            model.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            model.AddComponent<MeshFilter>().sharedMesh = casing;
            var renderer = model.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = brass;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            go.AddComponent<ShellCasing>();
            return go;
        }

        public static void Impact(Vector3 point, Vector3 normal, SurfaceKind surface, Transform hit)
        {
            if (!Ensure()) return;

            if (surface != SurfaceKind.Flesh)
            {
                Quaternion rotation = Quaternion.LookRotation(-normal) * Quaternion.Euler(0f, 0f, Random.value * 360f);
                GameObject decal = PoolManager.Instance.Spawn(DecalKey, point + normal * 0.006f, rotation, 25f);
                if (decal != null)
                {
                    float size = surface == SurfaceKind.Glass ? 0.32f : surface == SurfaceKind.Metal ? 0.11f : 0.2f;
                    decal.transform.localScale = new Vector3(size, size, size);

                    var renderer = decal.GetComponent<MeshRenderer>();
                    block ??= new MaterialPropertyBlock();
                    block.SetFloat(TypeId, surface == SurfaceKind.Glass ? 1f : surface == SurfaceKind.Metal ? 0f : 2f);
                    block.SetFloat(SeedId, Random.value * 100f);
                    block.SetFloat(FadeId, 1f);
                    renderer.SetPropertyBlock(block);

                    // Yalnızca ölçeksiz ebeveyne bağlanır; aksi halde iz çarpılır.
                    if (hit != null && (hit.lossyScale - Vector3.one).sqrMagnitude < 0.001f)
                        decal.transform.SetParent(hit, true);
                }
            }

            GameObject puff = PoolManager.Instance.Spawn(PuffKey, point, Quaternion.LookRotation(normal), 0.8f);
            if (puff != null && puff.TryGetComponent(out ParticleSystem particles))
            {
                ParticleSystem.MainModule main = particles.main;
                main.startColor = surface == SurfaceKind.Flesh ? new Color(0.45f, 0.03f, 0.02f) :
                    surface == SurfaceKind.Metal ? new Color(1f, 0.75f, 0.35f) :
                    surface == SurfaceKind.Glass ? new Color(0.85f, 0.92f, 0.96f) : new Color(0.55f, 0.44f, 0.31f);
                particles.Clear();
                particles.Play();
            }

            if (AudioManager.Instance != null && surface != SurfaceKind.Flesh)
            {
                Sfx sound = surface == SurfaceKind.Metal ? Sfx.ImpactMetal :
                    surface == SurfaceKind.Glass ? Sfx.ImpactGlass : Sfx.ImpactDirt;
                AudioManager.Instance.PlayAt(sound, point, 0.55f, 0.12f);
            }
        }

        /// <summary>İz ve ses bırakmayan toz bulutu (rotor rüzgârı).</summary>
        public static void Dust(Vector3 point)
        {
            if (!Ensure()) return;
            GameObject puff = PoolManager.Instance.Spawn(PuffKey, point, Quaternion.LookRotation(Vector3.up), 0.8f);
            if (puff == null || !puff.TryGetComponent(out ParticleSystem particles)) return;
            ParticleSystem.MainModule main = particles.main;
            main.startColor = new Color(0.62f, 0.52f, 0.38f);
            particles.Clear();
            particles.Play();
        }

        public static LineRenderer SpawnTracer(Vector3 origin)
        {
            if (!Ensure()) return null;
            GameObject tracer = PoolManager.Instance.Spawn(TracerKey, origin, Quaternion.identity);
            if (tracer == null || !tracer.TryGetComponent(out LineRenderer line)) return null;
            line.SetPosition(0, origin);
            line.SetPosition(1, origin);
            return line;
        }

        public static void ReleaseTracer(LineRenderer tracer)
        {
            if (tracer != null && PoolManager.Instance != null) PoolManager.Instance.Release(tracer.gameObject);
        }

        public static void EjectShell(Vector3 position, Quaternion rotation, Vector3 velocity)
        {
            if (!Ensure()) return;
            GameObject shell = PoolManager.Instance.Spawn(ShellKey, position, rotation, 4f);
            if (shell != null && shell.TryGetComponent(out ShellCasing body)) body.Launch(velocity);
        }
    }
}
