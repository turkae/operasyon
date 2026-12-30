using Joak.Vehicles;
using UnityEngine;
using UnityEngine.UI;

namespace Joak.UI
{
    /// <summary>Sürüş kontrolleri ve yuvarlak hız / devir göstergesi.</summary>
    public sealed class SpeedometerUI : MonoBehaviour
    {
        private Text speed, gear;
        private Image rpm;
        private HudButton left, right, gas, brake, handbrake, siren, exit;

        public void Build(RectTransform root, System.Action<RectTransform, string> movable)
        {
            RectTransform steer = UIKit.Node("Steering", root, Vector2.zero, new Vector2(60f, 60f), new Vector2(380f, 180f));
            left = UIKit.RoundButton(steer, Icon.Left, Vector2.zero, Vector2.zero, 170f);
            right = UIKit.RoundButton(steer, Icon.Right, Vector2.zero, new Vector2(200f, 0f), 170f);
            movable(steer, "drive.steer");

            RectTransform pedals = UIKit.Node("Pedals", root, Vector2.right, new Vector2(-50f, 50f), new Vector2(380f, 360f));
            gas = UIKit.RoundButton(pedals, Icon.Up, Vector2.right, Vector2.zero, 190f);
            brake = UIKit.RoundButton(pedals, Icon.Down, Vector2.right, new Vector2(-215f, 0f), 150f);
            handbrake = UIKit.RoundButton(pedals, Icon.Handbrake, Vector2.right, new Vector2(-10f, 215f), 130f);
            movable(pedals, "drive.pedals");

            RectTransform extra = UIKit.Node("DriveExtra", root, Vector2.right, new Vector2(-60f, 450f), new Vector2(260f, 120f));
            siren = UIKit.RoundButton(extra, Icon.Siren, Vector2.right, Vector2.zero, 110f, VehicleInput.PressSiren);
            exit = UIKit.RoundButton(extra, Icon.Exit, Vector2.right, new Vector2(-135f, 0f), 110f, VehicleInput.PressExit);
            siren.SetAccent(UIKit.Amber);
            movable(extra, "drive.extra");

            RectTransform gauge = UIKit.Node("Gauge", root, new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(260f, 260f));
            UIKit.Image(gauge, Icon.Disc, UIKit.Glass);
            UIKit.Image(UIKit.Stretch("Ring", gauge), Icon.Ring, new Color(1f, 1f, 1f, 0.3f));
            rpm = UIKit.Image(UIKit.Stretch("Rpm", gauge), Icon.Ring, UIKit.Amber);
            rpm.type = Image.Type.Filled;
            rpm.fillMethod = Image.FillMethod.Radial360;
            rpm.fillOrigin = (int)Image.Origin360.Bottom;
            speed = UIKit.Label(gauge, "0", 76, new Vector2(0.5f, 0.5f), new Vector2(0f, 14f), new Vector2(220f, 90f));
            UIKit.Label(gauge, "km/sa", 22, new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(160f, 30f));
            gear = UIKit.Label(gauge, "1", 34, new Vector2(0.5f, 0.5f), new Vector2(0f, -82f), new Vector2(120f, 40f),
                TextAnchor.MiddleCenter, UIKit.Amber);
            movable(gauge, "drive.gauge");
        }

        public void Refresh(EjderYalcinController vehicle)
        {
            // Klavye yoksa giriş düğmelerden okunur.
            if (Application.isMobilePlatform || left.Held || right.Held || gas.Held || brake.Held || handbrake.Held)
            {
                VehicleInput.Steer = (right.Held ? 1f : 0f) - (left.Held ? 1f : 0f);
                VehicleInput.Gas = gas.Held;
                VehicleInput.Brake = brake.Held;
                VehicleInput.Handbrake = handbrake.Held;
            }

            speed.text = Mathf.RoundToInt(vehicle.SpeedKmh).ToString();
            gear.text = vehicle.Gear < 0 ? "G" : vehicle.Gear.ToString();
            rpm.fillAmount = vehicle.Rpm01 * 0.85f;
        }
    }
}
