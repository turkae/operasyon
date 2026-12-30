using Joak.Core;
using Joak.Player;
using Joak.Weapons;
using Joak.World;
using UnityEngine;

namespace Joak.Vehicles
{
    /// <summary>Telsiz çağrısıyla gelen, iner, yaralıları alıp kalkan tahliye helikopteri.</summary>
    public sealed class BlackHawkEvacController : MonoBehaviour
    {
        private enum State { Waiting, Inbound, Landed, Departing }

        private const float FlightTime = 16f;

        private VehicleRig rig;
        private CarryDropZone dropZone;
        private AudioSource rotor;
        private Vector3 landing;
        private Vector3 approach;
        private State state = State.Waiting;
        private float timer;
        private float rotorSpeed;
        private int loaded;
        private float dustTimer;
        private bool departedReported;
        private bool subscribed;

        public bool IsLanded => state == State.Landed;
        public Vector3 DoorPosition => dropZone != null ? dropZone.transform.position : transform.position;

        public static BlackHawkEvacController Create(Transform parent, Vector3 landingPoint, float yaw)
        {
            AssetBindings bindings = GameManager.Instance != null ? GameManager.Instance.Bindings : null;
            VehicleRig vehicle = ProceduralVehicleBuilder.Helicopter(parent, bindings != null ? bindings.rotorBlurMaterial : null);
            var controller = vehicle.gameObject.AddComponent<BlackHawkEvacController>();
            controller.rig = vehicle;
            controller.landing = landingPoint;
            controller.approach = landingPoint + new Vector3(-190f, 85f, -260f);
            vehicle.transform.SetPositionAndRotation(controller.approach, Quaternion.Euler(0f, yaw, 0f));
            controller.BuildDropZone();
            vehicle.gameObject.SetActive(false);

            if (MissionDirector.Instance != null)
            {
                MissionDirector.Instance.SignalReceived += controller.OnSignal;
                controller.subscribed = true;
            }

            return controller;
        }

        private void BuildDropZone()
        {
            var door = new GameObject("DropZone");
            door.transform.SetParent(transform, false);
            door.transform.localPosition = new Vector3(2f, 0f, -0.5f);
            dropZone = door.AddComponent<CarryDropZone>();
            dropZone.range = 3.2f;
            var slots = new Transform[2];
            for (int i = 0; i < slots.Length; i++)
            {
                slots[i] = new GameObject("Stretcher" + i).transform;
                slots[i].SetParent(transform, false);
                slots[i].localPosition = new Vector3(i == 0 ? 0.45f : -0.45f, 0.95f, 0.45f);
            }

            dropZone.slots = slots;
            dropZone.enabled = false;
        }

        private void OnDestroy()
        {
            if (subscribed && MissionDirector.Instance != null) MissionDirector.Instance.SignalReceived -= OnSignal;
        }

        private void OnSignal(MissionSignal signal)
        {
            if (signal == MissionSignal.RadioCallPressed && state == State.Waiting)
            {
                state = State.Inbound;
                timer = 0f;
                gameObject.SetActive(true);
                if (rotor == null && AudioManager.Instance != null)
                    rotor = AudioManager.Instance.CreateLoop(LoopSound.HelicopterRotor, transform, true, 1f);
                if (rotor != null) rotor.Play();
            }

            if (signal == MissionSignal.WoundedLoaded) loaded++;
        }

        private void Update()
        {
            float delta = Time.deltaTime;
            if (delta <= 0f) return;
            timer += delta;

            rotorSpeed = Mathf.MoveTowards(rotorSpeed, 1500f, delta * 700f);
            rig.mainRotor.Rotate(0f, rotorSpeed * delta, 0f, Space.Self);
            rig.tailRotor.Rotate(rotorSpeed * 1.6f * delta, 0f, 0f, Space.Self);
            if (rig.rotorDisc != null) rig.rotorDisc.gameObject.SetActive(rotorSpeed > 900f);

            switch (state)
            {
                case State.Inbound: Fly(delta); break;
                case State.Landed: Wait(); break;
                case State.Departing: Leave(); break;
            }

            if (state != State.Waiting) Downwash(delta);
        }

        private void Fly(float delta)
        {
            float k = Mathf.Clamp01(timer / FlightTime);
            Vector3 hover = landing + Vector3.up * 14f;
            Vector3 position = k < 0.7f
                ? Vector3.Lerp(approach, hover, Mathf.SmoothStep(0f, 1f, k / 0.7f))
                : Vector3.Lerp(hover, landing, Mathf.SmoothStep(0f, 1f, (k - 0.7f) / 0.3f));
            transform.position = position;
            if (k < 1f) return;

            state = State.Landed;
            timer = 0f;
            dropZone.enabled = true;
            if (HapticsManager.Instance != null) HapticsManager.Instance.Explosion();
            if (MissionDirector.Instance != null) MissionDirector.Instance.Report(MissionSignal.HelicopterLanded);
        }

        private void Wait()
        {
            MissionDirector director = MissionDirector.Instance;
            if (director == null || loaded < 2 || !director.IsWaitingFor(MissionSignal.HelicopterDeparted))
            {
                timer = 0f;
                return;
            }

            if (timer < 3f) return;
            state = State.Departing;
            timer = 0f;
            dropZone.enabled = false;
        }

        private void Leave()
        {
            float climb = Mathf.Min(timer, 4f) / 4f;
            Vector3 position = landing + Vector3.up * (climb * climb * 20f);
            float cruise = Mathf.Max(0f, timer - 4f);
            position += new Vector3(-6f, 2.5f, -14f) * (cruise * cruise * 0.5f);
            transform.position = position;

            if (timer > 9f && !departedReported)
            {
                departedReported = true;
                if (MissionDirector.Instance != null) MissionDirector.Instance.Report(MissionSignal.HelicopterDeparted);
            }

            if (timer > 22f) gameObject.SetActive(false);
        }

        private void Downwash(float delta)
        {
            float height = transform.position.y - landing.y;
            dustTimer -= delta;
            if (height > 18f || dustTimer > 0f) return;
            dustTimer = 0.09f;
            Vector2 ring = Random.insideUnitCircle.normalized * Random.Range(4f, 8f);
            var point = new Vector3(transform.position.x + ring.x, landing.y + 0.1f, transform.position.z + ring.y);
            CombatVfx.Dust(point);
        }
    }
}
