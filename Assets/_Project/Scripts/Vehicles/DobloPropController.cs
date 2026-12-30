using Joak.World;
using UnityEngine;

namespace Joak.Vehicles
{
    /// <summary>Pusuya düşen mavi devriye aracı: yanıp sönen lambalar ve hasar izleri.</summary>
    public sealed class DobloPropController : MonoBehaviour
    {
        private VehicleRig rig;

        public static DobloPropController Create(Transform parent, Vector3 position, float yaw)
        {
            VehicleRig vehicle = ProceduralVehicleBuilder.PatrolVan(parent);
            vehicle.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            vehicle.gameObject.AddComponent<VehicleDamageDecals>().Scatter(0.97f, 0.75f, 1.35f, 1.7f, 22, 112);
            var controller = vehicle.gameObject.AddComponent<DobloPropController>();
            controller.rig = vehicle;
            return controller;
        }

        private void Update()
        {
            if (rig != null) rig.Flash(true);
        }
    }
}
