using UnityEngine;

namespace Joak.Vehicles
{
    /// <summary>Lider aracın arkasından gelen konvoy aracı.</summary>
    [RequireComponent(typeof(EjderYalcinController))]
    public sealed class ConvoyFollowerAI : MonoBehaviour
    {
        public EjderYalcinController leader;
        [Min(6f)] public float gap = 16f;

        private EjderYalcinController self;

        private void Awake() => self = GetComponent<EjderYalcinController>();

        private void Update()
        {
            if (leader == null || Time.deltaTime <= 0f || leader.Travelled < gap) return;
            self.Follow(leader, gap, Time.deltaTime);
        }
    }
}
