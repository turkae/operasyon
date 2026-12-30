using Joak.AI;
using Joak.Player;
using Joak.Weapons;
using UnityEngine;

namespace Joak.World
{
    /// <summary>
    /// Yapay zekâ ve silahları denemek için çatışma alanı: tim, pusucular, devriye
    /// ve siperler. Harita modülü eklendiğinde sahneden kaldırılır.
    /// </summary>
    public sealed class SandboxRange : MonoBehaviour
    {
        private PlayerSpawner spawner;

        private void Start()
        {
            BuildCover();
            gameObject.AddComponent<RuntimeNavMesh>().Build(new Bounds(transform.position + new Vector3(0f, 2f, 25f),
                new Vector3(120f, 12f, 130f)));

            SquadCommanderAI squad = SquadCommanderAI.Instance;
            for (int i = 0; i < 10; i++)
            {
                SquadGroup group = i < 4 ? SquadGroup.Green : i < 8 ? SquadGroup.Yellow : SquadGroup.Support;
                var position = new Vector3(i % 2 == 0 ? -1.7f : 1.7f, 0f, -5f - i / 2 * 1.7f);
                NpcFactory.Operator(transform.position + position, Quaternion.identity, group, i, squad);
            }

            Quaternion south = Quaternion.Euler(0f, 180f, 0f);
            Vector3[] road =
            {
                new Vector3(-16f, 0f, 42f), new Vector3(-8f, 0f, 46f), new Vector3(-1f, 0f, 40f),
                new Vector3(7f, 0f, 48f), new Vector3(15f, 0f, 43f), new Vector3(2f, 0f, 55f)
            };
            for (int i = 0; i < road.Length; i++)
                NpcFactory.Enemy(transform.position + road[i], south,
                    i % 3 == 0 ? EnemyRole.Defender : EnemyRole.Assault, EnemyForces.Road);
            NpcFactory.Enemy(transform.position + new Vector3(-4f, 0f, 30f), south, EnemyRole.FalseSurrender,
                EnemyForces.Road);
            NpcFactory.Sniper(transform.position + new Vector3(12f, 0f, 72f), south, EnemyForces.Road);

            AmbushPatrolAI survivor = NpcFactory.Patrol(transform.position + new Vector3(14f, 0f, 8f),
                Quaternion.identity, PatrolRole.Survivor);
            NpcFactory.Patrol(transform.position + new Vector3(12.4f, 0f, 8f), Quaternion.identity,
                PatrolRole.Wounded, "intro_05");
            NpcFactory.Patrol(transform.position + new Vector3(15.6f, 0f, 8f), Quaternion.identity,
                PatrolRole.Wounded, "intro_06");
            NpcFactory.PlayingDead(transform.position + new Vector3(9f, 0f, 11f), south, survivor);

            spawner = FindObjectOfType<PlayerSpawner>();
        }

        private void Update()
        {
            SquadCommanderAI squad = SquadCommanderAI.Instance;
            if (squad != null && squad.Leader == null && spawner != null && spawner.Player != null)
                squad.Leader = spawner.Player.transform;
        }

        private void BuildCover()
        {
            var barrel = new Color(0.55f, 0.09f, 0.06f);
            var container = new Color(0.18f, 0.26f, 0.14f);
            var concrete = new Color(0.55f, 0.54f, 0.5f);
            Cover(PrimitiveType.Cylinder, new Vector3(-3f, 0.55f, 5f), new Vector3(0.7f, 0.55f, 0.7f), barrel, SurfaceKind.Metal);
            Cover(PrimitiveType.Cylinder, new Vector3(-2.2f, 0.55f, 5.3f), new Vector3(0.7f, 0.55f, 0.7f), barrel, SurfaceKind.Metal);
            Cover(PrimitiveType.Cube, new Vector3(3.5f, 0.55f, 7f), new Vector3(2.6f, 1.1f, 0.6f), concrete, SurfaceKind.Ground);
            Cover(PrimitiveType.Cube, new Vector3(14f, 0.55f, 9.6f), new Vector3(4.6f, 1.1f, 0.6f), concrete, SurfaceKind.Ground);
            Cover(PrimitiveType.Cube, new Vector3(-13f, 1.3f, 22f), new Vector3(2.4f, 2.6f, 6f), container, SurfaceKind.Metal);
            for (int i = 0; i < 9; i++)
            {
                float x = -18f + i * 4.5f;
                float z = i % 2 == 0 ? 39f : 24f;
                Cover(PrimitiveType.Cube, new Vector3(x, 0.55f, z), new Vector3(2f, 1.1f, 0.6f), concrete, SurfaceKind.Ground);
            }
        }

        private void Cover(PrimitiveType shape, Vector3 position, Vector3 scale, Color color, SurfaceKind surface)
        {
            GameObject cover = GameObject.CreatePrimitive(shape);
            cover.name = "Cover_" + shape;
            cover.transform.SetParent(transform, false);
            cover.transform.localPosition = position;
            cover.transform.localScale = scale;
            int layer = LayerMask.NameToLayer("Cover");
            if (layer >= 0) cover.layer = layer;
            cover.GetComponent<MeshRenderer>().sharedMaterial = SurfaceMaterials.Get(color, 0.2f);
            cover.AddComponent<SurfaceTag>().kind = surface;
        }
    }
}
