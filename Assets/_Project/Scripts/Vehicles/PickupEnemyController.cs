using Joak.AI;
using Joak.World;
using UnityEngine;

namespace Joak.Vehicles
{
    /// <summary>Pusucuların pikabı; kasasında siperlenen atıcılar taşır.</summary>
    public sealed class PickupEnemyController : MonoBehaviour
    {
        public static PickupEnemyController Create(Transform parent, Vector3 position, float yaw, Color paint)
        {
            VehicleRig vehicle = ProceduralVehicleBuilder.Pickup(parent, paint);
            vehicle.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            return vehicle.gameObject.AddComponent<PickupEnemyController>();
        }

        /// <summary>Kasaya iki atıcı yerleştirir.</summary>
        public EnemyAI[] Crew(string group)
        {
            var crew = new EnemyAI[2];
            for (int i = 0; i < crew.Length; i++)
            {
                Vector3 position = transform.TransformPoint(new Vector3(i == 0 ? -0.45f : 0.45f, 1.07f, -1.6f - i * 0.4f));
                crew[i] = NpcFactory.Enemy(position, Quaternion.Euler(0f, transform.eulerAngles.y + 180f, 0f),
                    EnemyRole.BedShooter, group);
            }

            return crew;
        }
    }
}
