using UnityEngine;

namespace Joak.Weapons
{
    /// <summary>Silahın kovan atma ağzından boş kovan fırlatır.</summary>
    public sealed class ShellEjection : MonoBehaviour
    {
        public Transform port;

        public void Eject()
        {
            Transform source = port != null ? port : transform;
            Vector3 velocity = source.right * Random.Range(1.6f, 2.6f)
                               + source.up * Random.Range(0.8f, 1.6f)
                               - source.forward * Random.Range(0.1f, 0.6f);
            CombatVfx.EjectShell(source.position, source.rotation, velocity);
        }
    }
}
