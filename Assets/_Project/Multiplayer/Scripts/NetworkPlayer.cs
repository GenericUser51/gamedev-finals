using System.Collections.Generic;
using Showrunner.Player;
using Unity.Cinemachine;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Showrunner.Multiplayer
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NetworkObject))]
    public class NetworkPlayer : NetworkBehaviour
    {
        public static NetworkPlayer LocalPlayer { get; private set; }

        [SerializeField] string localPlayerTag = "Player";

        PlayerMovement movement;
        CharacterController characterController;
        PlayerInputState inputs;
        PlayerBodyAnimator bodyAnimator;
        readonly List<Behaviour> ownerOnlyBehaviours = new List<Behaviour>();

        void Awake()
        {
            movement = GetComponent<PlayerMovement>();
            characterController = GetComponent<CharacterController>();
            inputs = GetComponent<PlayerInputState>();
            bodyAnimator = GetComponent<PlayerBodyAnimator>();

            CollectOwnerOnlyBehaviour<PlayerMovement>();
            CollectOwnerOnlyBehaviour<PlayerLook>();
            CollectOwnerOnlyBehaviour<PlayerCamera>();
            CollectOwnerOnlyBehaviour<PlayerSpeedFov>();
            CollectOwnerOnlyBehaviour<PlayerArms>();
            CollectOwnerOnlyBehaviour<PlayerInputState>();
            CollectOwnerOnlyBehaviour<PlayerInput>();
        }

        void CollectOwnerOnlyBehaviour<T>() where T : Behaviour
        {
            var component = GetComponent<T>();
            if (component != null) ownerOnlyBehaviours.Add(component);
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();

            if (IsOwner)
            {
                LocalPlayer = this;
                gameObject.tag = localPlayerTag;
                SetOwnerComponentsEnabled(true);
                if (bodyAnimator != null) bodyAnimator.SetRemoteProxy(false);

                MoveToSpawn();
                BindSceneCamera();
                SetInputFocus(!MultiplayerSessionUI.IsMenuOpen);
            }
            else
            {
                gameObject.tag = "Untagged";
                SetOwnerComponentsEnabled(false);
                if (bodyAnimator != null) bodyAnimator.SetRemoteProxy(true);
            }
        }

        public override void OnNetworkDespawn()
        {
            if (LocalPlayer == this) LocalPlayer = null;
            base.OnNetworkDespawn();
        }

        public void SetInputFocus(bool gameplayActive)
        {
            if (!IsOwner) return;
            if (inputs != null)
            {
                inputs.cursorLocked = gameplayActive;
                inputs.cursorInputForLook = gameplayActive;
                inputs.GameplayInputEnabled = gameplayActive;
            }

            Cursor.lockState = gameplayActive ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !gameplayActive;
        }

        public void TeleportLocal(Vector3 position, Quaternion rotation)
        {
            if (!IsOwner) return;

            if (movement != null)
            {
                movement.Teleport(position, rotation);
                return;
            }

            if (characterController != null) characterController.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            if (characterController != null) characterController.enabled = true;
            Physics.SyncTransforms();
        }

        void SetOwnerComponentsEnabled(bool owner)
        {
            foreach (Behaviour b in ownerOnlyBehaviours)
                if (b != null) b.enabled = owner;

            if (characterController != null) characterController.enabled = owner;
        }

        void MoveToSpawn()
        {
            if (MultiplayerSpawnManager.TryGetSpawn(OwnerClientId, out Vector3 pos, out Quaternion rot))
            {
                TeleportLocal(pos, rot);
                return;
            }

            GameObject fallback = GameObject.Find("PlayerStart");
            if (fallback != null) TeleportLocal(fallback.transform.position, fallback.transform.rotation);
        }

        void BindSceneCamera()
        {
            var view = GetComponent<PlayerCamera>();
            if (view == null || view.CameraRoot == null) return;
            Transform followTarget = view.CameraRoot;

            var vcam = FindAnyObjectByType<CinemachineVirtualCameraBase>(FindObjectsInactive.Exclude);
            if (vcam != null)
            {
                vcam.Follow = followTarget;
                vcam.OnTargetObjectWarped(followTarget, followTarget.position - vcam.transform.position);
            }
        }
    }
}
