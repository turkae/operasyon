using UnityEngine;

namespace Joak.Weapons
{
    /// <summary>Bir silahın mühimmat ve zamanlama durumu; oyuncu ve AI ortak kullanır.</summary>
    public sealed class WeaponState
    {
        public WeaponData Data { get; }
        public int Magazine { get; private set; }
        public int Reserve { get; private set; }
        public FireMode Mode { get; private set; }
        public bool IsReloading { get; private set; }

        private float cooldown;
        private float reloadTimer;
        private float reloadDuration;

        public float ReloadProgress => IsReloading ? 1f - reloadTimer / reloadDuration : 0f;
        public bool ReadyToFire => !IsReloading && cooldown <= 0f && Magazine > 0;

        public WeaponState(WeaponData data)
        {
            Data = data;
            Magazine = data.magazineSize;
            Reserve = data.reserveAmmo;
            Mode = data.allowAuto ? FireMode.Auto : FireMode.Semi;
        }

        /// <returns>Bu karede şarjör değişimi tamamlandıysa true.</returns>
        public bool Tick(float deltaTime)
        {
            if (cooldown > 0f) cooldown -= deltaTime;
            if (!IsReloading) return false;

            reloadTimer -= deltaTime;
            if (reloadTimer > 0f) return false;

            int moved = Mathf.Min(Data.magazineSize - Magazine, Reserve);
            Magazine += moved;
            Reserve -= moved;
            IsReloading = false;
            return true;
        }

        public bool TryConsumeRound()
        {
            if (!ReadyToFire) return false;
            Magazine--;
            cooldown = 60f / Data.roundsPerMinute;
            return true;
        }

        public bool TryStartReload()
        {
            if (IsReloading || Magazine >= Data.magazineSize || Reserve <= 0) return false;
            IsReloading = true;
            reloadDuration = Magazine == 0 ? Data.emptyReloadTime : Data.reloadTime;
            reloadTimer = reloadDuration;
            return true;
        }

        public void CancelReload() => IsReloading = false;

        public void ToggleMode()
        {
            if (!Data.allowAuto) return;
            Mode = Mode == FireMode.Auto ? FireMode.Semi : FireMode.Auto;
        }

        public void AddReserve(int rounds) => Reserve = Mathf.Max(0, Reserve + rounds);
    }
}
