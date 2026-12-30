using Joak.Core;
using UnityEngine;

namespace Joak.World
{
    /// <summary>Depo içi: oyuncu içerideyken tavan lambaları yanar.</summary>
    public sealed class WarehouseZone : MonoBehaviour
    {
        private Bounds bounds;
        private Light[] lamps = System.Array.Empty<Light>();

        public void Configure(Vector3 size)
        {
            bounds = new Bounds(transform.position + Vector3.up * size.y * 0.5f, size);
            lamps = new Light[2];
            for (int i = 0; i < lamps.Length; i++)
            {
                var lamp = new GameObject("Lamp").AddComponent<Light>();
                lamp.transform.SetParent(transform, false);
                lamp.transform.localPosition = new Vector3(i == 0 ? -5f : 5f, size.y - 0.8f, 0f);
                lamp.type = LightType.Point;
                lamp.color = new Color(1f, 0.93f, 0.8f);
                lamp.range = 12f;
                lamp.intensity = 6f;
                lamp.enabled = false;
                lamps[i] = lamp;
            }
        }

        public bool PlayerInside => MissionAnchor.PlayerFocus != null
                                    && bounds.Contains(MissionAnchor.PlayerFocus.position + Vector3.up);

        private void Update()
        {
            if (MissionAnchor.PlayerFocus == null) return;
            bool near = bounds.SqrDistance(MissionAnchor.PlayerFocus.position) < 30f * 30f;
            foreach (Light lamp in lamps) lamp.enabled = near;
        }
    }
}
