using Joak.Player;
using Joak.Weapons;
using UnityEngine;
using UnityEngine.UI;

namespace Joak.UI
{
    /// <summary>Sağ altta çerçevesiz mermi sayacı ve beyaz silah silueti.</summary>
    public sealed class WeaponReadoutUI : MonoBehaviour
    {
        private Text ammo, mode;
        private Image silhouette;

        public void Build(RectTransform root)
        {
            ammo = UIKit.Label(root, string.Empty, 52, Vector2.right, new Vector2(0f, 26f), new Vector2(300f, 62f), TextAnchor.LowerRight);
            mode = UIKit.Label(root, string.Empty, 22, Vector2.right, new Vector2(0f, 0f), new Vector2(300f, 28f), TextAnchor.LowerRight);
            silhouette = UIKit.Picture(root, Icon.Rifle, Vector2.right, new Vector2(0f, 80f), new Vector2(190f, 95f), Color.white);
        }

        public void Refresh(WeaponSystem weapons)
        {
            WeaponState state = weapons != null ? weapons.Current : null;
            if (state == null) return;
            ammo.text = $"{state.Magazine} / {state.Reserve}";
            mode.text = state.IsReloading ? "DOLDURULUYOR" : $"{state.Data.displayName}  •  {(state.Mode == FireMode.Auto ? "OTO" : "TEK")}";
            bool pistol = state.Data.id == WeaponId.Pistol || state.Data.id == WeaponId.SuppressedPistol;
            silhouette.sprite = UIKit.Sprite(pistol ? Icon.Pistol : Icon.Rifle);
        }
    }
}
