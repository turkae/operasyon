using Joak.Core;
using Joak.Weapons;
using UnityEngine;

namespace Joak.World
{
    /// <summary>
    /// Silah prefabı varsa onu, yoksa ayrıntılı prosedürel modeli üretir.
    /// Kök noktası tabanca kabzasıdır; +Z namlu yönüdür.
    /// </summary>
    public static class ProceduralWeaponBuilder
    {
        public static WeaponRig Build(WeaponId id, Transform parent)
        {
            GameObject prefab = PrefabFor(id);
            var root = prefab != null ? Object.Instantiate(prefab) : new GameObject("Weapon_" + id);
            root.transform.SetParent(parent, false);
            var rig = root.AddComponent<WeaponRig>();
            rig.isSidearm = id == WeaponId.Pistol || id == WeaponId.SuppressedPistol;

            if (prefab != null)
            {
                rig.muzzle = Require(root.transform, "Muzzle", new Vector3(0f, 0.06f, 0.6f));
                rig.ejectionPort = Require(root.transform, "Eject", new Vector3(0.04f, 0.08f, 0.1f));
                rig.grip = Require(root.transform, "Grip", Vector3.zero);
                rig.foregrip = Require(root.transform, "Foregrip", new Vector3(0f, 0.02f, 0.35f));
                rig.sight = Require(root.transform, "Sight", new Vector3(0f, 0.14f, 0f));
                rig.magazine = root.transform.Find("Magazine");
                return rig;
            }

            switch (id)
            {
                case WeaponId.BattleRifle: BattleRifle(rig); break;
                case WeaponId.AssaultRifle: AssaultRifle(rig); break;
                case WeaponId.Pistol: Pistol(rig, false); break;
                case WeaponId.SuppressedPistol: Pistol(rig, true); break;
                case WeaponId.SniperRifle: Sniper(rig); break;
            }

            return rig;
        }

        private static GameObject PrefabFor(WeaponId id)
        {
            AssetBindings bindings = GameManager.Instance != null ? GameManager.Instance.Bindings : null;
            if (bindings == null) return null;
            switch (id)
            {
                case WeaponId.BattleRifle: return bindings.battleRiflePrefab;
                case WeaponId.AssaultRifle: return bindings.assaultRiflePrefab;
                case WeaponId.Pistol:
                case WeaponId.SuppressedPistol: return bindings.pistolPrefab;
                default: return null;
            }
        }

        private static Transform Require(Transform root, string name, Vector3 fallback)
        {
            Transform found = root.Find(name);
            return found != null ? found : Point(root, name, fallback);
        }

        private static Transform Point(Transform parent, string name, Vector3 position)
        {
            var point = new GameObject(name).transform;
            point.SetParent(parent, false);
            point.localPosition = position;
            return point;
        }

        /// <summary>Hazır model varsa onu, yoksa kodla kurulan şekli takar.</summary>
        private static void Attach(Transform target, ProceduralMeshBuilder builder, string name, WeaponId id)
        {
            string part = name == "Body" ? "_Body" : "_Magazine";
            if (ArtLibrary.Place(id + part, target, 0.06f, 0.006f) != null) return;
            var child = new GameObject(name);
            child.transform.SetParent(target, false);
            child.AddComponent<MeshFilter>().sharedMesh = builder.Build(name);
            child.AddComponent<MeshRenderer>().sharedMaterials = builder.Materials;
        }

        private static void Points(WeaponRig rig, Vector3 muzzle, Vector3 eject, Vector3 foregrip, Vector3 sight)
        {
            Transform t = rig.transform;
            rig.muzzle = Point(t, "Muzzle", muzzle);
            rig.ejectionPort = Point(t, "Eject", eject);
            rig.grip = Point(t, "Grip", new Vector3(0f, -0.015f, 0f));
            rig.foregrip = Point(t, "Foregrip", foregrip);
            rig.sight = Point(t, "Sight", sight);
        }

        private static Material Steel => SurfaceMaterials.Get(new Color(0.06f, 0.065f, 0.07f), 0.42f, 0.7f);
        private static Material Polymer => SurfaceMaterials.Get(new Color(0.035f, 0.035f, 0.038f), 0.25f);
        private static Material Olive => SurfaceMaterials.Get(new Color(0.24f, 0.27f, 0.13f), 0.22f);
        private static Material Wood => SurfaceMaterials.Get(new Color(0.36f, 0.17f, 0.07f), 0.35f);
        private static Material Lens => SurfaceMaterials.Get(new Color(0.55f, 0.06f, 0.05f), 0.92f, 0.3f);

        private static void BattleRifle(WeaponRig rig)
        {
            var body = new ProceduralMeshBuilder();
            body.Box(Steel, new Vector3(0f, 0.058f, 0.08f), new Vector3(0.048f, 0.072f, 0.36f));
            body.Box(Olive, new Vector3(0f, 0.052f, 0.385f), new Vector3(0.058f, 0.066f, 0.25f));
            for (int i = 0; i < 4; i++)
                body.Box(Polymer, new Vector3(0f, 0.052f, 0.31f + i * 0.05f), new Vector3(0.061f, 0.012f, 0.018f));
            body.Tube(Steel, new Vector3(0f, 0.062f, 0.5f), new Vector3(0f, 0.062f, 0.7f), 0.011f, 0.011f);
            body.Tube(Steel, new Vector3(0f, 0.062f, 0.7f), new Vector3(0f, 0.062f, 0.765f), 0.017f, 0.015f);
            body.Tube(Steel, new Vector3(0f, 0.09f, 0.28f), new Vector3(0f, 0.09f, 0.52f), 0.012f, 0.012f);
            body.Box(Steel, new Vector3(0f, 0.105f, 0.52f), new Vector3(0.012f, 0.045f, 0.018f));
            body.Box(Olive, new Vector3(0f, 0.038f, -0.235f), new Vector3(0.042f, 0.092f, 0.27f),
                Quaternion.Euler(-6f, 0f, 0f));
            body.Box(Polymer, new Vector3(0f, 0.022f, -0.378f), new Vector3(0.048f, 0.12f, 0.022f));
            body.Box(Polymer, new Vector3(0f, -0.035f, -0.008f), new Vector3(0.032f, 0.11f, 0.048f),
                Quaternion.Euler(16f, 0f, 0f));
            body.Box(Steel, new Vector3(0f, -0.008f, 0.052f), new Vector3(0.012f, 0.008f, 0.075f));
            body.Box(Steel, new Vector3(0f, 0.1f, 0.07f), new Vector3(0.022f, 0.014f, 0.25f));
            body.Box(Polymer, new Vector3(0f, 0.118f, 0.07f), new Vector3(0.036f, 0.022f, 0.09f));
            body.Box(Polymer, new Vector3(-0.022f, 0.145f, 0.075f), new Vector3(0.007f, 0.045f, 0.06f));
            body.Box(Polymer, new Vector3(0.022f, 0.145f, 0.075f), new Vector3(0.007f, 0.045f, 0.06f));
            body.Box(Polymer, new Vector3(0f, 0.17f, 0.075f), new Vector3(0.05f, 0.008f, 0.06f));
            body.Box(Lens, new Vector3(0f, 0.143f, 0.1f), new Vector3(0.008f, 0.008f, 0.002f));
            Attach(rig.transform, body, "Body", WeaponId.BattleRifle);

            var magazine = new ProceduralMeshBuilder();
            magazine.Box(Steel, new Vector3(0f, -0.055f, 0.135f), new Vector3(0.028f, 0.15f, 0.068f),
                Quaternion.Euler(-4f, 0f, 0f));
            rig.magazine = Point(rig.transform, "Magazine", Vector3.zero);
            Attach(rig.magazine, magazine, "MagazineMesh", WeaponId.BattleRifle);

            Points(rig, new Vector3(0f, 0.062f, 0.775f), new Vector3(0.032f, 0.075f, 0.12f),
                new Vector3(0f, 0.015f, 0.29f), new Vector3(0f, 0.145f, -0.02f));
        }

        private static void AssaultRifle(WeaponRig rig)
        {
            var body = new ProceduralMeshBuilder();
            body.Box(Steel, new Vector3(0f, 0.055f, 0.07f), new Vector3(0.042f, 0.066f, 0.31f));
            body.Box(Wood, new Vector3(0f, 0.05f, 0.31f), new Vector3(0.05f, 0.05f, 0.17f));
            body.Tube(Wood, new Vector3(0f, 0.092f, 0.23f), new Vector3(0f, 0.092f, 0.39f), 0.02f, 0.02f);
            body.Tube(Steel, new Vector3(0f, 0.062f, 0.39f), new Vector3(0f, 0.062f, 0.64f), 0.01f, 0.01f);
            body.Box(Steel, new Vector3(0f, 0.098f, 0.57f), new Vector3(0.012f, 0.06f, 0.016f));
            body.Box(Wood, new Vector3(0f, 0.026f, -0.22f), new Vector3(0.038f, 0.085f, 0.27f),
                Quaternion.Euler(-10f, 0f, 0f));
            body.Box(Wood, new Vector3(0f, -0.035f, -0.008f), new Vector3(0.03f, 0.1f, 0.045f),
                Quaternion.Euler(18f, 0f, 0f));
            Attach(rig.transform, body, "Body", WeaponId.AssaultRifle);

            var magazine = new ProceduralMeshBuilder();
            for (int i = 0; i < 4; i++)
                magazine.Box(Steel, new Vector3(0f, -0.005f - i * 0.045f, 0.125f + i * i * 0.0065f),
                    new Vector3(0.028f, 0.056f, 0.062f), Quaternion.Euler(-9f - i * 9f, 0f, 0f));
            rig.magazine = Point(rig.transform, "Magazine", Vector3.zero);
            Attach(rig.magazine, magazine, "MagazineMesh", WeaponId.AssaultRifle);

            Points(rig, new Vector3(0f, 0.062f, 0.65f), new Vector3(0.028f, 0.07f, 0.1f),
                new Vector3(0f, 0.015f, 0.28f), new Vector3(0f, 0.125f, -0.02f));
        }

        private static void Pistol(WeaponRig rig, bool suppressed)
        {
            var body = new ProceduralMeshBuilder();
            body.Box(Steel, new Vector3(0f, 0.055f, 0.055f), new Vector3(0.03f, 0.036f, 0.19f));
            body.Box(Polymer, new Vector3(0f, 0.028f, 0.05f), new Vector3(0.028f, 0.022f, 0.15f));
            body.Box(Polymer, new Vector3(0f, -0.028f, -0.012f), new Vector3(0.028f, 0.105f, 0.048f),
                Quaternion.Euler(14f, 0f, 0f));
            float tip = 0.155f;
            if (suppressed)
            {
                body.Tube(Polymer, new Vector3(0f, 0.058f, 0.15f), new Vector3(0f, 0.058f, 0.32f), 0.019f, 0.019f, 10);
                tip = 0.325f;
            }

            Attach(rig.transform, body, "Body", suppressed ? WeaponId.SuppressedPistol : WeaponId.Pistol);

            var magazine = new ProceduralMeshBuilder();
            magazine.Box(Steel, new Vector3(0f, -0.075f, -0.024f), new Vector3(0.022f, 0.02f, 0.042f));
            rig.magazine = Point(rig.transform, "Magazine", Vector3.zero);
            Attach(rig.magazine, magazine, "MagazineMesh", suppressed ? WeaponId.SuppressedPistol : WeaponId.Pistol);

            Points(rig, new Vector3(0f, 0.058f, tip), new Vector3(0.02f, 0.07f, 0.05f),
                new Vector3(-0.012f, -0.035f, 0.012f), new Vector3(0f, 0.095f, -0.05f));
        }

        private static void Sniper(WeaponRig rig)
        {
            var body = new ProceduralMeshBuilder();
            body.Box(Steel, new Vector3(0f, 0.058f, 0.08f), new Vector3(0.044f, 0.06f, 0.3f));
            body.Box(Wood, new Vector3(0f, 0.035f, 0.33f), new Vector3(0.048f, 0.05f, 0.22f));
            body.Tube(Steel, new Vector3(0f, 0.065f, 0.23f), new Vector3(0f, 0.065f, 0.85f), 0.012f, 0.01f);
            body.Box(Wood, new Vector3(0f, 0.022f, -0.24f), new Vector3(0.042f, 0.1f, 0.3f),
                Quaternion.Euler(-9f, 0f, 0f));
            body.Box(Wood, new Vector3(0f, -0.03f, -0.01f), new Vector3(0.032f, 0.095f, 0.05f),
                Quaternion.Euler(22f, 0f, 0f));
            body.Tube(Polymer, new Vector3(0f, 0.135f, -0.04f), new Vector3(0f, 0.135f, 0.24f), 0.022f, 0.022f, 10);
            body.Tube(Polymer, new Vector3(0f, 0.135f, 0.24f), new Vector3(0f, 0.135f, 0.3f), 0.022f, 0.033f, 10);
            body.Box(Steel, new Vector3(0f, 0.1f, 0.08f), new Vector3(0.016f, 0.03f, 0.1f));
            Attach(rig.transform, body, "Body", WeaponId.SniperRifle);

            var magazine = new ProceduralMeshBuilder();
            magazine.Box(Steel, new Vector3(0f, 0.005f, 0.11f), new Vector3(0.03f, 0.05f, 0.07f));
            rig.magazine = Point(rig.transform, "Magazine", Vector3.zero);
            Attach(rig.magazine, magazine, "MagazineMesh", WeaponId.SniperRifle);

            Points(rig, new Vector3(0f, 0.065f, 0.86f), new Vector3(0.03f, 0.078f, 0.1f),
                new Vector3(0f, 0f, 0.29f), new Vector3(0f, 0.135f, -0.09f));
        }
    }
}
