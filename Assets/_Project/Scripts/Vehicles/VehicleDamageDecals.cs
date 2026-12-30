using Joak.World;
using UnityEngine;

namespace Joak.Vehicles
{
    /// <summary>Pusuda vurulan aracın yanlarındaki mermi delikleri.</summary>
    public sealed class VehicleDamageDecals : MonoBehaviour
    {
        public void Scatter(float halfWidth, float minY, float maxY, float halfLength, int count, int seed)
        {
            var random = new System.Random(seed);
            var builder = new ProceduralMeshBuilder();
            Material hole = MapKit.Paint(0.02f, 0.02f, 0.02f);
            Material rim = MapKit.Paint(0.6f, 0.62f, 0.65f, 0.5f);

            for (int i = 0; i < count; i++)
            {
                float side = i % 2 == 0 ? 1f : -1f;
                var at = new Vector3(side * halfWidth, Mathf.Lerp(minY, maxY, (float)random.NextDouble()),
                    Mathf.Lerp(-halfLength, halfLength, (float)random.NextDouble()));
                Vector3 outward = Vector3.right * side;
                builder.Tube(rim, at, at + outward * 0.006f, 0.038f, 0.038f, 7);
                builder.Tube(hole, at, at + outward * 0.01f, 0.022f, 0.022f, 7);
            }

            MapKit.MeshObject("BulletHoles", builder, transform);
        }
    }
}
