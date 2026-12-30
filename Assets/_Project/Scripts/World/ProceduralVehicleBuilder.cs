using System.Collections.Generic;
using Joak.Core;
using Joak.Weapons;
using UnityEngine;

namespace Joak.World
{
    /// <summary>Kodla üretilen araç ve hareketli parçaları.</summary>
    public sealed class VehicleRig : MonoBehaviour
    {
        public readonly List<Transform> wheels = new List<Transform>();
        public readonly List<Renderer> beacons = new List<Renderer>();
        public Transform mainRotor, tailRotor, rotorDisc;
        public float wheelRadius = 0.55f;

        public void SpinWheels(float metres)
        {
            float degrees = metres / (2f * Mathf.PI * wheelRadius) * 360f;
            foreach (Transform wheel in wheels) wheel.Rotate(degrees, 0f, 0f, Space.Self);
        }

        /// <summary>Tepe lambaları sırayla yanıp söner; kapalıyken sönük kalır.</summary>
        public void Flash(bool active)
        {
            int phase = (int)(Time.time * 6f);
            for (int i = 0; i < beacons.Count; i++)
                if (beacons[i] != null) beacons[i].enabled = !active || (phase + i) % 2 == 0;
        }
    }

    public static class ProceduralVehicleBuilder
    {
        private static Material Glass => MapKit.Paint(0.12f, 0.17f, 0.22f, 0.85f);
        private static Material Rubber => MapKit.Paint(0.05f, 0.05f, 0.05f);
        private static Material White => MapKit.Paint(0.92f, 0.92f, 0.9f, 0.3f);

        private static VehicleRig Root(string name, Transform parent)
        {
            var root = new GameObject(name) { tag = "Vehicle" };
            root.transform.SetParent(parent, false);
            int layer = LayerMask.NameToLayer("Vehicle");
            if (layer >= 0) root.layer = layer;
            return root.AddComponent<VehicleRig>();
        }

        /// <summary>Hazır gövdeyi yerleştirir; model yoksa false döner ve kodla kurulan gövde kullanılır.</summary>
        private static bool Body(VehicleRig rig, string model, Color? tint = null)
        {
            GameObject body = ArtLibrary.Place(model + "_Body", rig.transform, 0.16f, 0.006f);
            if (body == null) return false;
            if (tint.HasValue) Tint(body, model, tint.Value);
            return true;
        }

        private static void Tint(GameObject target, string model, Color tint)
        {
            Material source = ArtLibrary.Surface(model);
            if (source == null) return;
            var painted = new Material(source) { color = tint };
            foreach (Renderer part in target.GetComponentsInChildren<Renderer>()) part.sharedMaterial = painted;
        }

        private static void Wheels(VehicleRig rig, string model, float halfTrack, float front, float rear, float radius)
        {
            rig.wheelRadius = radius;
            foreach (float z in new[] { front, rear })
            foreach (float x in new[] { -halfTrack, halfTrack })
            {
                GameObject ready = ArtLibrary.Place(model + "_Wheel", rig.transform, 0.07f, 0.006f);
                if (ready != null)
                {
                    ready.transform.localPosition = new Vector3(x, radius, z);
                    rig.wheels.Add(ready.transform);
                    continue;
                }

                var builder = new ProceduralMeshBuilder();
                builder.Tube(Rubber, Vector3.left * 0.22f, Vector3.right * 0.22f, radius, radius, 14);
                builder.Tube(MapKit.Paint(0.3f, 0.31f, 0.3f, 0.45f), Vector3.left * 0.24f, Vector3.right * 0.24f,
                    radius * 0.52f, radius * 0.52f, 10);
                builder.Box(Rubber, Vector3.zero, new Vector3(0.5f, radius * 0.95f, 0.1f));
                GameObject wheel = MapKit.MeshObject("Wheel", builder, rig.transform);
                wheel.transform.localPosition = new Vector3(x, radius, z);
                rig.wheels.Add(wheel.transform);
            }
        }

        private static void LightBar(VehicleRig rig, string model, Vector3 position, float width)
        {
            for (int i = 0; i < 2; i++)
            {
                Vector3 at = position + Vector3.right * (i == 0 ? -width * 0.25f : width * 0.25f);
                GameObject ready = ArtLibrary.Place(model + (i == 0 ? "_BeaconRed" : "_BeaconBlue"), rig.transform);
                if (ready != null)
                {
                    ready.transform.localPosition = at;
                    rig.beacons.Add(ready.GetComponentInChildren<Renderer>());
                    continue;
                }

                var builder = new ProceduralMeshBuilder();
                Material lens = i == 0 ? MapKit.Paint(0.9f, 0.05f, 0.04f, 0.8f) : MapKit.Paint(0.05f, 0.2f, 0.95f, 0.8f);
                builder.Box(lens, Vector3.zero, new Vector3(width * 0.45f, 0.16f, 0.32f));
                GameObject lamp = MapKit.MeshObject("Beacon", builder, rig.transform);
                lamp.transform.localPosition = at;
                rig.beacons.Add(lamp.GetComponent<Renderer>());
            }
        }

        private static void Sides(ProceduralMeshBuilder body, Material material, string text, float halfWidth,
            float y, float z, float width)
        {
            BlockLettering.Add(body, material, text, new Vector3(halfWidth, y, z), Quaternion.Euler(0f, -90f, 0f), width);
            BlockLettering.Add(body, material, text, new Vector3(-halfWidth, y, z), Quaternion.Euler(0f, 90f, 0f), width);
        }

        /// <summary>Zeytin yeşili 4x4 zırhlı personel taşıyıcı.</summary>
        public static VehicleRig Armored(Transform parent)
        {
            VehicleRig rig = Root("ArmoredCarrier", parent);
            if (!Body(rig, "Armored")) ArmoredShape(rig);

            Wheels(rig, "Armored", 1.22f, 2.0f, -1.75f, 0.62f);
            LightBar(rig, "Armored", new Vector3(0f, 2.66f, 0.55f), 1.4f);
            MapKit.Collide(rig.gameObject, new Vector3(0f, 1.6f, 0.15f), new Vector3(2.6f, 2.1f, 5.9f), SurfaceKind.Metal, "Vehicle");
            return rig;
        }

        /// <summary>Mavi asayiş devriye aracı.</summary>
        public static VehicleRig PatrolVan(Transform parent)
        {
            VehicleRig rig = Root("PatrolVan", parent);
            if (!Body(rig, "PatrolVan")) PatrolVanShape(rig);

            Wheels(rig, "PatrolVan", 0.8f, 1.25f, -1.55f, 0.36f);
            LightBar(rig, "PatrolVan", new Vector3(0f, 2.1f, -0.1f), 1.2f);
            MapKit.Collide(rig.gameObject, new Vector3(0f, 1.15f, -0.2f), new Vector3(1.9f, 1.6f, 4.2f), SurfaceKind.Metal, "Vehicle");
            return rig;
        }

        /// <summary>Yükseltilmiş, açık kasalı pikap.</summary>
        public static VehicleRig Pickup(Transform parent, Color paint)
        {
            VehicleRig rig = Root("Pickup", parent);
            if (!Body(rig, "Pickup", paint)) PickupShape(rig, paint);

            Wheels(rig, "Pickup", 0.9f, 1.55f, -1.65f, 0.55f);

            MapKit.Collide(rig.gameObject, new Vector3(0f, 1.45f, 0.75f), new Vector3(2.05f, 1.1f, 3.1f), SurfaceKind.Metal, "Vehicle");
            MapKit.Collide(rig.gameObject, new Vector3(0f, 0.9f, -1.65f), new Vector3(2.05f, 0.3f, 2f), SurfaceKind.Metal, "Vehicle");
            return rig;
        }

        /// <summary>Koyu gri, sarı şeritli genel maksat helikopteri.</summary>
        public static VehicleRig Helicopter(Transform parent, Material blur)
        {
            VehicleRig rig = Root("Helicopter", parent);
            if (Body(rig, "Helicopter"))
            {
                rig.mainRotor = ArtLibrary.Place("Helicopter_MainRotor", rig.transform).transform;
                rig.tailRotor = ArtLibrary.Place("Helicopter_TailRotor", rig.transform).transform;
            }
            else
            {
                HelicopterShape(rig);
            }

            rig.mainRotor.localPosition = new Vector3(0f, 3.5f, -0.4f);
            rig.tailRotor.localPosition = new Vector3(0.28f, 3.2f, -7.8f);

            if (blur != null)
            {
                GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Quad);
                disc.name = "RotorDisc";
                disc.GetComponent<Collider>().enabled = false;
                Object.Destroy(disc.GetComponent<Collider>());
                disc.transform.SetParent(rig.transform, false);
                disc.transform.localPosition = new Vector3(0f, 3.52f, -0.4f);
                disc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                disc.transform.localScale = new Vector3(13f, 13f, 1f);
                disc.GetComponent<MeshRenderer>().sharedMaterial = blur;
                disc.SetActive(false);
                rig.rotorDisc = disc.transform;
            }

            MapKit.Collide(rig.gameObject, new Vector3(0f, 1.8f, 0.2f), new Vector3(2.4f, 2f, 6f), SurfaceKind.Metal, "Vehicle");
            return rig;
        }

        // ---------------------------------------------------------------- Modeli olmayan kurulum için şekiller

        private static void ArmoredShape(VehicleRig rig)
        {
            Material olive = MapKit.Paint(0.25f, 0.28f, 0.16f, 0.3f);
            Material dark = MapKit.Paint(0.15f, 0.17f, 0.1f, 0.2f);
            var body = new ProceduralMeshBuilder();

            body.Box(olive, new Vector3(0f, 1.45f, -0.45f), new Vector3(2.5f, 1.35f, 4.3f));
            body.Box(olive, new Vector3(0f, 2.33f, -0.6f), new Vector3(2.3f, 0.45f, 3.7f));
            body.Box(olive, new Vector3(0f, 2.05f, 1.5f), new Vector3(2.3f, 0.75f, 0.6f), Quaternion.Euler(-38f, 0f, 0f));
            body.Box(olive, new Vector3(0f, 1.32f, 2.35f), new Vector3(2.35f, 0.95f, 1.4f));
            body.Box(dark, new Vector3(0f, 0.92f, 3.1f), new Vector3(2.5f, 0.4f, 0.25f));
            body.Box(dark, new Vector3(0f, 0.92f, -2.75f), new Vector3(2.5f, 0.4f, 0.25f));
            body.Box(Glass, new Vector3(0f, 2.12f, 1.73f), new Vector3(1.9f, 0.5f, 0.06f), Quaternion.Euler(-38f, 0f, 0f));
            foreach (float x in new[] { -1.26f, 1.26f })
            {
                body.Box(Glass, new Vector3(x, 1.85f, 0.95f), new Vector3(0.05f, 0.45f, 0.9f));
                body.Box(Glass, new Vector3(x, 1.85f, -0.3f), new Vector3(0.05f, 0.4f, 0.6f));
                body.Box(Glass, new Vector3(x, 1.85f, -1.4f), new Vector3(0.05f, 0.4f, 0.6f));
                body.Box(dark, new Vector3(x * 1.04f, 0.7f, -0.2f), new Vector3(0.35f, 0.12f, 2.4f));
                body.Box(White, new Vector3(x * 0.62f, 1.45f, 3.06f), new Vector3(0.3f, 0.2f, 0.06f));
            }

            body.Tube(dark, new Vector3(0f, 2.55f, -0.9f), new Vector3(0f, 2.85f, -0.9f), 0.55f, 0.5f, 10);
            body.Tube(dark, new Vector3(0f, 2.75f, -0.55f), new Vector3(0f, 2.75f, 0.5f), 0.06f, 0.05f, 8);
            Sides(body, White, "JANDARMA", 1.28f, 1.35f, -0.55f, 2.6f);
            Sides(body, White, "156", 1.28f, 1.35f, 1.6f, 0.6f);
            BlockLettering.Add(body, White, "JANDARMA", new Vector3(0f, 1.5f, -2.63f), Quaternion.identity, 1.8f);
            MapKit.MeshObject("Body", body, rig.transform);
        }

        private static void PatrolVanShape(VehicleRig rig)
        {
            Material blue = MapKit.Paint(0.04f, 0.16f, 0.45f, 0.55f);
            Material red = MapKit.Paint(0.8f, 0.05f, 0.04f, 0.4f);
            var body = new ProceduralMeshBuilder();
            body.Box(blue, new Vector3(0f, 1.0f, -0.2f), new Vector3(1.85f, 0.85f, 4.1f));
            body.Box(blue, new Vector3(0f, 1.68f, -0.6f), new Vector3(1.78f, 0.55f, 2.9f));
            body.Box(White, new Vector3(0f, 1.99f, -0.6f), new Vector3(1.8f, 0.08f, 2.9f));
            body.Box(Glass, new Vector3(0f, 1.66f, 1.0f), new Vector3(1.66f, 0.6f, 0.06f), Quaternion.Euler(-40f, 0f, 0f));
            body.Box(Glass, new Vector3(0f, 1.7f, -2.07f), new Vector3(1.5f, 0.4f, 0.05f));
            foreach (float x in new[] { -0.9f, 0.9f })
            {
                body.Box(Glass, new Vector3(x, 1.7f, 0.25f), new Vector3(0.04f, 0.38f, 0.9f));
                body.Box(Glass, new Vector3(x, 1.7f, -0.9f), new Vector3(0.04f, 0.38f, 1.1f));
                body.Box(red, new Vector3(x * 1.035f, 1.18f, -0.2f), new Vector3(0.02f, 0.18f, 4.0f));
                body.Box(White, new Vector3(x * 0.6f, 1.05f, 1.86f), new Vector3(0.3f, 0.18f, 0.05f));
            }

            Sides(body, White, "JANDARMA", 0.955f, 0.93f, -0.5f, 2.1f);
            Sides(body, White, "112 ACİL", 0.955f, 0.68f, -0.5f, 1.1f);
            BlockLettering.Add(body, White, "JANDARMA", new Vector3(0f, 1.15f, -2.27f), Quaternion.identity, 1.3f);
            MapKit.MeshObject("Body", body, rig.transform);
        }

        private static void PickupShape(VehicleRig rig, Color paint)
        {
            Material body = SurfaceMaterials.Get(paint, 0.4f);
            var mesh = new ProceduralMeshBuilder();
            mesh.Box(body, new Vector3(0f, 1.2f, 1.55f), new Vector3(2f, 0.6f, 1.6f));
            mesh.Box(body, new Vector3(0f, 1.45f, 0.05f), new Vector3(2f, 1.1f, 1.5f));
            mesh.Box(Glass, new Vector3(0f, 1.82f, 0.82f), new Vector3(1.8f, 0.42f, 0.04f));
            mesh.Box(body, new Vector3(0f, 0.98f, -1.65f), new Vector3(2f, 0.16f, 2f));
            foreach (float x in new[] { -0.96f, 0.96f })
            {
                mesh.Box(body, new Vector3(x, 1.3f, -1.65f), new Vector3(0.1f, 0.5f, 2f));
                mesh.Box(Glass, new Vector3(x * 1.05f, 1.7f, 0.1f), new Vector3(0.03f, 0.4f, 1.1f));
            }

            mesh.Box(body, new Vector3(0f, 1.3f, -2.62f), new Vector3(2f, 0.5f, 0.1f));
            mesh.Box(Rubber, new Vector3(0f, 0.85f, 2.42f), new Vector3(2.05f, 0.25f, 0.15f));
            MapKit.MeshObject("Body", mesh, rig.transform);
        }

        private static void HelicopterShape(VehicleRig rig)
        {
            Material grey = MapKit.Paint(0.2f, 0.22f, 0.24f, 0.35f);
            Material yellow = MapKit.Paint(0.92f, 0.72f, 0.05f, 0.4f);
            var body = new ProceduralMeshBuilder();
            body.Box(grey, new Vector3(0f, 1.75f, -0.3f), new Vector3(2.4f, 1.8f, 4.6f));
            body.Ellipsoid(grey, new Vector3(0f, 1.65f, 2.2f), new Vector3(1.18f, 0.95f, 1.8f), 12, 8);
            body.Ellipsoid(Glass, new Vector3(0f, 1.95f, 2.9f), new Vector3(0.95f, 0.62f, 1.05f), 12, 8);
            body.Box(grey, new Vector3(0f, 2.85f, -0.6f), new Vector3(1.6f, 0.55f, 2.8f));
            body.Tube(grey, new Vector3(0f, 2.2f, -2.4f), new Vector3(0f, 2.55f, -7.6f), 0.65f, 0.22f, 10);
            body.Box(grey, new Vector3(0f, 3.3f, -7.7f), new Vector3(0.14f, 1.7f, 0.8f), Quaternion.Euler(-28f, 0f, 0f));
            body.Box(grey, new Vector3(0f, 2.5f, -7.0f), new Vector3(2.6f, 0.08f, 0.6f));
            foreach (float x in new[] { -1.22f, 1.22f })
            {
                body.Box(yellow, new Vector3(x, 1.3f, -0.3f), new Vector3(0.02f, 0.2f, 4.5f));
                body.Box(Glass, new Vector3(x, 2.1f, 1.2f), new Vector3(0.03f, 0.5f, 0.8f));
                body.Box(Rubber, new Vector3(x, 2.0f, -0.5f), new Vector3(0.03f, 1.1f, 1.7f)); // açık yan kapı
                body.Box(grey, new Vector3(x * 0.95f, 0.65f, 0.9f), new Vector3(0.1f, 0.55f, 0.1f));
                body.Tube(Rubber, new Vector3(x * 0.87f, 0.35f, 0.9f), new Vector3(x * 1.05f, 0.35f, 0.9f), 0.35f, 0.35f, 10);
            }

            body.Tube(Rubber, new Vector3(-0.1f, 0.3f, -6.6f), new Vector3(0.1f, 0.3f, -6.6f), 0.3f, 0.3f, 10);
            body.Box(grey, new Vector3(0f, 1.1f, -6.6f), new Vector3(0.1f, 1.6f, 0.1f));
            Sides(body, White, "JANDARMA", 1.23f, 1.65f, -1.6f, 1.8f);
            MapKit.MeshObject("Body", body, rig.transform);

            var rotor = new ProceduralMeshBuilder();
            rotor.Box(Rubber, Vector3.zero, new Vector3(13f, 0.05f, 0.36f));
            rotor.Box(Rubber, Vector3.zero, new Vector3(0.36f, 0.05f, 13f));
            rotor.Tube(grey, Vector3.down * 0.35f, Vector3.up * 0.1f, 0.2f, 0.16f, 8);
            rig.mainRotor = MapKit.MeshObject("MainRotor", rotor, rig.transform).transform;

            var tail = new ProceduralMeshBuilder();
            tail.Box(Rubber, Vector3.zero, new Vector3(0.05f, 2.4f, 0.18f));
            tail.Box(Rubber, Vector3.zero, new Vector3(0.05f, 0.18f, 2.4f));
            rig.tailRotor = MapKit.MeshObject("TailRotor", tail, rig.transform).transform;
        }
    }
}
