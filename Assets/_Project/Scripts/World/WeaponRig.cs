using UnityEngine;

namespace Joak.World
{
    /// <summary>Silah modelinin el, namlu ve şarjör bağlantı noktaları.</summary>
    public sealed class WeaponRig : MonoBehaviour
    {
        public Transform muzzle;
        public Transform ejectionPort;
        public Transform grip;
        public Transform foregrip;
        public Transform magazine;
        public Transform sight;
        public bool isSidearm;

        private Vector3 magazineHome;
        private bool homeStored;

        /// <summary>0..1 şarjör değişimi: şarjör iner, yenisi takılır.</summary>
        public void AnimateReload(float progress)
        {
            if (magazine == null) return;
            if (!homeStored)
            {
                magazineHome = magazine.localPosition;
                homeStored = true;
            }

            float drop = progress <= 0f ? 0f : Mathf.Sin(Mathf.Clamp01((progress - 0.15f) / 0.6f) * Mathf.PI);
            magazine.localPosition = magazineHome + Vector3.down * (drop * 0.22f);
        }
    }
}
