using Joak.Player;
using Joak.Weapons;
using UnityEngine;

namespace Joak.World
{
    /// <summary>
    /// Oyuncu ve silahları denemek için atış alanı: sabit hedefler ve siperler.
    /// Harita modülü eklendiğinde sahneden kaldırılır.
    /// </summary>
    public sealed class SandboxRange : MonoBehaviour
    {
        private static readonly Vector3[] TargetPositions =
        {
            new Vector3(-7f, 0f, 16f), new Vector3(0f, 0f, 22f), new Vector3(6.5f, 0f, 18f),
            new Vector3(-12f, 0f, 34f), new Vector3(11f, 0f, 45f)
        };

        private void Start()
        {
            foreach (Vector3 position in TargetPositions) SpawnTarget(transform.position + position);

            var barrel = new Color(0.55f, 0.09f, 0.06f);
            var container = new Color(0.18f, 0.26f, 0.14f);
            var concrete = new Color(0.55f, 0.54f, 0.5f);
            Cover(PrimitiveType.Cylinder, new Vector3(-3f, 0.55f, 5f), new Vector3(0.7f, 0.55f, 0.7f), barrel, SurfaceKind.Metal);
            Cover(PrimitiveType.Cylinder, new Vector3(-2.2f, 0.55f, 5.3f), new Vector3(0.7f, 0.55f, 0.7f), barrel, SurfaceKind.Metal);
            Cover(PrimitiveType.Cube, new Vector3(3.5f, 0.55f, 7f), new Vector3(2.6f, 1.1f, 0.6f), concrete, SurfaceKind.Ground);
            Cover(PrimitiveType.Cube, new Vector3(10f, 1.3f, 14f), new Vector3(2.4f, 2.6f, 6f), container, SurfaceKind.Metal);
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

        private void SpawnTarget(Vector3 position)
        {
            var root = new GameObject("Target");
            root.transform.SetParent(transform, false);
            root.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 180f, 0f));
            int layer = LayerMask.NameToLayer("Enemy");
            if (layer >= 0) root.layer = layer;

            var capsule = root.AddComponent<CapsuleCollider>();
            capsule.radius = 0.3f;
            capsule.height = 1.82f;
            capsule.center = new Vector3(0f, 0.91f, 0f);

            var health = root.AddComponent<HealthSystem>();
            health.team = Team.Hostile;

            CharacterRig rig = ProceduralCharacterRigBuilder.Build(CharacterLook.Hostile, root.transform);
            rig.SetWeapon(ProceduralWeaponBuilder.Build(WeaponId.AssaultRifle, rig.weaponMount));
            health.Died += (_, __) =>
            {
                rig.Dead = true;
                capsule.enabled = false;
            };
        }
    }
}
