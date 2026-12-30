using Joak.Core;
using Joak.Weapons;
using Joak.World;
using UnityEngine;

namespace Joak.Player
{
    /// <summary>Komutanı tüm bileşenleriyle çalışma anında kurar.</summary>
    public sealed class PlayerSpawner : MonoBehaviour
    {
        public PlayerController Player { get; private set; }

        private void Start()
        {
            var root = new GameObject("Player_Commander") { tag = "Player" };
            int layer = LayerMask.NameToLayer("Player");
            if (layer >= 0) root.layer = layer;
            root.SetActive(false);
            root.transform.SetPositionAndRotation(transform.position, transform.rotation);

            var body = root.AddComponent<CharacterController>();
            body.radius = 0.32f;
            body.height = 1.8f;
            body.center = new Vector3(0f, 0.9f, 0f);
            body.stepOffset = 0.35f;
            body.slopeLimit = 50f;

            var health = root.AddComponent<HealthSystem>();
            health.team = Team.Jandarma;
            health.maxHealth = 160f;
            health.armor = 0.6f;
            health.regenerates = true;
            health.isCommander = true;

            Player = root.AddComponent<PlayerController>();
            root.SetActive(true);

            bool mask = GameManager.Instance != null && GameManager.Instance.Settings.commanderMask;
            CharacterRig rig = ProceduralCharacterRigBuilder.Build(CharacterLook.Commander, root.transform, mask);
            Camera main = Camera.main;
            TPSCameraController view = main != null ? main.GetComponent<TPSCameraController>() : null;
            Player.Configure(rig, view);
        }
    }
}
