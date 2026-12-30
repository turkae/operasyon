using UnityEngine;

namespace Joak.AI
{
    public enum SquadGroup { All, Green, Yellow, Support }

    public enum SquadOrder { Follow, HoldAndFire, Assault, MoveToPoint, ToggleVehicle, SecureArea }

    public static class SquadLabels
    {
        public static string Of(SquadGroup group)
        {
            switch (group)
            {
                case SquadGroup.Green: return "Yeşil Tim";
                case SquadGroup.Yellow: return "Sarı Tim";
                case SquadGroup.Support: return "Destek";
                default: return "Tüm Tim";
            }
        }

        public static string Of(SquadOrder order)
        {
            switch (order)
            {
                case SquadOrder.Follow: return "Takip Et";
                case SquadOrder.HoldAndFire: return "Siperden Ateş";
                case SquadOrder.Assault: return "Hedefe Hücum";
                case SquadOrder.MoveToPoint: return "Noktaya İlerle";
                case SquadOrder.ToggleVehicle: return "Araca Bin / İn";
                default: return "Çevre Güvenliği";
            }
        }
    }

    /// <summary>Araç modülünün uygulayacağı sözleşme: timin bindiği araç.</summary>
    public interface ISquadTransport
    {
        int SeatCount { get; }
        bool IsStopped { get; }
        Transform DoorFor(int seat);
        Transform SeatFor(int seat);
        void SetDoorsOpen(bool open);
    }
}
