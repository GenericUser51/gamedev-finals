using System.Collections.Generic;
using StarterAssets;
using Unity.Cinemachine;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RisingTide.Multiplayer
{
    /// <summary>
    /// Ownership gate and camera/spawn binder for a networked Rising Tide player.
    /// Keeps full parkour movement, input, and true-first-person view active only on the owning client,
    /// while turning remote players into visible third-person proxies driven by NetworkTransform and
    /// <see cref="NetworkPlayerBodySync"/>.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NetworkObject))]
    public class NetworkPlayer : NetworkBehaviour
    {
        public static NetworkPlayer LocalPlayer { get; private set; }

        [Tooltip("Tag applied to the owning local player; remote proxies are untagged so FindWithTag('Player') stays local.")]
        [SerializeField] string localPlayerTag = "Player";

        FirstPersonController fpc;
        CharacterController characterController;
        StarterAssetsInputs inputs;
        PlayerBodyAnimator bodyAnimator;
        readonly List<Behaviour> ownerOnlyBehaviours = new List<Behaviour>();

        void Awake()
        {
            fpc = GetComponent<FirstPersonController>();
            characterController = GetComponent<CharacterController>();
            inputs = GetComponent<StarterAssetsInputs>();
            bodyAnimator = GetComponent<PlayerBodyAnimator>();

            CollectOwnerOnlyBehaviour<FirstPersonController>();
            CollectOwnerOnlyBehaviour<FirstPersonMomentum>();
            CollectOwnerOnlyBehaviour<FirstPersonWallRun>();
            CollectOwnerOnlyBehaviour<FirstPersonCrouchSlide>();
            CollectOwnerOnlyBehaviour<FirstPersonMantle>();
            CollectOwnerOnlyBehaviour<FirstPersonGrab>();
            CollectOwnerOnlyBehaviour<FirstPersonCameraTilt>();
            CollectOwnerOnlyBehaviour<FirstPersonSprintFov>();
            CollectOwnerOnlyBehaviour<FirstPersonCameraBob>();
            CollectOwnerOnlyBehaviour<StarterAssetsInputs>();
            CollectOwnerOnlyBehaviour<PlayerInput>();
            CollectOwnerOnlyBehaviour<BasicRigidBodyPush>();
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
                if (!gameplayActive)
                {
                    inputs.move = Vector2.zero;
                    inputs.look = Vector2.zero;
                    inputs.jump = false;
                    inputs.sprint = false;
                }
            }

            Cursor.lockState = gameplayActive ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !gameplayActive;
        }

        public void TeleportLocal(Vector3 position, Quaternion rotation)
        {
            if (!IsOwner) return;

            if (fpc != null)
            {
                fpc.SetVerticalVelocity(0f);
                fpc.OverrideHorizontalVelocity = Vector3.zero;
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

            // Keep CharacterController enabled only on the owner so remote proxies don't push or snag locally.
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
            if (fpc == null || fpc.CinemachineCameraTarget == null) return;
            Transform followTarget = fpc.CinemachineCameraTarget.transform;

            var vcam = FindAnyObjectByType<CinemachineVirtualCameraBase>(FindObjectsInactive.Exclude);
            if (vcam != null)
            {
                vcam.Follow = followTarget;
                vcam.OnTargetObjectWarped(followTarget, followTarget.position - vcam.transform.position);
            }
        }
    }
}
