using UnityEngine;

namespace Joak.World
{
    /// <summary>
    /// İskelet ve prosedürel animasyon: yürüme/koşu, çömelme, silah tutuşu (iki
    /// kemikli IK), nişan açısı, şarjör değişimi ve düşme.
    /// </summary>
    [DefaultExecutionOrder(-5)] // kamera, silah nişangahını güncel pozdan okusun
    public sealed class CharacterRig : MonoBehaviour
    {
        public Transform body, hips, spine, chest, head;
        public Transform upperArmL, forearmL, handL, upperArmR, forearmR, handR;
        public Transform thighL, shinL, footL, thighR, shinR, footR;
        public Transform weaponMount;
        [HideInInspector] public float hipHeight = 0.93f, legSide = 0.11f, ankleHeight = 0.08f;
        [Tooltip("Harici prefab kullanılırsa: Speed, Crouched, Aiming, Dead parametreleri sürülür.")]
        public Animator externalAnimator;

        public float Speed { get; set; }
        public bool Crouched { get; set; }
        public bool Aiming { get; set; }
        /// <summary>Derece; pozitif aşağı bakar.</summary>
        public float AimPitch { get; set; }
        public float ReloadProgress { get; set; }
        public bool Dead { get; set; }
        /// <summary>Yaralı veya ölü taklidi; false yapılınca karakter doğrulur.</summary>
        public bool Lying { get; set; }
        public bool HandsUp { get; set; }
        public bool Salute { get; set; }
        public WeaponRig Weapon { get; private set; }

        private float phase;
        private float crouchBlend;
        private float aimBlend;
        private float fallBlend;
        private float recoil;
        private bool hiddenForHands;
        private Transform viewer;
        private Vector3 lastPosition;
        private Vector3 stepDirection = Vector3.forward;
        private float smoothSpeed;

        public void SetWeapon(WeaponRig weapon)
        {
            if (Weapon != null) Weapon.gameObject.SetActive(false);
            Weapon = weapon;
            if (Weapon == null) return;
            Weapon.transform.SetParent(weaponMount != null ? weaponMount : transform, false);
            Weapon.gameObject.SetActive(true);
            hiddenForHands = false;
        }

        public void Kick() => recoil = 1f;

        private void LateUpdate()
        {
            float delta = Time.deltaTime;
            if (externalAnimator != null)
            {
                externalAnimator.SetFloat("Speed", Speed);
                externalAnimator.SetBool("Crouched", Crouched);
                externalAnimator.SetBool("Aiming", Aiming);
                externalAnimator.SetBool("Dead", Dead);
                return;
            }

            if (hips == null) return;

            if (viewer == null && Camera.main != null) viewer = Camera.main.transform;
            if (viewer != null && (viewer.position - transform.position).sqrMagnitude > 170f * 170f) return;

            float fallTarget = Dead || Lying ? 1f : 0f;
            if (fallBlend != fallTarget)
            {
                fallBlend = Mathf.MoveTowards(fallBlend, fallTarget, delta / 0.6f);
                float eased = fallBlend * fallBlend;
                body.localRotation = Quaternion.Euler(-90f * eased, 0f, 0f);
                body.localPosition = new Vector3(0f, 0.16f * eased, 0f);
            }

            if (fallTarget > 0f && fallBlend >= 1f) return;

            crouchBlend = Mathf.MoveTowards(crouchBlend, Crouched ? 1f : 0f, delta * 4f);
            aimBlend = Mathf.MoveTowards(aimBlend, Aiming ? 1f : 0f, delta * 6f);
            recoil = Mathf.MoveTowards(recoil, 0f, delta * 9f);
            smoothSpeed = Mathf.MoveTowards(smoothSpeed, Speed, delta * 14f);
            TrackStep(delta);

            float crouch = Mathf.SmoothStep(0f, 1f, crouchBlend);
            float aim = Mathf.SmoothStep(0f, 1f, aimBlend);
            float moving = Mathf.Clamp01(smoothSpeed / 1.2f);
            float running = Mathf.Clamp01((smoothSpeed - 3f) / 3f);
            bool rifle = Weapon != null && !Weapon.isSidearm && !HandsUp;

            // Bir tam adım döngüsü 0..1; ayak yerdeyken zeminle aynı hızda geriye gider.
            float cycles = 0.78f + 0.15f * smoothSpeed;
            float planted = Mathf.Lerp(0.6f, 0.38f, running);
            float reach = Mathf.Min(smoothSpeed * planted / cycles * 0.5f, Mathf.Lerp(0.34f, 0.46f, running));
            if (moving > 0.01f) phase = Mathf.Repeat(phase + delta * cycles, 1f);
            float swing = Mathf.Cos(phase * Mathf.PI * 2f) * moving;

            float breathe = Mathf.Sin(Time.time * 1.6f + hipHeight * 100f);
            float lean = Mathf.Lerp(Mathf.Lerp(2f, 13f, running) * moving, 12f, crouch);
            float aimPitch = Mathf.Clamp(AimPitch, -55f, 55f);
            float pitch = Mathf.Lerp(lean, aimPitch, aim);
            float blade = !rifle ? Mathf.Lerp(0f, Weapon != null ? 8f : 0f, aim) : Mathf.Lerp(14f, 40f, aim);

            float drop = 0.018f + Mathf.Lerp(0.028f, 0.075f, running) * moving
                         + Mathf.Cos(phase * Mathf.PI * 4f) * 0.018f * moving + 0.4f * crouch;
            hips.localPosition = new Vector3(0f, hipHeight - drop + breathe * 0.003f, -0.1f * crouch);
            hips.localRotation = Quaternion.Euler(0f, blade * 0.35f + 5f * swing, 0f);
            spine.localRotation = Quaternion.Euler(pitch * 0.4f, blade * 0.25f - 3f * swing, 0f);
            Quaternion facing = transform.rotation;
            if (fallBlend > 0f) facing = body.rotation;
            chest.rotation = facing * Quaternion.Euler(pitch - recoil * 2f + breathe * 0.5f, 0f, 0f)
                                    * Quaternion.Euler(0f, blade - 6f * swing * (1f - aim), 0f);
            head.rotation = facing * Quaternion.Euler(Mathf.Lerp(lean * 0.25f, aimPitch, aim), 0f, 0f)
                                   * Quaternion.Euler(rifle ? 7f * aim : 2f * aim, 0f, rifle ? -9f * aim : 0f);

            Leg(thighL, shinL, footL, -1f, phase, planted, reach, moving, running, aim, crouch);
            Leg(thighR, shinR, footR, 1f, phase + 0.5f, planted, reach, moving, running, aim, crouch);

            // Yalnızca teslim için gizlenen silah geri açılır; alınan veya düşen silah gizli kalır.
            if (Weapon != null && HandsUp != hiddenForHands)
            {
                hiddenForHands = HandsUp;
                Weapon.gameObject.SetActive(!HandsUp);
            }

            if (HandsUp) RaiseHands();
            else if (Weapon != null && Weapon.gameObject.activeSelf) HoldWeapon(facing, pitch, blade, aim, running);
            else SwingArms(swing, moving, running);

            if (Salute && !HandsUp)
            {
                Quaternion palm = facing * GripFrame(new Vector3(-0.75f, 0.6f, 0.15f), new Vector3(0.2f, 0.75f, -0.5f));
                SolveArm(upperArmR, forearmR, handR, head.TransformPoint(new Vector3(0.17f, 0.12f, 0.1f)),
                    facing * new Vector3(1f, -0.35f, 0.1f), palm);
            }
        }

        /// <summary>Adım yönünü gerçek hareketten okur; yana ve geriye yürüyüşte ayaklar kaymaz.</summary>
        private void TrackStep(float delta)
        {
            Vector3 position = transform.position;
            Vector3 moved = position - lastPosition;
            lastPosition = position;
            moved.y = 0f;
            if (delta <= 0f || moved.sqrMagnitude > 1f || moved.magnitude / delta < 0.3f) return;
            Vector3 local = transform.InverseTransformDirection(moved).normalized;
            stepDirection = Vector3.Slerp(stepDirection, local, 1f - Mathf.Exp(-10f * delta));
            stepDirection.y = 0f;
            stepDirection = stepDirection.sqrMagnitude > 0.01f ? stepDirection.normalized : local;
        }

        private void Leg(Transform thigh, Transform shin, Transform foot, float side, float legPhase, float planted,
            float reach, float moving, float running, float aim, float crouch)
        {
            float p = Mathf.Repeat(legPhase, 1f);
            float heel = Mathf.Lerp(26f, 42f, running);
            float along, toe, lift = 0f;
            if (p < planted)
            {
                float t = p / planted;
                along = reach * (1f - 2f * t);
                toe = -14f * Mathf.Max(0f, 1f - t / 0.18f) + heel * Mathf.Pow(Mathf.Max(0f, (t - 0.62f) / 0.38f), 1.5f);
            }
            else
            {
                float t = (p - planted) / (1f - planted);
                along = Mathf.Lerp(-reach, reach, t * t * (3f - 2f * t));
                toe = Mathf.Lerp(heel, -14f, t * 1.15f);
                lift = Mathf.Lerp(0.07f, 0.26f, running) * Mathf.Sin(Mathf.PI * t) * (1f - 0.35f * t);
            }

            toe *= moving;
            float height = lift * moving + Mathf.Sin(Mathf.Max(0f, toe) * Mathf.Deg2Rad) * 0.15f;
            float still = 1f - moving;
            if (side > 0f)
            {
                // Çömelirken sağ ayak parmak ucuna basar.
                float kneel = crouch * still;
                toe = Mathf.Lerp(toe, 38f, kneel);
                height = Mathf.Lerp(height, 0.1f, kneel);
            }

            float width = legSide * Mathf.Lerp(1.35f, 0.9f, moving);
            float stagger = -side * (0.1f * aim * still + 0.24f * crouch * (1f - 0.6f * moving));
            Vector3 local = new Vector3(side * width, ankleHeight + height, stagger) + stepDirection * (along * moving);
            float outward = side * 9f + (side > 0f ? 14f * aim * still : 0f);
            SolveTwoBone(thigh, shin, foot, body.TransformPoint(local),
                body.TransformDirection(new Vector3(side * 0.18f, 0f, 1f)), 1f);
            foot.rotation = body.rotation * Quaternion.Euler(0f, outward, 0f) * Quaternion.Euler(toe, 0f, 0f);
        }

        /// <summary>
        /// Silah gövde yönünde tutulur, göğüs yan döner; eller kabza ve el kundağına
        /// gerçek kavrama açısıyla oturur.
        /// </summary>
        private void HoldWeapon(Quaternion facing, float pitch, float blade, float aim, float running)
        {
            bool sidearm = Weapon.isSidearm;
            Vector3 readyPosition = sidearm ? new Vector3(0.05f, -0.02f, 0.31f) : new Vector3(0.13f, 0.02f, 0.25f);
            Vector3 aimPosition = sidearm ? new Vector3(0.03f, 0.27f, 0.44f) : new Vector3(0.085f, 0.245f, 0.335f);
            Quaternion readyRotation = sidearm ? Quaternion.Euler(48f, -12f, 0f)
                : Quaternion.Euler(33f + 10f * running, -38f, -8f);

            Quaternion torso = facing * Quaternion.Euler(pitch, 0f, 0f);
            Quaternion hold = torso * Quaternion.Slerp(readyRotation, Quaternion.identity, aim);
            Vector3 grip = chest.position + torso * (Vector3.Lerp(readyPosition, aimPosition, aim)
                                                     + Vector3.back * (recoil * 0.035f));
            weaponMount.SetPositionAndRotation(grip, hold);
            Weapon.AnimateReload(ReloadProgress);

            Quaternion rightHand = hold * Quaternion.Euler(sidearm ? -80f : -72f, 0f, 0f);
            Vector3 rightWrist = grip + hold * new Vector3(0f, -0.03f, -0.005f) + rightHand * new Vector3(0.012f, 0.082f, 0f);
            SolveArm(upperArmR, forearmR, handR, rightWrist,
                facing * Quaternion.Euler(0f, blade, 0f) * new Vector3(0.8f, -1f, -0.35f), rightHand);

            Quaternion leftHand;
            Vector3 leftWrist;
            if (sidearm)
            {
                leftHand = hold * Quaternion.Euler(-62f, 0f, 0f) * Quaternion.Euler(0f, -28f, 0f);
                leftWrist = grip + hold * new Vector3(-0.004f, -0.045f, 0.02f) + leftHand * new Vector3(-0.03f, 0.082f, 0f);
            }
            else
            {
                float support = Mathf.Min(Weapon.transform.InverseTransformPoint(Weapon.foregrip.position).z, 0.235f);
                leftHand = hold * UnderGrip;
                leftWrist = grip + hold * new Vector3(0f, 0.018f, support) + leftHand * new Vector3(-0.034f, 0.075f, 0f);
            }

            if (ReloadProgress > 0f && Weapon.magazine != null)
            {
                Vector3 magazine = Weapon.magazine.TransformPoint(new Vector3(0f, -0.16f, sidearm ? -0.02f : 0.12f));
                Vector3 pouch = chest.TransformPoint(new Vector3(-0.1f, -0.2f, 0.26f));
                float toPouch = Mathf.Sin(Mathf.Clamp01((ReloadProgress - 0.2f) / 0.55f) * Mathf.PI);
                float onWeapon = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Min(ReloadProgress, 1f - ReloadProgress) * 7f));
                leftWrist = Vector3.Lerp(leftWrist, Vector3.Lerp(magazine, pouch, toPouch), onWeapon);
                leftHand = Quaternion.Slerp(leftHand, hold * Quaternion.Euler(-150f, 0f, 0f), onWeapon * 0.6f);
            }

            SolveArm(upperArmL, forearmL, handL, leftWrist, facing * new Vector3(-0.55f, -1f, -0.05f), leftHand);
        }

        /// <summary>Sol avuç yukarı bakar, parmaklar el kundağını alttan sarar.</summary>
        private static readonly Quaternion UnderGrip = GripFrame(new Vector3(0.62f, 0.28f, 0.72f), new Vector3(0.25f, 1f, -0.1f));

        private static Quaternion GripFrame(Vector3 fingers, Vector3 side)
        {
            fingers.Normalize();
            side = Vector3.ProjectOnPlane(side, fingers).normalized;
            // Yerel -Y parmak yönü; +X solda avuç, sağda el sırtı.
            return Quaternion.LookRotation(Vector3.Cross(side, -fingers), -fingers);
        }

        private void RaiseHands()
        {
            Quaternion facing = transform.rotation;
            Quaternion rightUp = facing * GripFrame(Vector3.up, Vector3.back);
            Quaternion leftUp = facing * GripFrame(Vector3.up, Vector3.forward);
            SolveArm(upperArmR, forearmR, handR, chest.TransformPoint(new Vector3(0.34f, 0.44f, 0.1f)),
                facing * new Vector3(1f, -0.6f, 0.1f), rightUp);
            SolveArm(upperArmL, forearmL, handL, chest.TransformPoint(new Vector3(-0.34f, 0.44f, 0.1f)),
                facing * new Vector3(-1f, -0.6f, 0.1f), leftUp);
        }

        private void SwingArms(float swing, float moving, float running)
        {
            float angle = swing * Mathf.Lerp(26f, 40f, running);
            float bend = Mathf.Lerp(-12f, Mathf.Lerp(-22f, -78f, running), moving);
            float outward = Mathf.Lerp(hipHeight > 0.95f ? 12f : 4f, 38f, fallBlend);
            upperArmL.localRotation = Quaternion.Euler(angle, 0f, -outward);
            upperArmR.localRotation = Quaternion.Euler(-angle, 0f, outward);
            forearmL.localRotation = Quaternion.Euler(bend + Mathf.Min(0f, angle) * 0.4f, 0f, outward * 0.45f);
            forearmR.localRotation = Quaternion.Euler(bend + Mathf.Min(0f, -angle) * 0.4f, 0f, -outward * 0.45f);
            handL.localRotation = handR.localRotation = Quaternion.identity;
        }

        private static void SolveArm(Transform upper, Transform lower, Transform hand, Vector3 target, Vector3 pole,
            Quaternion handRotation)
        {
            SolveTwoBone(upper, lower, hand, target, pole, -1f);
            hand.rotation = handRotation;
        }

        /// <summary>
        /// İki kemikli ters kinematik. Kemikler yerel -Y boyunca uzanır; eklem
        /// menteşesi hep aynı yönde kaldığından kumaş ve dirsek burulmaz.
        /// hinge: dizde +1 (öne bükülür), dirsekte -1.
        /// </summary>
        private static void SolveTwoBone(Transform upper, Transform lower, Transform end, Vector3 target, Vector3 pole,
            float hinge)
        {
            float a = Vector3.Distance(upper.position, lower.position);
            float b = Vector3.Distance(lower.position, end.position);
            Vector3 origin = upper.position;
            Vector3 toTarget = target - origin;
            float distance = Mathf.Clamp(toTarget.magnitude, Mathf.Abs(a - b) + 0.001f, a + b - 0.001f);
            Vector3 direction = toTarget.normalized;
            Vector3 bend = Vector3.ProjectOnPlane(pole, direction).normalized;

            float cosine = Mathf.Clamp((a * a + distance * distance - b * b) / (2f * a * distance), -1f, 1f);
            Vector3 joint = origin + (direction * cosine + bend * Mathf.Sqrt(1f - cosine * cosine)) * a;
            Vector3 tip = origin + direction * distance;

            upper.rotation = Along(joint - origin, bend * hinge);
            lower.rotation = Along(tip - joint, bend * hinge);
        }

        private static Quaternion Along(Vector3 bone, Vector3 front)
        {
            bone.Normalize();
            return Quaternion.LookRotation(Vector3.ProjectOnPlane(front, bone), -bone);
        }
    }
}
