using System;
using Joak.World;
using UnityEngine;

namespace Joak.Player
{
    /// <summary>Bağlama duyarlı eylem düğmesi ve yaralı taşıma.</summary>
    [RequireComponent(typeof(TacticalInput))]
    public sealed class InteractionController : MonoBehaviour
    {
        public event Action<string> PromptChanged;

        private TacticalInput input;
        private IInteractable current;
        private string prompt = string.Empty;

        public Carryable Carried { get; private set; }
        public string Prompt => prompt;

        private void Awake() => input = GetComponent<TacticalInput>();

        /// <summary>HUD'un tek düğmesi: etkileşim varsa onu yapar, yoksa şarjör değiştirir.</summary>
        public void PressContext()
        {
            if (current != null) input.PressInteract();
            else input.PressReload();
        }

        private void Update()
        {
            current = FindBest();
            string next = current != null ? current.Prompt : string.Empty;
            if (next != prompt)
            {
                prompt = next;
                PromptChanged?.Invoke(prompt);
            }

            if (input.ConsumeInteract()) current?.Interact(this);
        }

        private IInteractable FindBest()
        {
            IInteractable best = null;
            float bestDistance = float.MaxValue;
            var all = Interactables.All;
            for (int i = 0; i < all.Count; i++)
            {
                IInteractable item = all[i];
                float distance = Vector3.Distance(transform.position, item.Position);
                if (distance > item.Range || distance >= bestDistance || !item.CanInteract(this)) continue;
                best = item;
                bestDistance = distance;
            }

            return best;
        }

        public void Carry(Carryable wounded)
        {
            if (Carried != null || wounded == null) return;
            Carried = wounded;
            Transform t = wounded.transform;
            t.SetParent(transform, false);
            // Kök ayaklardadır; gövde yatayken ortası omza gelecek kadar kaydırılır.
            t.localPosition = new Vector3(-0.75f, 1.55f, -0.04f);
            var rig = wounded.GetComponentInChildren<CharacterRig>();
            if (rig != null) rig.Lying = false;
            t.localRotation = Quaternion.Euler(0f, 90f, 0f) * Quaternion.Euler(90f, 0f, 0f);
        }

        public Carryable ReleaseCarried()
        {
            Carryable released = Carried;
            Carried = null;
            return released;
        }
    }
}
