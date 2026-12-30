using UnityEngine;

namespace Joak.Vehicles
{
    /// <summary>Sürüş girişi; dokunmatik HUD veya klavye doldurur.</summary>
    public static class VehicleInput
    {
        public static float Steer { get; set; }
        public static bool Gas { get; set; }
        public static bool Brake { get; set; }
        public static bool Handbrake { get; set; }
        private static bool exit, siren;

        public static void PressExit() => exit = true;
        public static void PressSiren() => siren = true;

        public static bool ConsumeExit()
        {
            bool value = exit;
            exit = false;
            return value;
        }

        public static bool ConsumeSiren()
        {
            bool value = siren;
            siren = false;
            return value;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset()
        {
            Steer = 0f;
            Gas = Brake = Handbrake = false;
            exit = siren = false;
        }
    }
}
