using Joak.Core;
using UnityEngine;

namespace Joak.Player
{
    /// <summary>Yaralının bırakıldığı yer (helikopter kapısı).</summary>
    public sealed class CarryDropZone : MonoBehaviour, IInteractable
    {
        public float range = 3f;
        public Transform[] slots;

        private int used;

        public string Prompt => "Helikoptere yükle";
        public Vector3 Position => transform.position;
        public float Range => range;

        private void OnEnable() => Interactables.Register(this);

        private void OnDisable() => Interactables.Unregister(this);

        public bool CanInteract(InteractionController actor) => actor.Carried != null;

        public void Interact(InteractionController actor)
        {
            Carryable wounded = actor.ReleaseCarried();
            if (wounded == null) return;

            wounded.Delivered = true;
            Transform slot = slots != null && slots.Length > 0 ? slots[used % slots.Length] : transform;
            used++;
            wounded.transform.SetParent(slot, false);
            wounded.transform.localPosition = Vector3.zero;
            wounded.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            if (MissionDirector.Instance != null) MissionDirector.Instance.Report(MissionSignal.WoundedLoaded);
        }
    }
}
