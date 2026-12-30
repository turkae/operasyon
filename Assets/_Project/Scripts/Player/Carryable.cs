using Joak.Core;
using UnityEngine;

namespace Joak.Player
{
    /// <summary>Tahliye aşamasında omuza alınabilen yaralı.</summary>
    public sealed class Carryable : MonoBehaviour, IInteractable
    {
        public float range = 2.2f;

        public bool Delivered { get; set; }
        public string Prompt => "Yaralıyı taşı";
        public Vector3 Position => transform.position;
        public float Range => range;

        private void OnEnable() => Interactables.Register(this);

        private void OnDisable() => Interactables.Unregister(this);

        public bool CanInteract(InteractionController actor)
        {
            return !Delivered && actor.Carried == null && MissionDirector.Instance != null
                   && MissionDirector.Instance.IsWaitingFor(MissionSignal.WoundedLoaded);
        }

        public void Interact(InteractionController actor) => actor.Carry(this);
    }
}
