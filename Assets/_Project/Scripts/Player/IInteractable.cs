using System.Collections.Generic;
using UnityEngine;

namespace Joak.Player
{
    public interface IInteractable
    {
        string Prompt { get; }
        Vector3 Position { get; }
        float Range { get; }
        bool CanInteract(InteractionController actor);
        void Interact(InteractionController actor);
    }

    public static class Interactables
    {
        private static readonly List<IInteractable> items = new List<IInteractable>();
        public static IReadOnlyList<IInteractable> All => items;

        public static void Register(IInteractable item)
        {
            if (item != null && !items.Contains(item)) items.Add(item);
        }

        public static void Unregister(IInteractable item) => items.Remove(item);
    }
}
