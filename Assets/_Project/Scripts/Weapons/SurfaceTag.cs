using UnityEngine;

namespace Joak.Weapons
{
    /// <summary>Kurşun isabetinde iz, toz ve sesi belirleyen yüzey türü.</summary>
    public sealed class SurfaceTag : MonoBehaviour
    {
        public SurfaceKind kind = SurfaceKind.Ground;
    }
}
