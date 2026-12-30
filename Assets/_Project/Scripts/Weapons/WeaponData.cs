using System.Collections.Generic;
using Joak.Core;
using UnityEngine;

namespace Joak.Weapons
{
    public enum WeaponId { BattleRifle, AssaultRifle, Pistol, SuppressedPistol, SniperRifle }

    public enum FireMode { Semi, Auto }

    [CreateAssetMenu(menuName = "JOAK/Weapon Data", fileName = "WeaponData")]
    public sealed class WeaponData : ScriptableObject
    {
        public WeaponId id;
        public string displayName;
        public bool isSidearm;

        [Header("Atış")]
        public bool allowAuto;
        [Min(1f)] public float roundsPerMinute = 550f;
        [Min(1f)] public float damage = 40f;
        [Min(10f)] public float range = 350f;
        [Min(50f)] public float muzzleVelocity = 780f;
        public Sfx fireSound = Sfx.BattleRifleShot;
        [Min(0f)] public float noiseRadius = 180f;
        [Min(0)] public int tracerEvery = 4;

        [Header("Mühimmat")]
        [Min(1)] public int magazineSize = 20;
        [Min(0)] public int reserveAmmo = 120;
        [Min(0.2f)] public float reloadTime = 2.4f;
        [Min(0.2f)] public float emptyReloadTime = 3f;

        [Header("Saçılım (derece) ve geri tepme")]
        public float hipSpread = 2.4f;
        public float aimSpread = 0.35f;
        public float spreadPerShot = 0.55f;
        public float maxBloom = 3.5f;
        public float bloomRecovery = 7f;
        public float recoilPitch = 1.5f;
        public float recoilYaw = 0.6f;
        public float aimFov = 42f;
        public float flashSize = 0.32f;

        private static readonly Dictionary<WeaponId, WeaponData> defaults = new Dictionary<WeaponId, WeaponData>();

        /// <summary>Asset bağlanmadığında kullanılan denge değerleri.</summary>
        public static WeaponData Default(WeaponId weapon)
        {
            if (defaults.TryGetValue(weapon, out WeaponData cached) && cached != null) return cached;

            var data = CreateInstance<WeaponData>();
            data.id = weapon;
            data.hideFlags = HideFlags.DontSave;

            switch (weapon)
            {
                case WeaponId.BattleRifle:
                    data.displayName = "G3A3";
                    data.allowAuto = true;
                    break;
                case WeaponId.AssaultRifle:
                    data.displayName = "AK-47";
                    data.allowAuto = true;
                    data.roundsPerMinute = 600f;
                    data.damage = 34f;
                    data.muzzleVelocity = 715f;
                    data.fireSound = Sfx.AssaultRifleShot;
                    data.magazineSize = 30;
                    data.reserveAmmo = 90;
                    data.hipSpread = 3f;
                    data.aimSpread = 0.6f;
                    break;
                case WeaponId.Pistol:
                case WeaponId.SuppressedPistol:
                    bool quiet = weapon == WeaponId.SuppressedPistol;
                    data.displayName = quiet ? "9mm Susturuculu" : "9mm Tabanca";
                    data.isSidearm = true;
                    data.roundsPerMinute = 360f;
                    data.damage = quiet ? 22f : 25f;
                    data.range = 90f;
                    data.muzzleVelocity = quiet ? 300f : 370f;
                    data.fireSound = quiet ? Sfx.SuppressedShot : Sfx.PistolShot;
                    data.noiseRadius = quiet ? 25f : 110f;
                    data.tracerEvery = 0;
                    data.magazineSize = 15;
                    data.reserveAmmo = 45;
                    data.reloadTime = 1.5f;
                    data.emptyReloadTime = 1.9f;
                    data.hipSpread = 2f;
                    data.aimSpread = 0.7f;
                    data.recoilPitch = 1.8f;
                    data.aimFov = 48f;
                    data.flashSize = quiet ? 0.06f : 0.2f;
                    break;
                case WeaponId.SniperRifle:
                    data.displayName = "Keskin Nişancı";
                    data.roundsPerMinute = 45f;
                    data.damage = 85f;
                    data.range = 600f;
                    data.muzzleVelocity = 820f;
                    data.fireSound = Sfx.SniperShot;
                    data.noiseRadius = 300f;
                    data.tracerEvery = 1;
                    data.magazineSize = 5;
                    data.reserveAmmo = 25;
                    data.reloadTime = 3.2f;
                    data.emptyReloadTime = 3.8f;
                    data.hipSpread = 5f;
                    data.aimSpread = 0.08f;
                    data.recoilPitch = 4f;
                    data.aimFov = 22f;
                    break;
            }

            defaults[weapon] = data;
            return data;
        }
    }
}
