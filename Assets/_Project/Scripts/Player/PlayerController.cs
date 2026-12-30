using Joak.Core;
using Joak.World;
using UnityEngine;

namespace Joak.Player
{
    /// <summary>Kameraya göre hareket, koşu, çömelme, otomatik siper ve animasyon sürüşü.</summary>
    [RequireComponent(typeof(CharacterController), typeof(TacticalInput), typeof(HealthSystem))]
    [RequireComponent(typeof(WeaponSystem), typeof(CoverSystem), typeof(InteractionController))]
    public sealed class PlayerController : MonoBehaviour
    {
        [SerializeField] private float aimSpeed = 2.2f;
        [SerializeField] private float runSpeed = 4.3f;
        [SerializeField] private float sprintSpeed = 6.4f;
        [SerializeField] private float crouchSpeed = 2f;
        [SerializeField] private float carrySpeed = 2.6f;
        [SerializeField] private float acceleration = 22f;

        private CharacterController controller;
        private TacticalInput input;
        private HealthSystem health;
        private WeaponSystem weapons;
        private CoverSystem cover;
        private InteractionController interaction;
        private CharacterRig rig;
        private TPSCameraController view;

        private Vector3 velocity;
        private float fallSpeed;
        private bool crouchToggled;
        private bool sprintLocked;
        private float fullPushTime;

        public bool IsCrouched { get; private set; }
        public bool IsSprinting { get; private set; }

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            input = GetComponent<TacticalInput>();
            health = GetComponent<HealthSystem>();
            weapons = GetComponent<WeaponSystem>();
            cover = GetComponent<CoverSystem>();
            interaction = GetComponent<InteractionController>();
        }

        public void Configure(CharacterRig characterRig, TPSCameraController cameraController)
        {
            rig = characterRig;
            view = cameraController;
            weapons.Configure(rig, view);
            if (view != null) view.SetTarget(transform);
            health.Died += (_, __) =>
            {
                rig.Dead = true;
                input.enabled = false;
                weapons.enabled = false;
                interaction.enabled = false;
            };
        }

        private void Update()
        {
            if (rig == null || !health.IsAlive || Time.deltaTime <= 0f) return;
            // Araçtayken karakter denetleyicisi kapatılır; hareket uygulanmaz.
            if (!controller.enabled) return;

            Vector2 stick = input.Move;
            float magnitude = stick.magnitude;
            bool carrying = interaction.Carried != null;
            bool combat = !carrying && (input.AimActive || input.FireHeld || Time.time - weapons.LastShotTime < 0.8f);

            if (input.ConsumeCrouch()) crouchToggled = !crouchToggled;
            if (input.ConsumeViewToggle() && view != null) view.RedDotView = !view.RedDotView;
            UpdateSprintLock(magnitude);
            IsSprinting = (input.SprintHeld || sprintLocked) && magnitude > 0.5f && !input.AimActive
                          && !input.FireHeld && !carrying;
            if (IsSprinting) crouchToggled = false;

            Quaternion yaw = Quaternion.Euler(0f, view != null ? view.Yaw : transform.eulerAngles.y, 0f);
            Vector3 wish = yaw * new Vector3(stick.x, 0f, stick.y);

            cover.Tick(yaw * Vector3.forward);
            bool hidingBehindCover = cover.LowCover && magnitude < 0.3f && !combat;
            IsCrouched = !IsSprinting && !carrying && (crouchToggled || hidingBehindCover);
            SetStance(IsCrouched);

            float speed = carrying ? carrySpeed :
                IsSprinting ? sprintSpeed :
                IsCrouched ? crouchSpeed :
                combat ? aimSpeed : runSpeed;
            velocity = Vector3.MoveTowards(velocity, wish * speed, acceleration * Time.deltaTime);
            fallSpeed = controller.isGrounded ? -2f : fallSpeed + Physics.gravity.y * Time.deltaTime;
            controller.Move((velocity + Vector3.up * fallSpeed) * Time.deltaTime);

            if (combat) Face(yaw * Vector3.forward, 900f);
            else if (wish.sqrMagnitude > 0.02f) Face(wish, 540f);

            weapons.Holstered = IsSprinting || carrying;
            if (view != null) view.SetAiming(input.AimActive && !carrying, weapons.Current.Data.aimFov, weapons.Sight);

            rig.Speed = new Vector2(controller.velocity.x, controller.velocity.z).magnitude;
            rig.Crouched = IsCrouched;
            rig.Aiming = combat;
            rig.AimPitch = view != null ? view.Pitch : 0f;
            MissionAnchor.PlayerFocus = transform;
        }

        /// <summary>Kamera bakışı hareketten sonra uygulanır; duraklamada işlenmez.</summary>
        private void LateUpdate()
        {
            Vector2 look = input.ConsumeLook();
            if (view != null && health.IsAlive && Time.deltaTime > 0f) view.AddLook(look);
        }

        private void UpdateSprintLock(float magnitude)
        {
            bool allowed = input.ExternalControls && GameManager.Instance != null
                           && GameManager.Instance.Settings.sprintLock;
            if (!allowed || magnitude < 0.5f || input.AimActive || input.FireHeld)
            {
                sprintLocked = false;
                fullPushTime = 0f;
                return;
            }

            fullPushTime = magnitude > 0.98f ? fullPushTime + Time.deltaTime : 0f;
            if (fullPushTime > 0.9f) sprintLocked = true;
        }

        private void SetStance(bool crouched)
        {
            float height = crouched ? 1.25f : 1.8f;
            controller.height = height;
            controller.center = new Vector3(0f, height * 0.5f, 0f);
            health.Posture = crouched ? 0.68f : 1f;
        }

        private void Face(Vector3 direction, float degreesPerSecond)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.001f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction),
                degreesPerSecond * Time.deltaTime);
        }
    }
}
