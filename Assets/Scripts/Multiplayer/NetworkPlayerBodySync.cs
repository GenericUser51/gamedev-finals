using Unity.Netcode;
using UnityEngine;

namespace RisingTide.Multiplayer
{
    /// <summary>
    /// Replicates <see cref="PlayerBodyAnimator"/> parkour movement state from the owning player to remote proxies
    /// so all clients see running, crouching, sliding, jumping, wall-running, and mantling animations.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerBodyAnimator))]
    public class NetworkPlayerBodySync : NetworkBehaviour
    {
        [Tooltip("Minimum speed delta before sending an animation state update (m/s).")]
        [SerializeField] float speedThreshold = 0.25f;
        [Tooltip("Maximum send rate for continuous animation floats (Hz).")]
        [SerializeField] float maxSendRateHz = 20f;

        readonly NetworkVariable<byte> netMode = new NetworkVariable<byte>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<float> netSpeed = new NetworkVariable<float>(
            0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<float> netVerticalSpeed = new NetworkVariable<float>(
            0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<bool> netBackwards = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<sbyte> netWallSide = new NetworkVariable<sbyte>(
            1, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<float> netMantleProgress = new NetworkVariable<float>(
            0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        PlayerBodyAnimator bodyAnimator;
        float nextSendTime;

        void Awake()
        {
            bodyAnimator = GetComponent<PlayerBodyAnimator>();
        }

        void Update()
        {
            if (!IsSpawned || bodyAnimator == null) return;

            if (IsOwner)
            {
                PushOwnerState();
            }
            else
            {
                bodyAnimator.ApplyRemoteState(
                    netMode.Value,
                    netSpeed.Value,
                    netVerticalSpeed.Value,
                    netBackwards.Value,
                    netWallSide.Value,
                    netMantleProgress.Value);
            }
        }

        void PushOwnerState()
        {
            byte mode = (byte)Mathf.Clamp(bodyAnimator.CurrentMode, 0, 255);
            bool backwards = bodyAnimator.IsMovingBackwards;
            sbyte wallSide = (sbyte)(bodyAnimator.CurrentWallSide >= 0f ? 1 : -1);

            bool discreteChanged = mode != netMode.Value ||
                                   backwards != netBackwards.Value ||
                                   wallSide != netWallSide.Value;

            if (discreteChanged)
            {
                netMode.Value = mode;
                netBackwards.Value = backwards;
                netWallSide.Value = wallSide;
            }

            if (Time.unscaledTime < nextSendTime && !discreteChanged) return;
            nextSendTime = Time.unscaledTime + 1f / Mathf.Max(1f, maxSendRateHz);

            float speed = bodyAnimator.CurrentSpeed;
            float vertical = bodyAnimator.CurrentVerticalSpeed;
            float mantle = bodyAnimator.CurrentMantleProgress;

            if (Mathf.Abs(speed - netSpeed.Value) > speedThreshold || (speed < 0.05f && netSpeed.Value > 0.05f))
                netSpeed.Value = speed;
            if (Mathf.Abs(vertical - netVerticalSpeed.Value) > speedThreshold || (Mathf.Abs(vertical) < 0.05f && Mathf.Abs(netVerticalSpeed.Value) > 0.05f))
                netVerticalSpeed.Value = vertical;
            if (Mathf.Abs(mantle - netMantleProgress.Value) > 0.05f || (mantle <= 0f && netMantleProgress.Value > 0f))
                netMantleProgress.Value = mantle;
        }
    }
}
