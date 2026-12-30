using System;
using Joak.Core;
using Joak.Weapons;
using Joak.World;
using UnityEngine;

namespace Joak.Player
{
    /// <summary>Oyuncunun silahları: ateş, geri tepme, şarjör, silah ve atış modu değişimi.</summary>
    [RequireComponent(typeof(TacticalInput), typeof(HealthSystem))]
    public sealed class WeaponSystem : MonoBehaviour
    {
        private sealed class Slot
        {
            public WeaponState state;
            public WeaponRig rig;
            public MuzzleFlashVFX flash;
            public ShellEjection ejection;
        }

        public event Action AmmoChanged;
        public event Action<WeaponData> WeaponChanged;

        private Slot[] slots;
        private int active;
        private TacticalInput input;
        private CharacterRig rig;
        private TPSCameraController view;
        private float bloom;
        private float switchTimer;
        private bool triggerWasHeld;
        private readonly RaycastHit[] hits = new RaycastHit[16];

        public WeaponState Current => slots != null ? slots[active].state : null;
        public Transform Sight => slots != null ? slots[active].rig.sight : null;
        public bool IsBusy => switchTimer > 0f || (Current != null && Current.IsReloading);
        /// <summary>Koşarken veya yaralı taşırken ateş kapatılır.</summary>
        public bool Holstered { get; set; }
        public float LastShotTime { get; private set; } = -10f;
        public float Spread => Current == null ? 0f :
            (input.AimActive ? Current.Data.aimSpread : Current.Data.hipSpread) + bloom;

        private void Awake() => input = GetComponent<TacticalInput>();

        public void Configure(CharacterRig characterRig, TPSCameraController cameraController,
            WeaponId primary = WeaponId.BattleRifle, WeaponId secondary = WeaponId.Pistol)
        {
            rig = characterRig;
            view = cameraController;
            slots = new[] { CreateSlot(primary), CreateSlot(secondary) };
            slots[1].rig.gameObject.SetActive(false);
            active = 0;
            rig.SetWeapon(slots[0].rig);
        }

        private Slot CreateSlot(WeaponId id)
        {
            WeaponData data = WeaponData.Default(id);
            WeaponRig model = ProceduralWeaponBuilder.Build(id, rig.weaponMount != null ? rig.weaponMount : rig.transform);

            var flash = model.muzzle.gameObject.AddComponent<MuzzleFlashVFX>();
            flash.Configure(data.flashSize);
            var ejection = model.gameObject.AddComponent<ShellEjection>();
            ejection.port = model.ejectionPort;

            return new Slot { state = new WeaponState(data), rig = model, flash = flash, ejection = ejection };
        }

        public void AddAmmo(int magazines)
        {
            if (slots == null) return;
            foreach (Slot slot in slots) slot.state.AddReserve(slot.state.Data.magazineSize * magazines);
            AmmoChanged?.Invoke();
        }

        private void Update()
        {
            if (slots == null) return;

            float delta = Time.deltaTime;
            Slot slot = slots[active];
            bloom = Mathf.MoveTowards(bloom, 0f, slot.state.Data.bloomRecovery * delta);
            if (switchTimer > 0f) switchTimer -= delta;

            if (slot.state.Tick(delta)) AmmoChanged?.Invoke();
            rig.ReloadProgress = slot.state.ReloadProgress;

            if (input.ConsumeSwitchWeapon()) Switch();
            if (input.ConsumeFireMode()) Current.ToggleMode();
            if (input.ConsumeReload()) Reload();

            bool held = input.FireHeld && !Holstered;
            bool pressed = held && !triggerWasHeld;
            triggerWasHeld = held;
            if (!held || switchTimer > 0f) return;

            WeaponState state = Current;
            if (state.Mode == FireMode.Semi && !pressed) return;

            if (state.Magazine == 0 && !state.IsReloading)
            {
                if (pressed) PlaySound(Sfx.DryFire, transform.position);
                Reload();
                return;
            }

            if (state.TryConsumeRound()) Shoot(slots[active]);
        }

        private void Reload()
        {
            if (!Current.TryStartReload()) return;
            PlaySound(Sfx.Reload, transform.position);
        }

        private void Switch()
        {
            Current.CancelReload();
            active = 1 - active;
            switchTimer = 0.45f;
            bloom = 0f;
            rig.SetWeapon(slots[active].rig);
            WeaponChanged?.Invoke(Current.Data);
            AmmoChanged?.Invoke();
        }

        private void Shoot(Slot slot)
        {
            WeaponData data = slot.state.Data;

            // Önce kameranın gördüğü nokta bulunur, mermi namludan oraya gider.
            Ray ray = view != null
                ? view.AimRay
                : new Ray(transform.position + Vector3.up * 1.5f, transform.forward);
            Vector3 target = FindAimPoint(ray, data.range);

            Vector3 origin = slot.rig.muzzle.position;
            Vector3 chest = transform.position + Vector3.up * (1.4f * GetComponent<HealthSystem>().Posture);
            if (Blocked(chest, origin)) origin = chest;

            Vector3 direction = (target - origin).normalized;
            Vector2 cone = UnityEngine.Random.insideUnitCircle * Mathf.Tan(Spread * Mathf.Deg2Rad);
            Quaternion frame = Quaternion.LookRotation(direction);
            direction = (direction + frame * new Vector3(cone.x, cone.y, 0f)).normalized;

            if (Ballistics.Instance != null)
                Ballistics.Instance.Fire(origin, direction, data, gameObject, Team.Jandarma);

            slot.flash.Play();
            if (data.id != WeaponId.SniperRifle) slot.ejection.Eject(); // sürgülü tüfek atışta kovan atmaz
            rig.Kick();
            PlaySound(data.fireSound, origin);
            if (HapticsManager.Instance != null) HapticsManager.Instance.Fire();

            float steadiness = input.AimActive ? 0.65f : 1f;
            if (view != null) view.AddRecoil(data.recoilPitch * steadiness, data.recoilYaw * steadiness);
            bloom = Mathf.Min(data.maxBloom, bloom + data.spreadPerShot * steadiness);
            LastShotTime = Time.time;
            AmmoChanged?.Invoke();
        }

        private Vector3 FindAimPoint(Ray ray, float range)
        {
            int count = Physics.RaycastNonAlloc(ray, hits, range, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            float nearest = range;
            float minimum = Vector3.Dot(transform.position + Vector3.up - ray.origin, ray.direction);
            for (int i = 0; i < count; i++)
            {
                if (hits[i].transform.IsChildOf(transform) || hits[i].distance < minimum) continue;
                nearest = Mathf.Min(nearest, hits[i].distance);
            }

            return ray.GetPoint(nearest);
        }

        private bool Blocked(Vector3 from, Vector3 to)
        {
            Vector3 step = to - from;
            int count = Physics.RaycastNonAlloc(from, step.normalized, hits, step.magnitude,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (!hits[i].transform.IsChildOf(transform)) return true;
            return false;
        }

        private static void PlaySound(Sfx sound, Vector3 position)
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlayAt(sound, position);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>HUD modülü gelene kadar nişangah ve mermi sayacı.</summary>
        private void OnGUI()
        {
            if (Current == null || input.ExternalControls) return;

            var center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            GUI.DrawTexture(new Rect(center.x - 2f, center.y - 2f, 4f, 4f), Texture2D.whiteTexture);

            var style = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Max(18, Screen.height / 24),
                alignment = TextAnchor.LowerRight,
                fontStyle = FontStyle.Bold
            };
            string mode = Current.Mode == FireMode.Auto ? "OTO" : "TEK";
            string reload = Current.IsReloading ? "  (dolduruluyor)" : string.Empty;
            GUI.Label(new Rect(0f, 0f, Screen.width - 24f, Screen.height - 16f),
                $"{Current.Data.displayName}  {mode}  {Current.Magazine} / {Current.Reserve}{reload}", style);
        }
#endif
    }
}
