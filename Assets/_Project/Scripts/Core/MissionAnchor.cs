using System.Collections.Generic;
using UnityEngine;

namespace Joak.Core
{
    public enum AnchorId
    {
        BaseParking,
        BaseExit,
        HighwayStraight,
        FogApproach,
        AmbushCurve,
        PatrolVan,
        LandingZone,
        RidgeLine,
        DepotYard,
        DepotInterior
    }

    /// <summary>
    /// Haritadaki görev noktası. Görev bu noktanın sinyalini bekliyorsa ve
    /// oyuncu (ya da sürdüğü araç) yarıçapa girerse sinyali bildirir.
    /// </summary>
    public sealed class MissionAnchor : MonoBehaviour
    {
        private static readonly Dictionary<AnchorId, MissionAnchor> registry = new Dictionary<AnchorId, MissionAnchor>();

        /// <summary>Oyuncu kontrolcüsü ve araç kontrolcüsü burayı günceller.</summary>
        public static Transform PlayerFocus { get; set; }

        public AnchorId id;
        [Min(0.5f)] public float radius = 10f;
        [Tooltip("None ise yalnızca konum referansıdır.")]
        public MissionSignal arrivalSignal = MissionSignal.None;

        public static bool TryGet(AnchorId anchorId, out MissionAnchor anchor)
        {
            return registry.TryGetValue(anchorId, out anchor) && anchor != null;
        }

        private void OnEnable()
        {
            registry[id] = this;
        }

        private void OnDisable()
        {
            if (registry.TryGetValue(id, out var anchor) && anchor == this) registry.Remove(id);
        }

        private void Update()
        {
            if (arrivalSignal == MissionSignal.None || PlayerFocus == null) return;

            var director = MissionDirector.Instance;
            if (director == null || !director.IsWaitingFor(arrivalSignal)) return;

            Vector3 offset = PlayerFocus.position - transform.position;
            offset.y = 0f;
            if (offset.sqrMagnitude <= radius * radius) director.Report(arrivalSignal);
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = arrivalSignal == MissionSignal.None ? Color.cyan : Color.yellow;
            Gizmos.DrawWireSphere(transform.position, radius);
        }
    }
}
