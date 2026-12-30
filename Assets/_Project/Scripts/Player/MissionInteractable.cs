using Joak.Core;
using UnityEngine;

namespace Joak.Player
{
    /// <summary>Görev sinyali beklerken görünen eylem (araca bin, askeri kurtar, telsiz).</summary>
    public sealed class MissionInteractable : MonoBehaviour, IInteractable
    {
        public string prompt = "Etkileşim";
        public MissionSignal signal;
        public float range = 2.5f;

        public string Prompt => prompt;
        public Vector3 Position => transform.position;
        public float Range => range;

        private void OnEnable() => Interactables.Register(this);

        private void OnDisable() => Interactables.Unregister(this);

        public bool CanInteract(InteractionController actor) =>
            MissionDirector.Instance != null && MissionDirector.Instance.IsWaitingFor(signal);

        public void Interact(InteractionController actor) => MissionDirector.Instance.Report(signal);
    }
}
