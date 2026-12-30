using System.Collections.Generic;
using Joak.Core;
using UnityEngine;

namespace Joak.World
{
    public enum CharacterLook { Commander, Operator, PatrolSoldier, Hostile }

    /// <summary>
    /// Prefab bağlı değilse tek SkinnedMeshRenderer'lı prosedürel karakter üretir.
    /// Aynı görünüm mesh'i paylaşır.
    /// </summary>
    public static class ProceduralCharacterRigBuilder
    {
        private const int Hips = 0, Spine = 1, Chest = 2, Head = 3;
        private const int UpperArmL = 4, ForearmL = 5, HandL = 6, UpperArmR = 7, ForearmR = 8, HandR = 9;
        private const int ThighL = 10, ShinL = 11, FootL = 12, ThighR = 13, ShinR = 14, FootR = 15;
        private const int BoneCount = 16;

        private static readonly int[] Parents =
            { -1, Hips, Spine, Chest, Chest, UpperArmL, ForearmL, Chest, UpperArmR, ForearmR,
              Hips, ThighL, ShinL, Hips, ThighR, ShinR };

        private static readonly Vector3[] Rest =
        {
            new Vector3(0f, 0.93f, 0f), new Vector3(0f, 1.07f, 0f), new Vector3(0f, 1.27f, 0f),
            new Vector3(0f, 1.56f, 0f),
            new Vector3(-0.22f, 1.45f, 0f), new Vector3(-0.22f, 1.16f, 0f), new Vector3(-0.22f, 0.89f, 0f),
            new Vector3(0.22f, 1.45f, 0f), new Vector3(0.22f, 1.16f, 0f), new Vector3(0.22f, 0.89f, 0f),
            new Vector3(-0.11f, 0.91f, 0f), new Vector3(-0.11f, 0.5f, 0f), new Vector3(-0.11f, 0.08f, 0f),
            new Vector3(0.11f, 0.91f, 0f), new Vector3(0.11f, 0.5f, 0f), new Vector3(0.11f, 0.08f, 0f)
        };

        private static readonly Dictionary<(CharacterLook, bool), (Mesh, Material[])> cache =
            new Dictionary<(CharacterLook, bool), (Mesh, Material[])>();

        public static CharacterRig Build(CharacterLook look, Transform parent, bool faceMask = false)
        {
            GameObject prefab = PrefabFor(look);
            if (prefab != null)
            {
                GameObject instance = Object.Instantiate(prefab, parent, false);
                var external = instance.GetComponent<CharacterRig>();
                if (external == null) external = instance.AddComponent<CharacterRig>();
                external.externalAnimator = instance.GetComponentInChildren<Animator>();
                return external;
            }

            CharacterRig detailed = BuildDetailed(look, parent, faceMask);
            if (detailed != null) return detailed;

            var root = new GameObject("Rig_" + look);
            var rig = root.AddComponent<CharacterRig>();
            var body = new GameObject("Body").transform;
            body.SetParent(root.transform, false);

            var bones = new Transform[BoneCount];
            var bindposes = new Matrix4x4[BoneCount];
            string[] names =
                { "Hips", "Spine", "Chest", "Head", "UpperArm.L", "Forearm.L", "Hand.L", "UpperArm.R",
                  "Forearm.R", "Hand.R", "Thigh.L", "Shin.L", "Foot.L", "Thigh.R", "Shin.R", "Foot.R" };
            for (int i = 0; i < BoneCount; i++)
            {
                bones[i] = new GameObject(names[i]).transform;
                bones[i].SetParent(Parents[i] < 0 ? body : bones[Parents[i]], false);
                bones[i].position = Rest[i];
                bindposes[i] = bones[i].worldToLocalMatrix;
            }

            var key = (look, faceMask);
            if (!cache.TryGetValue(key, out var shared) || shared.Item1 == null)
            {
                var builder = new ProceduralMeshBuilder();
                Sculpt(builder, look, faceMask);
                shared = (builder.Build("Character_" + look, bindposes), builder.Materials);
                cache[key] = shared;
            }

            var skin = new GameObject("Skin").AddComponent<SkinnedMeshRenderer>();
            skin.transform.SetParent(root.transform, false);
            skin.sharedMesh = shared.Item1;
            skin.sharedMaterials = shared.Item2;
            skin.bones = bones;
            skin.rootBone = bones[Hips];
            skin.localBounds = new Bounds(Vector3.zero, new Vector3(2.4f, 2.4f, 2.4f));

            Bind(rig, body, bones);
            root.transform.SetParent(parent, false);
            return rig;
        }

        private static void Bind(CharacterRig rig, Transform body, Transform[] bones)
        {
            var mount = new GameObject("WeaponMount").transform;
            mount.SetParent(bones[Chest], false);
            rig.body = body;
            rig.hips = bones[Hips]; rig.spine = bones[Spine]; rig.chest = bones[Chest]; rig.head = bones[Head];
            rig.upperArmL = bones[UpperArmL]; rig.forearmL = bones[ForearmL]; rig.handL = bones[HandL];
            rig.upperArmR = bones[UpperArmR]; rig.forearmR = bones[ForearmR]; rig.handR = bones[HandR];
            rig.thighL = bones[ThighL]; rig.shinL = bones[ShinL]; rig.footL = bones[FootL];
            rig.thighR = bones[ThighR]; rig.shinR = bones[ShinR]; rig.footR = bones[FootR];
            rig.weaponMount = mount;
        }

        /// <summary>Taranmış insan oranlarında, dokulu ve ağırlıklı karakter; model yoksa null.</summary>
        private static CharacterRig BuildDetailed(CharacterLook look, Transform parent, bool faceMask)
        {
            string name = look == CharacterLook.Hostile ? "Hostile" + "ABC"[Random.Range(0, 3)]
                : look == CharacterLook.PatrolSoldier ? "Patrol"
                : look == CharacterLook.Commander && !faceMask ? "Commander" : "Operator";
            ArtModel model = ArtLibrary.Model(name);
            if (model == null || model.Bones == null || model.Bones.Length != BoneCount) return null;

            var root = new GameObject("Rig_" + name);
            var rig = root.AddComponent<CharacterRig>();
            var body = new GameObject("Body").transform;
            body.SetParent(root.transform, false);
            var bones = new Transform[BoneCount];
            for (int i = 0; i < BoneCount; i++)
            {
                ArtModel.Bone bone = model.Bones[i];
                bones[i] = new GameObject(bone.name).transform;
                bones[i].SetParent(bone.parent < 0 ? body : bones[bone.parent], false);
                bones[i].localPosition = new Vector3(bone.local[0], bone.local[1], bone.local[2]);
            }

            var levels = new List<LOD>();
            float[] cuts = { 0.13f, 0.008f };
            for (int i = 0; i < cuts.Length; i++)
            {
                ArtModel level = i == 0 ? model : ArtLibrary.Model(name + "_lod1");
                if (level == null) continue;
                var skin = new GameObject(i == 0 ? "Skin" : "Skin_lod1").AddComponent<SkinnedMeshRenderer>();
                skin.transform.SetParent(root.transform, false);
                skin.sharedMesh = level.Mesh;
                skin.sharedMaterials = level.Materials;
                skin.bones = bones;
                skin.rootBone = bones[Hips];
                skin.localBounds = new Bounds(Vector3.zero, new Vector3(2.4f, 2.4f, 2.4f));
                levels.Add(new LOD(cuts[i], new Renderer[] { skin }));
            }

            var group = root.AddComponent<LODGroup>();
            group.SetLODs(levels.ToArray());
            group.size = 1.9f;
            group.localReferencePoint = new Vector3(0f, 0.95f, 0f);

            Bind(rig, body, bones);
            float leg = -(bones[ShinL].localPosition.y + bones[FootL].localPosition.y);
            rig.hipHeight = bones[Hips].localPosition.y;
            rig.legSide = Mathf.Abs(bones[ThighR].localPosition.x);
            rig.ankleHeight = rig.hipHeight + bones[ThighL].localPosition.y - leg;
            root.transform.SetParent(parent, false);
            return rig;
        }

        private static GameObject PrefabFor(CharacterLook look)
        {
            AssetBindings bindings = GameManager.Instance != null ? GameManager.Instance.Bindings : null;
            if (bindings == null) return null;
            switch (look)
            {
                case CharacterLook.Commander: return bindings.commanderPrefab;
                case CharacterLook.Operator: return bindings.operatorPrefab;
                case CharacterLook.PatrolSoldier: return bindings.patrolSoldierPrefab;
                default:
                    return bindings.enemyPrefabs != null && bindings.enemyPrefabs.Length > 0
                        ? bindings.enemyPrefabs[Random.Range(0, bindings.enemyPrefabs.Length)]
                        : null;
            }
        }

        private static Material Cloth(float r, float g, float b) => SurfaceMaterials.Get(new Color(r, g, b), 0.08f);

        private static void Sculpt(ProceduralMeshBuilder m, CharacterLook look, bool faceMask)
        {
            bool hostile = look == CharacterLook.Hostile;
            bool patrol = look == CharacterLook.PatrolSoldier;
            bool special = !hostile && !patrol;

            Material shirt = patrol ? Cloth(0.035f, 0.05f, 0.11f) : Cloth(0.028f, 0.03f, 0.034f);
            Material trousers = hostile ? Cloth(0.56f, 0.48f, 0.33f) : shirt;
            Material vest = patrol ? Cloth(0.82f, 0.07f, 0.04f) :
                hostile ? Cloth(0.38f, 0.30f, 0.20f) : Cloth(0.05f, 0.052f, 0.056f);
            Material pouch = hostile ? Cloth(0.27f, 0.22f, 0.15f) : Cloth(0.07f, 0.072f, 0.078f);
            Material skin = SurfaceMaterials.Get(new Color(0.55f, 0.36f, 0.25f), 0.2f);
            Material leather = SurfaceMaterials.Get(new Color(0.025f, 0.022f, 0.02f), 0.25f);
            Material yellow = Cloth(0.98f, 0.78f, 0.08f);
            Material white = SurfaceMaterials.Get(new Color(0.82f, 0.85f, 0.87f), 0.55f);

            m.Bone = Hips;
            m.Box(trousers, new Vector3(0f, 0.95f, 0f), new Vector3(0.31f, 0.17f, 0.2f));
            m.Box(leather, new Vector3(0f, 1.035f, 0f), new Vector3(0.325f, 0.05f, 0.215f));

            m.Bone = Spine;
            m.Tube(shirt, new Vector3(0f, 1.02f, 0f), new Vector3(0f, 1.28f, 0f), 0.14f, 0.17f, 10);

            m.Bone = Chest;
            m.Box(shirt, new Vector3(0f, 1.36f, 0f), new Vector3(0.36f, 0.24f, 0.21f));
            m.Box(vest, new Vector3(0f, 1.31f, 0f), new Vector3(0.33f, 0.31f, 0.27f));
            m.Box(vest, new Vector3(-0.11f, 1.48f, 0f), new Vector3(0.075f, 0.06f, 0.24f));
            m.Box(vest, new Vector3(0.11f, 1.48f, 0f), new Vector3(0.075f, 0.06f, 0.24f));
            if (!patrol)
                for (int i = -1; i <= 1; i++)
                    m.Box(pouch, new Vector3(i * 0.1f, 1.23f, 0.158f), new Vector3(0.082f, 0.13f, 0.05f));

            if (special)
            {
                m.Box(pouch, new Vector3(-0.12f, 1.25f, -0.165f), new Vector3(0.07f, 0.15f, 0.06f));
                m.Tube(leather, new Vector3(-0.14f, 1.31f, -0.18f), new Vector3(-0.17f, 1.86f, -0.2f), 0.008f, 0.004f, 5);
                BlockLettering.Add(m, yellow, "JANDARMA", new Vector3(0.015f, 1.4f, -0.137f),
                    Quaternion.identity, 0.25f);
            }
            else if (patrol)
            {
                m.Box(white, new Vector3(0f, 1.22f, 0f), new Vector3(0.336f, 0.035f, 0.276f));
                m.Box(white, new Vector3(0f, 1.29f, 0f), new Vector3(0.336f, 0.022f, 0.276f));
                BlockLettering.Add(m, white, "JANDARMA", new Vector3(0f, 1.405f, -0.139f), Quaternion.identity, 0.27f);
                BlockLettering.Add(m, white, "JANDARMA", new Vector3(0f, 1.405f, 0.139f),
                    Quaternion.Euler(0f, 180f, 0f), 0.2f);
                m.Box(leather, new Vector3(0.1f, 1.44f, 0.15f), new Vector3(0.045f, 0.08f, 0.035f));
            }

            m.Bone = Head;
            m.Tube(skin, new Vector3(0f, 1.48f, 0f), new Vector3(0f, 1.6f, 0f), 0.056f, 0.052f);
            m.Ellipsoid(skin, new Vector3(0f, 1.66f, 0.005f), new Vector3(0.095f, 0.12f, 0.108f));
            m.Box(skin, new Vector3(0f, 1.655f, 0.11f), new Vector3(0.026f, 0.042f, 0.026f));
            m.Box(leather, new Vector3(-0.034f, 1.685f, 0.103f), new Vector3(0.026f, 0.012f, 0.01f));
            m.Box(leather, new Vector3(0.034f, 1.685f, 0.103f), new Vector3(0.026f, 0.012f, 0.01f));

            if (special)
            {
                Material helmet = SurfaceMaterials.Get(new Color(0.022f, 0.024f, 0.027f), 0.3f);
                m.Ellipsoid(helmet, new Vector3(0f, 1.735f, -0.008f), new Vector3(0.122f, 0.095f, 0.135f), 12, 7);
                m.Box(helmet, new Vector3(-0.108f, 1.68f, -0.02f), new Vector3(0.028f, 0.09f, 0.12f));
                m.Box(helmet, new Vector3(0.108f, 1.68f, -0.02f), new Vector3(0.028f, 0.09f, 0.12f));
                m.Box(leather, new Vector3(0f, 1.555f, 0.075f), new Vector3(0.1f, 0.012f, 0.02f));
                if (look == CharacterLook.Operator || faceMask)
                    m.Ellipsoid(shirt, new Vector3(0f, 1.612f, 0.02f), new Vector3(0.1f, 0.068f, 0.108f));
            }
            else if (patrol)
            {
                m.Ellipsoid(shirt, new Vector3(0f, 1.755f, -0.005f), new Vector3(0.108f, 0.06f, 0.118f));
                m.Box(shirt, new Vector3(0f, 1.735f, 0.13f), new Vector3(0.12f, 0.012f, 0.08f));
                m.Box(yellow, new Vector3(0f, 1.77f, 0.112f), new Vector3(0.028f, 0.028f, 0.006f));
            }
            else
            {
                Material scarf = Cloth(0.60f, 0.45f, 0.28f);
                Material check = Cloth(0.30f, 0.19f, 0.11f);
                m.Ellipsoid(scarf, new Vector3(0f, 1.725f, -0.01f), new Vector3(0.118f, 0.095f, 0.128f), 12, 7);
                m.Ellipsoid(scarf, new Vector3(0f, 1.6f, 0.012f), new Vector3(0.112f, 0.075f, 0.115f));
                m.Box(scarf, new Vector3(0f, 1.57f, -0.095f), new Vector3(0.17f, 0.2f, 0.035f));
                for (int i = 0; i < 4; i++)
                    m.Box(check, new Vector3(-0.06f + i * 0.04f, 1.56f, -0.115f), new Vector3(0.012f, 0.17f, 0.006f));
            }

            for (int side = 0; side < 2; side++)
            {
                float x = side == 0 ? -0.22f : 0.22f;
                m.Bone = side == 0 ? UpperArmL : UpperArmR;
                m.Ellipsoid(shirt, new Vector3(x, 1.445f, 0f), new Vector3(0.072f, 0.072f, 0.072f));
                m.Tube(shirt, new Vector3(x, 1.45f, 0f), new Vector3(x, 1.15f, 0f), 0.064f, 0.05f);
                if (special)
                {
                    float outer = x + Mathf.Sign(x) * 0.066f;
                    m.Box(yellow, new Vector3(outer, 1.34f, 0f), new Vector3(0.008f, 0.075f, 0.065f));
                    m.Box(shirt, new Vector3(outer + Mathf.Sign(x) * 0.003f, 1.34f, 0f),
                        new Vector3(0.006f, 0.045f, 0.038f));
                }

                m.Bone = side == 0 ? ForearmL : ForearmR;
                m.Tube(shirt, new Vector3(x, 1.17f, 0f), new Vector3(x, 0.9f, 0f), 0.05f, 0.038f);

                m.Bone = side == 0 ? HandL : HandR;
                m.Box(leather, new Vector3(x, 0.855f, 0f), new Vector3(0.055f, 0.085f, 0.07f));

                float legX = side == 0 ? -0.11f : 0.11f;
                m.Bone = side == 0 ? ThighL : ThighR;
                m.Tube(trousers, new Vector3(legX, 0.93f, 0f), new Vector3(legX, 0.49f, 0f), 0.092f, 0.064f);
                m.Box(trousers, new Vector3(legX + Mathf.Sign(legX) * 0.07f, 0.66f, 0f),
                    new Vector3(0.045f, 0.13f, 0.1f));
                if (special && side == 1)
                    m.Box(leather, new Vector3(0.2f, 0.75f, 0.01f), new Vector3(0.05f, 0.18f, 0.09f));

                m.Bone = side == 0 ? ShinL : ShinR;
                m.Tube(trousers, new Vector3(legX, 0.51f, 0f), new Vector3(legX, 0.2f, 0f), 0.066f, 0.052f);
                m.Tube(leather, new Vector3(legX, 0.24f, 0f), new Vector3(legX, 0.08f, 0f), 0.062f, 0.058f);
                m.Box(pouch, new Vector3(legX, 0.49f, 0.065f), new Vector3(0.085f, 0.09f, 0.035f));

                m.Bone = side == 0 ? FootL : FootR;
                m.Box(leather, new Vector3(legX, 0.045f, 0.045f), new Vector3(0.11f, 0.09f, 0.24f));
            }
        }
    }
}
