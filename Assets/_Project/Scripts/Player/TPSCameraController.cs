using Joak.Core;
using Joak.Weapons;
using UnityEngine;

namespace Joak.Player
{
    /// <summary>
    /// Sağ omuz üstü kamera, nişan yakınlaştırma, red-dot görünümü, araç takibi ve
    /// sinematik orbit/dolly geçişleri.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class TPSCameraController : MonoBehaviour
    {
        public enum Mode { Shoulder, Vehicle, Orbit, Dolly }

        [Header("Omuz kamerası")]
        [SerializeField] private Vector3 exploreOffset = new Vector3(0.62f, 0.12f, -3.1f);
        [SerializeField] private Vector3 aimOffset = new Vector3(0.55f, 0.08f, -1.6f);
        [SerializeField] private float exploreFov = 62f;
        [SerializeField] private float standingPivot = 1.6f;
        [SerializeField] private float crouchPivot = 1.15f;

        public Mode CurrentMode { get; private set; } = Mode.Shoulder;
        public float Yaw { get; private set; }
        public float Pitch { get; private set; }
        public Camera Camera { get; private set; }
        /// <summary>Açıkken nişan alınca silahın nişangahından bakılır.</summary>
        public bool RedDotView { get; set; }

        private Transform target;
        private HealthSystem targetHealth;
        private Transform sight;
        private bool aiming;
        private float aimFov = 45f;
        private float aimBlend;
        private float pivotHeight;
        private Vector2 recoil;
        private float trauma;
        private int obstacleMask;

        private Transform orbitCenter;
        private float orbitRadius, orbitHeight, orbitSpeed, orbitAngle;
        private Vector3 dollyFrom, dollyTo;
        private float cinematicTime, cinematicDuration;
        private float vehicleSpeed;

        public Ray AimRay => Camera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        public bool InCinematic => CurrentMode == Mode.Orbit || CurrentMode == Mode.Dolly;

        private void Awake()
        {
            Camera = GetComponent<Camera>();
            pivotHeight = standingPivot;
            obstacleMask = Physics.DefaultRaycastLayers;
            foreach (string layer in new[] { "Player", "Squad", "Enemy", "Ragdoll", "Decal", "Projectile" })
            {
                int index = LayerMask.NameToLayer(layer);
                if (index >= 0) obstacleMask &= ~(1 << index);
            }
        }

        public void SetTarget(Transform player)
        {
            target = player;
            targetHealth = player != null ? player.GetComponent<HealthSystem>() : null;
            if (player == null) return;
            Yaw = player.eulerAngles.y;
            Pitch = 6f;
            CurrentMode = Mode.Shoulder;
        }

        public void SetAiming(bool value, float fov, Transform weaponSight)
        {
            aiming = value;
            aimFov = fov;
            sight = weaponSight;
        }

        public void AddLook(Vector2 degrees)
        {
            if (InCinematic) return;
            float zoom = Camera.fieldOfView / exploreFov;
            Vector2 scaled = degrees * Mathf.Clamp(zoom, 0.35f, 1f) * AimFriction();
            Yaw += scaled.x;
            Pitch = Mathf.Clamp(Pitch - scaled.y, -55f, 65f);
        }

        public void AddRecoil(float pitch, float yaw)
        {
            recoil += new Vector2(Random.Range(-yaw, yaw), pitch);
            Yaw += Random.Range(-yaw, yaw) * 0.25f;
        }

        public void Shake(float amount) => trauma = Mathf.Clamp01(trauma + amount);

        public void FollowVehicle(Transform vehicle)
        {
            target = vehicle;
            targetHealth = null;
            CurrentMode = Mode.Vehicle;
            Yaw = vehicle != null ? vehicle.eulerAngles.y : Yaw;
        }

        public void SetVehicleSpeed(float kilometresPerHour) => vehicleSpeed = kilometresPerHour;

        public void PlayOrbit(Transform center, float radius, float height, float degreesPerSecond, float duration)
        {
            if (center == null) return;
            orbitCenter = center;
            orbitRadius = radius;
            orbitHeight = height;
            orbitSpeed = degreesPerSecond;
            orbitAngle = transform.eulerAngles.y;
            cinematicTime = 0f;
            cinematicDuration = duration;
            CurrentMode = Mode.Orbit;
        }

        public void PlayDolly(Vector3 from, Vector3 to, Transform lookAt, float duration)
        {
            dollyFrom = from;
            dollyTo = to;
            orbitCenter = lookAt;
            cinematicTime = 0f;
            cinematicDuration = Mathf.Max(0.1f, duration);
            CurrentMode = Mode.Dolly;
        }

        public void StopCinematic()
        {
            if (InCinematic) CurrentMode = Mode.Shoulder;
        }

        private void LateUpdate()
        {
            float delta = Time.deltaTime;
            if (delta <= 0f) return;

            trauma = Mathf.Max(0f, trauma - delta * 1.6f);
            recoil = Vector2.Lerp(recoil, Vector2.zero, 1f - Mathf.Exp(-9f * delta));

            switch (CurrentMode)
            {
                case Mode.Orbit: UpdateOrbit(delta); break;
                case Mode.Dolly: UpdateDolly(delta); break;
                case Mode.Vehicle: UpdateVehicle(delta); break;
                default: UpdateShoulder(delta); break;
            }

            if (trauma > 0f)
            {
                float power = trauma * trauma;
                float time = Time.time * 22f;
                transform.rotation *= Quaternion.Euler(
                    (Mathf.PerlinNoise(time, 0f) - 0.5f) * 5f * power,
                    (Mathf.PerlinNoise(0f, time) - 0.5f) * 5f * power,
                    (Mathf.PerlinNoise(time, time) - 0.5f) * 3f * power);
            }
        }

        private void UpdateShoulder(float delta)
        {
            if (target == null) return;

            ApplyGyro(delta);
            aimBlend = Mathf.MoveTowards(aimBlend, aiming ? 1f : 0f, delta * 6f);

            float posture = targetHealth != null ? targetHealth.Posture : 1f;
            pivotHeight = Mathf.Lerp(pivotHeight, posture < 0.9f ? crouchPivot : standingPivot, delta * 10f);

            Quaternion rotation = Quaternion.Euler(Pitch - recoil.y, Yaw + recoil.x, 0f);
            Vector3 pivot = target.position + Vector3.up * pivotHeight;
            Vector3 offset = Vector3.Lerp(exploreOffset, aimOffset, aimBlend);

            Vector3 shoulder = Resolve(pivot, pivot + rotation * new Vector3(offset.x, offset.y, 0f));
            Vector3 position = Resolve(shoulder, shoulder + rotation * new Vector3(0f, 0f, offset.z));
            float fov = Mathf.Lerp(exploreFov, aimFov, aimBlend);

            if (RedDotView && aiming && sight != null) position = sight.position - rotation * Vector3.forward * 0.06f;

            transform.SetPositionAndRotation(position, rotation);
            Camera.fieldOfView = Mathf.Lerp(Camera.fieldOfView, fov, 1f - Mathf.Exp(-14f * delta));
        }

        private Vector3 Resolve(Vector3 from, Vector3 to)
        {
            Vector3 direction = to - from;
            float length = direction.magnitude;
            if (length < 0.001f) return to;
            direction /= length;
            return Physics.SphereCast(from, 0.18f, direction, out RaycastHit hit, length, obstacleMask,
                QueryTriggerInteraction.Ignore)
                ? from + direction * hit.distance
                : to;
        }

        private void UpdateVehicle(float delta)
        {
            if (target == null) return;

            Yaw = Mathf.LerpAngle(Yaw, target.eulerAngles.y, 1f - Mathf.Exp(-3.5f * delta));
            Quaternion rotation = Quaternion.Euler(10f, Yaw, 0f);
            Vector3 pivot = target.position + Vector3.up * 2.4f;
            float distance = Mathf.Lerp(8.5f, 10.5f, vehicleSpeed / 200f);
            // Arkadan gelen konvoy araçları kamerayı içeri itmesin.
            int mask = obstacleMask;
            obstacleMask &= ~LayerMask.GetMask("Vehicle");
            Vector3 position = Resolve(pivot, pivot - rotation * Vector3.forward * distance);
            obstacleMask = mask;

            transform.SetPositionAndRotation(position, rotation);
            float fov = Mathf.Lerp(62f, 80f, vehicleSpeed / 210f);
            Camera.fieldOfView = Mathf.Lerp(Camera.fieldOfView, fov, delta * 3f);
            if (vehicleSpeed > 150f) trauma = Mathf.Max(trauma, 0.18f);
        }

        private void UpdateOrbit(float delta)
        {
            cinematicTime += delta;
            if (orbitCenter == null || cinematicTime >= cinematicDuration)
            {
                CurrentMode = Mode.Shoulder;
                return;
            }

            orbitAngle += orbitSpeed * delta;
            Vector3 center = orbitCenter.position;
            Vector3 position = center + Quaternion.Euler(0f, orbitAngle, 0f) * new Vector3(0f, orbitHeight, -orbitRadius);
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(center + Vector3.up - position));
            Camera.fieldOfView = Mathf.Lerp(Camera.fieldOfView, 50f, delta * 2f);
        }

        private void UpdateDolly(float delta)
        {
            cinematicTime += delta;
            float k = Mathf.SmoothStep(0f, 1f, cinematicTime / cinematicDuration);
            Vector3 position = Vector3.Lerp(dollyFrom, dollyTo, k);
            Vector3 focus = orbitCenter != null ? orbitCenter.position + Vector3.up : position + transform.forward;
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(focus - position));
            if (cinematicTime >= cinematicDuration) CurrentMode = Mode.Shoulder;
        }

        private void ApplyGyro(float delta)
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            bool wanted = aiming && GameManager.Instance != null && GameManager.Instance.Settings.gyroAim
                          && SystemInfo.supportsGyroscope;
            if (!wanted) return;
            Input.gyro.enabled = true;
            Vector3 rate = Input.gyro.rotationRateUnbiased * Mathf.Rad2Deg * delta;
            Yaw -= rate.y;
            Pitch = Mathf.Clamp(Pitch - rate.x, -55f, 65f);
#endif
        }

        /// <summary>Nişangah hedefin üzerindeyken dönüş yavaşlar; otomatik kilitlenme yoktur.</summary>
        private float AimFriction()
        {
            if (!aiming || GameManager.Instance == null || !GameManager.Instance.Settings.aimAssist) return 1f;

            Ray ray = AimRay;
            var list = HealthSystem.All;
            for (int i = 0; i < list.Count; i++)
            {
                HealthSystem other = list[i];
                if (!other.IsAlive || other.team != Team.Hostile) continue;
                Vector3 toTarget = other.AimPoint - ray.origin;
                if (toTarget.sqrMagnitude > 90f * 90f || Vector3.Angle(ray.direction, toTarget) > 3.5f) continue;
                if (!Physics.Linecast(ray.origin, other.AimPoint, obstacleMask, QueryTriggerInteraction.Ignore))
                    return 0.6f;
            }

            return 1f;
        }
    }
}
