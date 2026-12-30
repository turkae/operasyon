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

            crouchBlend = Mathf.MoveTowards(crouchBlend, Crouched ? 1f : 0f, delta * 5f);
            aimBlend = Mathf.MoveTowards(aimBlend, Aiming ? 1f : 0f, delta * 7f);
            recoil = Mathf.MoveTowards(recoil, 0f, delta * 9f);

            float moving = Mathf.Clamp01(Speed / 1.5f);
            float running = Mathf.InverseLerp(3f, 6f, Speed);
            phase += delta * Mathf.Lerp(5.5f, 11f, running) * (moving > 0.01f ? 1f : 0f);

            float bob = Mathf.Abs(Mathf.Sin(phase)) * 0.045f * moving;
            float breathe = Mathf.Sin(Time.time * 1.7f) * 0.004f;
            hips.localPosition = new Vector3(0f, 0.93f - 0.36f * crouchBlend + bob + breathe, -0.08f * crouchBlend);

            float lean = Mathf.Lerp(Mathf.Lerp(3f, 16f, running), 18f, crouchBlend);
            float pitch = Mathf.Lerp(lean, Mathf.Clamp(AimPitch, -55f, 55f) + 4f * crouchBlend, aimBlend);
            spine.localRotation = Quaternion.Euler(pitch * 0.4f, 0f, 0f);
            chest.localRotation = Quaternion.Euler(pitch * 0.6f - recoil * 2f, 0f, 0f);
            head.localRotation = Quaternion.Euler(-lean * 0.5f * (1f - aimBlend), 0f, 0f);

            float stride = Mathf.Lerp(0.26f, 0.5f, running) * moving;
            float lift = Mathf.Lerp(0.1f, 0.26f, running) * moving;
            Leg(thighL, shinL, footL, -0.11f, phase, stride, lift, 0.2f * crouchBlend);
            Leg(thighR, shinR, footR, 0.11f, phase + Mathf.PI, stride, lift, -0.2f * crouchBlend);

            // Yalnızca teslim için gizlenen silah geri açılır; alınan veya düşen silah gizli kalır.
            if (Weapon != null && HandsUp != hiddenForHands)
            {
                hiddenForHands = HandsUp;
                Weapon.gameObject.SetActive(!HandsUp);
            }

            if (HandsUp) RaiseHands();
            else if (Weapon != null && Weapon.gameObject.activeSelf) HoldWeapon(running);
            else SwingArms(moving);

            if (Salute && !HandsUp)
                SolveTwoBone(upperArmR, forearmR, handR, head.TransformPoint(new Vector3(0.11f, 0.13f, 0.09f)),
                    transform.TransformDirection(new Vector3(1f, -0.2f, 0f)));
        }

        private void Leg(Transform thigh, Transform shin, Transform foot, float side, float legPhase,
            float stride, float lift, float stance)
        {
            var local = new Vector3(side, 0.08f + Mathf.Max(0f, Mathf.Cos(legPhase)) * lift,
                Mathf.Sin(legPhase) * stride + stance);
            SolveTwoBone(thigh, shin, foot, transform.TransformPoint(local), transform.forward);
            foot.rotation = transform.rotation;
        }

        private void HoldWeapon(float running)
        {
            bool sidearm = Weapon.isSidearm;
            Vector3 readyPosition = sidearm ? new Vector3(0.1f, -0.12f, 0.3f) : new Vector3(0.11f, -0.02f, 0.17f);
            Quaternion readyRotation = Quaternion.Euler(sidearm ? 40f : 28f, sidearm ? -10f : -32f, 0f);
            Vector3 aimPosition = sidearm ? new Vector3(0.05f, 0.17f, 0.44f) : new Vector3(0.08f, 0.13f, 0.17f);

            // Koşarken namlu biraz daha aşağı bakar.
            readyRotation *= Quaternion.Euler(12f * running, 0f, 0f);
            Vector3 position = Vector3.Lerp(readyPosition, aimPosition, aimBlend) + Vector3.back * (recoil * 0.035f);
            weaponMount.localPosition = position;
            weaponMount.localRotation = Quaternion.Slerp(readyRotation, Quaternion.identity, aimBlend);
            Weapon.AnimateReload(ReloadProgress);

            Vector3 support = Weapon.foregrip.position;
            if (ReloadProgress > 0f && Weapon.magazine != null)
            {
                Vector3 magazine = Weapon.magazine.TransformPoint(new Vector3(0f, -0.08f, 0.12f));
                Vector3 pouch = chest.TransformPoint(new Vector3(-0.14f, -0.12f, 0.16f));
                float toPouch = Mathf.Sin(Mathf.Clamp01((ReloadProgress - 0.2f) / 0.55f) * Mathf.PI);
                float onWeapon = Mathf.Clamp01(Mathf.Min(ReloadProgress, 1f - ReloadProgress) * 7f);
                support = Vector3.Lerp(support, Vector3.Lerp(magazine, pouch, toPouch), onWeapon);
            }

            SolveTwoBone(upperArmR, forearmR, handR, Weapon.grip.position,
                transform.TransformDirection(new Vector3(1f, -0.8f, -0.4f)));
            SolveTwoBone(upperArmL, forearmL, handL, support,
                transform.TransformDirection(new Vector3(-1f, -1f, -0.1f)));
        }

        private void RaiseHands()
        {
            SolveTwoBone(upperArmR, forearmR, handR, chest.TransformPoint(new Vector3(0.36f, 0.42f, 0.04f)),
                transform.TransformDirection(new Vector3(1f, -1f, 0f)));
            SolveTwoBone(upperArmL, forearmL, handL, chest.TransformPoint(new Vector3(-0.36f, 0.42f, 0.04f)),
                transform.TransformDirection(new Vector3(-1f, -1f, 0f)));
        }

        private void SwingArms(float moving)
        {
            float swing = Mathf.Sin(phase) * 28f * moving;
            upperArmL.localRotation = Quaternion.Euler(swing, 0f, -4f);
            upperArmR.localRotation = Quaternion.Euler(-swing, 0f, 4f);
            forearmL.localRotation = Quaternion.Euler(-14f, 0f, 0f);
            forearmR.localRotation = Quaternion.Euler(-14f, 0f, 0f);
        }

        /// <summary>Kemikler dinlenme duruşunda yerel -Y boyunca uzanır.</summary>
        private static void SolveTwoBone(Transform upper, Transform lower, Transform end, Vector3 target, Vector3 pole)
        {
            upper.localRotation = Quaternion.identity;
            lower.localRotation = Quaternion.identity;

            float a = Vector3.Distance(upper.position, lower.position);
            float b = Vector3.Distance(lower.position, end.position);
            Vector3 toTarget = target - upper.position;
            float distance = Mathf.Clamp(toTarget.magnitude, Mathf.Abs(a - b) + 0.001f, a + b - 0.001f);
            Vector3 direction = toTarget.normalized;
            Vector3 bend = Vector3.ProjectOnPlane(pole, direction).normalized;

            float cosine = Mathf.Clamp((a * a + distance * distance - b * b) / (2f * a * distance), -1f, 1f);
            Vector3 joint = upper.position + (direction * cosine + bend * Mathf.Sqrt(1f - cosine * cosine)) * a;

            upper.rotation = Quaternion.FromToRotation(-upper.up, joint - upper.position) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(-lower.up, target - lower.position) * lower.rotation;
        }
    }
}
