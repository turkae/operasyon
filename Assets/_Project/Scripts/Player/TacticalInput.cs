using Joak.Core;
using UnityEngine;

namespace Joak.Player
{
    /// <summary>
    /// Dokunmatik HUD ve masaüstü klavye/fare için ortak giriş durumu.
    /// HUD bağlanınca ExternalControls = true olur ve klavye okuma durur.
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public sealed class TacticalInput : MonoBehaviour
    {
        public bool ExternalControls { get; set; }
        public Vector2 Move { get; private set; }
        public bool FireHeld { get; private set; }
        public bool AimActive => aimToggled || aimHeld;
        public bool SprintHeld { get; private set; }

        private Vector2 look;
        private bool aimToggled, aimHeld;
        private bool crouch, reload, interact, switchWeapon, fireMode, viewToggle;

        public void SetMove(Vector2 value) => Move = Vector2.ClampMagnitude(value, 1f);
        public void SetFire(bool held) => FireHeld = held;
        public void SetSprint(bool held) => SprintHeld = held;
        public void SetAimHeld(bool held) => aimHeld = held;
        public void ToggleAim() => aimToggled = !aimToggled;
        public void PressCrouch() => crouch = true;
        public void PressReload() => reload = true;
        public void PressInteract() => interact = true;
        public void PressSwitchWeapon() => switchWeapon = true;
        public void PressFireMode() => fireMode = true;
        public void PressViewToggle() => viewToggle = true;

        /// <summary>Parmak sürüklemesi; ekran genişliği 180 dereceye karşılık gelir.</summary>
        public void AddLookPixels(Vector2 pixels) => look += pixels * (180f / Mathf.Max(1, Screen.width));

        public Vector2 ConsumeLook()
        {
            float sensitivity = GameManager.Instance != null ? GameManager.Instance.Settings.lookSensitivity : 1f;
            Vector2 value = look * sensitivity;
            look = Vector2.zero;
            return value;
        }

        public bool ConsumeCrouch() => Consume(ref crouch);
        public bool ConsumeReload() => Consume(ref reload);
        public bool ConsumeInteract() => Consume(ref interact);
        public bool ConsumeSwitchWeapon() => Consume(ref switchWeapon);
        public bool ConsumeFireMode() => Consume(ref fireMode);
        public bool ConsumeViewToggle() => Consume(ref viewToggle);

        private static bool Consume(ref bool flag)
        {
            bool value = flag;
            flag = false;
            return value;
        }

        private void OnDisable()
        {
            Move = Vector2.zero;
            FireHeld = SprintHeld = aimHeld = aimToggled = false;
        }

#if ENABLE_LEGACY_INPUT_MANAGER
        private void Update()
        {
            if (ExternalControls || Application.isMobilePlatform) return;

            if (GameManager.Instance != null && GameManager.Instance.State != GameState.Playing)
            {
                Cursor.lockState = CursorLockMode.None;
                FireHeld = false;
                Move = Vector2.zero;
                return;
            }

            // İlk tıklama imleci kilitler; test panelinin düğmeleri Alt basılıyken kullanılır.
            if (Input.GetKey(KeyCode.LeftAlt)) Cursor.lockState = CursorLockMode.None;
            else if (Input.GetMouseButtonDown(0) && Cursor.lockState != CursorLockMode.Locked)
                Cursor.lockState = CursorLockMode.Locked;

            bool locked = Cursor.lockState == CursorLockMode.Locked;
            var move = new Vector2(
                (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f),
                (Input.GetKey(KeyCode.W) ? 1f : 0f) - (Input.GetKey(KeyCode.S) ? 1f : 0f));
            SetMove(move);

            if (locked) look += new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 2.2f;
            FireHeld = locked && Input.GetMouseButton(0);
            aimHeld = locked && Input.GetMouseButton(1);
            SprintHeld = Input.GetKey(KeyCode.LeftShift);

            if (Input.GetKeyDown(KeyCode.C)) PressCrouch();
            if (Input.GetKeyDown(KeyCode.R)) PressReload();
            if (Input.GetKeyDown(KeyCode.E)) PressInteract();
            if (Input.GetKeyDown(KeyCode.Q)) PressSwitchWeapon();
            if (Input.GetKeyDown(KeyCode.B)) PressFireMode();
            if (Input.GetKeyDown(KeyCode.V)) PressViewToggle();
        }
#endif
    }
}
