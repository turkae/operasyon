using System.Collections.Generic;
using Joak.AI;
using Joak.Core;
using Joak.Player;
using Joak.World;
using UnityEngine;

namespace Joak.Vehicles
{
    /// <summary>
    /// 4x4 zırhlı araç. Lider araç oyuncu tarafından sürülür; konvoy araçları aynı
    /// bileşeni takip modunda kullanır. Hareket kinematiktir ve araziye oturur.
    /// </summary>
    public sealed class EjderYalcinController : MonoBehaviour, ISquadTransport, IInteractable
    {
        public const float TopSpeed = 58.6f; // 211 km/sa

        private static readonly RaycastHit[] hits = new RaycastHit[12];

        public bool isLead;
        public int seats = 3;

        private readonly List<Vector3> trail = new List<Vector3>();
        private readonly Transform[] doors = new Transform[4];
        private VehicleRig rig;
        private AudioSource engine, siren;
        private PlayerController driver;
        private TPSCameraController view;
        private float speed;
        private float travelled;
        private bool sirenOn;

        public bool Occupied => driver != null;
        public float SpeedKmh => Mathf.Abs(speed) * 3.6f;
        public bool SirenOn => sirenOn;
        /// <summary>Gösterge için vites ve devir.</summary>
        public int Gear => speed < -0.5f ? -1 : Mathf.Clamp(1 + (int)(Mathf.Abs(speed) / 9.8f), 1, 6);
        public float Rpm01 => Mathf.Clamp01(0.18f + Mathf.Repeat(Mathf.Abs(speed), 9.8f) / 9.8f * 0.75f
                                            + (Occupied && VehicleInput.Gas ? 0.05f : 0f));
        public float Travelled => travelled;

        public int SeatCount => seats;
        public bool IsStopped => Mathf.Abs(speed) < 2f;
        public Transform DoorFor(int seat) => doors[seat % doors.Length];
        public Transform SeatFor(int seat) => transform;
        public void SetDoorsOpen(bool open) { }

        public string Prompt => "Araca bin";
        public Vector3 Position => transform.position;
        public float Range => 4.5f;

        public void Configure(VehicleRig vehicleRig, bool lead, int seatCount)
        {
            rig = vehicleRig;
            isLead = lead;
            seats = seatCount;
            var offsets = new[]
            {
                new Vector3(-2.2f, 0f, 0.6f), new Vector3(2.2f, 0f, 0.6f),
                new Vector3(-2.2f, 0f, -1.6f), new Vector3(2.2f, 0f, -1.6f)
            };
            for (int i = 0; i < doors.Length; i++)
            {
                doors[i] = new GameObject("Door" + i).transform;
                doors[i].SetParent(transform, false);
                doors[i].localPosition = offsets[i];
                doors[i].localRotation = Quaternion.Euler(0f, offsets[i].x < 0f ? -90f : 90f, 0f);
            }

            trail.Add(transform.position);
        }

        private void Start()
        {
            if (AudioManager.Instance == null) return;
            engine = AudioManager.Instance.CreateLoop(LoopSound.ArmoredEngine, transform, true, 0.6f);
            siren = AudioManager.Instance.CreateLoop(LoopSound.Siren, transform, true, 0.55f);
        }

        private void OnEnable()
        {
            if (isLead) Interactables.Register(this);
        }

        private void OnDisable() => Interactables.Unregister(this);

        /// <summary>Configure sonrası çağrılır.</summary>
        public void MakeInteractable()
        {
            if (isLead) Interactables.Register(this);
        }

        public bool CanInteract(InteractionController actor)
        {
            MissionDirector director = MissionDirector.Instance;
            if (director == null || Occupied) return false;
            return director.IsWaitingFor(MissionSignal.SquadBoarded) || director.Phase == MissionPhase.Convoy;
        }

        public void Interact(InteractionController actor)
        {
            driver = actor.GetComponent<PlayerController>();
            if (driver == null) return;
            view = Camera.main != null ? Camera.main.GetComponent<TPSCameraController>() : null;
            driver.gameObject.SetActive(false);
            VehicleInput.Reset();
            if (view != null) view.FollowVehicle(transform);
            MissionAnchor.PlayerFocus = transform;

            SquadCommanderAI squad = SquadCommanderAI.Instance;
            if (squad != null)
            {
                squad.Leader = transform;
                squad.BoardImmediately();
            }

            sirenOn = true;
            if (MissionDirector.Instance.IsWaitingFor(MissionSignal.SquadBoarded))
                MissionDirector.Instance.Report(MissionSignal.SquadBoarded);
        }

        private void Exit()
        {
            MissionDirector director = MissionDirector.Instance;
            if (director != null && director.Phase == MissionPhase.Convoy) return; // konvoy yolda

            PlayerController player = driver;
            driver = null;
            speed = 0f;
            Transform door = doors[0];
            Vector3 position = door.position;
            position.y = MissionLayout.Height(position.x, position.z) + 0.2f;
            player.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
            player.gameObject.SetActive(true);
            if (view != null) view.SetTarget(player.transform);
            MissionAnchor.PlayerFocus = player.transform;

            SquadCommanderAI squad = SquadCommanderAI.Instance;
            if (squad != null)
            {
                squad.Leader = player.transform;
                squad.Dismount(SquadGroup.All);
            }

            if (director != null && director.IsWaitingFor(MissionSignal.SquadDismounted))
                director.Report(MissionSignal.SquadDismounted);
        }

        private void Update()
        {
            float delta = Time.deltaTime;
            if (delta <= 0f || rig == null) return;

            if (isLead && Occupied) Drive(delta);

            rig.Flash(sirenOn);
            UpdateAudio();
        }

        private void Drive(float delta)
        {
            ReadKeyboard();
            MissionDirector director = MissionDirector.Instance;
            bool arrived = director != null && director.Phase != MissionPhase.Convoy
                           && director.Phase != MissionPhase.Briefing;

            if (VehicleInput.ConsumeSiren()) sirenOn = !sirenOn;
            if (director != null && director.IsWaitingFor(MissionSignal.ConvoyArrived)
                && transform.position.z > 2050f && sirenOn) sirenOn = false; // sessiz yaklaşma

            float acceleration = 0f;
            if (VehicleInput.Gas && !arrived) acceleration = 12f * (1f - Mathf.Clamp01(speed / TopSpeed));
            if (VehicleInput.Brake) acceleration = speed > 0.5f ? -24f : -5f;
            if (VehicleInput.Handbrake || arrived) acceleration = -Mathf.Sign(speed) * 28f;
            if (!VehicleInput.Gas && !VehicleInput.Brake) acceleration -= speed * 0.12f;

            speed = Mathf.Clamp(speed + acceleration * delta, -8f, TopSpeed);
            if (director != null && director.IsWaitingFor(MissionSignal.ConvoyArrived))
            {
                float limit = Mathf.Max(8f, Mathf.Sqrt(2f * 12f * Mathf.Max(0f, 2268f - transform.position.z)));
                speed = Mathf.Min(speed, limit);
            }
            if ((arrived || VehicleInput.Handbrake) && Mathf.Abs(speed) < 1f) speed = 0f;

            float turnRate = Mathf.Lerp(60f, 17f, Mathf.Abs(speed) / TopSpeed);
            float yaw = transform.eulerAngles.y
                        + VehicleInput.Steer * turnRate * Mathf.Clamp(speed / 6f, -1f, 1f) * delta;

            Vector3 position = transform.position;
            float offset = position.x - MissionLayout.RoadX(position.z);

            // Sürüş yardımı: direksiyon bırakılınca araç sağ şeride hizalanır.
            if (Mathf.Abs(VehicleInput.Steer) < 0.1f && speed > 4f && Mathf.Abs(offset) < 10f && position.z > 20f)
            {
                Vector3 ahead = MissionLayout.RoadPoint(position.z + 10f + speed * 0.5f, 2.8f) - position;
                float wanted = Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg;
                yaw = Mathf.MoveTowardsAngle(yaw, wanted, 45f * delta);
            }

            Quaternion heading = Quaternion.Euler(0f, yaw, 0f);
            Vector3 step = heading * Vector3.forward * (speed * delta);
            if (Blocked(step))
            {
                speed = 0f;
                step = Vector3.zero;
            }

            position += step;
            position = KeepOnMap(position);
            Settle(position, yaw, delta);

            travelled += step.magnitude;
            if ((trail[trail.Count - 1] - position).sqrMagnitude > 1f) trail.Add(position);
            rig.SpinWheels(speed * delta);
            if (view != null) view.SetVehicleSpeed(SpeedKmh);
            MissionAnchor.PlayerFocus = transform;

            if (VehicleInput.ConsumeExit() && Mathf.Abs(speed) < 4f) Exit();
        }

        private Vector3 KeepOnMap(Vector3 position)
        {
            float z = Mathf.Clamp(position.z, -20f, 2420f);
            if (!Mathf.Approximately(z, position.z)) speed = 0f;
            position.z = z;
            if (z < 40f)
            {
                position.x = Mathf.Clamp(position.x, -28f, 28f);
                return position;
            }

            float road = MissionLayout.RoadX(z);
            float limit = z > 2255f && z < 2310f ? 11f : 6.2f;
            float offset = position.x - road;
            if (Mathf.Abs(offset) <= limit) return position;
            position.x = road + Mathf.Clamp(offset, -limit, limit);
            speed *= 0.992f;
            return position;
        }

        private bool Blocked(Vector3 step)
        {
            float length = step.magnitude;
            if (length < 0.001f) return false;

            Vector3 origin = transform.position + Vector3.up * 1.5f;
            int mask = Physics.DefaultRaycastLayers & ~LayerMask.GetMask("Terrain", "Player", "Squad", "Enemy", "Ragdoll", "Decal");
            int count = Physics.SphereCastNonAlloc(origin, 0.8f, step / length, hits, length + 2.4f, mask,
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (hits[i].transform.IsChildOf(transform) || hits[i].distance <= 0f) continue;
                return true;
            }

            return false;
        }

        /// <summary>Aracı yüksekliğe ve eğime oturtur.</summary>
        private void Settle(Vector3 position, float yaw, float delta)
        {
            Quaternion heading = Quaternion.Euler(0f, yaw, 0f);
            Vector3 front = position + heading * Vector3.forward * 2f;
            Vector3 back = position - heading * Vector3.forward * 2f;
            float frontHeight = MissionLayout.Height(front.x, front.z);
            float backHeight = MissionLayout.Height(back.x, back.z);
            position.y = (frontHeight + backHeight) * 0.5f + 0.09f;
            float pitch = -Mathf.Atan2(frontHeight - backHeight, 4f) * Mathf.Rad2Deg;
            float roll = -VehicleInput.Steer * Mathf.Clamp01(Mathf.Abs(speed) / 30f) * 3f;
            transform.SetPositionAndRotation(position, Quaternion.Euler(pitch, yaw, isLead ? roll : 0f));
        }

        /// <summary>Konvoy aracı liderin izini sabit aralıkla takip eder.</summary>
        public void Follow(EjderYalcinController leader, float gap, float delta)
        {
            float back = gap;
            Vector3 target = transform.position;
            bool found = false;
            for (int i = leader.trail.Count - 1; i >= 0; i--)
            {
                Vector3 newer = i == leader.trail.Count - 1 ? leader.transform.position : leader.trail[i + 1];
                float segment = Vector3.Distance(newer, leader.trail[i]);
                if (segment >= back)
                {
                    target = Vector3.Lerp(newer, leader.trail[i], back / Mathf.Max(0.01f, segment));
                    found = true;
                    break;
                }

                back -= segment;
            }

            Vector3 to = target - transform.position;
            to.y = 0f;
            float distance = to.magnitude;
            if (!found || distance < 0.3f)
            {
                speed = 0f;
                return;
            }

            float wanted = Mathf.Min(TopSpeed, Mathf.Abs(leader.speed) + distance * 0.8f);
            speed = Mathf.MoveTowards(speed, Mathf.Max(wanted, 3f), 16f * delta);
            float step = Mathf.Min(distance, speed * delta);
            float yaw = Mathf.MoveTowardsAngle(transform.eulerAngles.y,
                Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 120f * delta);
            Settle(transform.position + to / distance * step, yaw, delta);
            rig.SpinWheels(step);
            sirenOn = leader.sirenOn;
        }

        private void UpdateAudio()
        {
            bool running = Occupied || speed > 1f;
            if (engine != null)
            {
                if (running && !engine.isPlaying) engine.Play();
                else if (!running && engine.isPlaying) engine.Stop();
                engine.pitch = 0.75f + Rpm01 * 0.9f;
            }

            if (siren == null) return;
            bool wail = sirenOn && isLead;
            if (wail && !siren.isPlaying) siren.Play();
            else if (!wail && siren.isPlaying) siren.Stop();
        }

        private static void ReadKeyboard()
        {
#if ENABLE_LEGACY_INPUT_MANAGER && (UNITY_EDITOR || UNITY_STANDALONE)
            VehicleInput.Steer = (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f);
            VehicleInput.Gas = Input.GetKey(KeyCode.W);
            VehicleInput.Brake = Input.GetKey(KeyCode.S);
            VehicleInput.Handbrake = Input.GetKey(KeyCode.Space);
            if (Input.GetKeyDown(KeyCode.E)) VehicleInput.PressExit();
            if (Input.GetKeyDown(KeyCode.Q)) VehicleInput.PressSiren();
#endif
        }
    }
}
