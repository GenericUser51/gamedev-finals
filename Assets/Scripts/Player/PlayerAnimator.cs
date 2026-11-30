using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectAscent.Player
{
    [RequireComponent(typeof(Animator))]
    [DefaultExecutionOrder(100)]
    public class PlayerAnimator : MonoBehaviour
    {
        const string NeckBoneName = "Neck";
        const string HeadBoneName = "Head";
        const string UpperBodyMeshName = "RobotUpper_Mesh";

        static readonly int SpeedHash = Animator.StringToHash("Speed");
        static readonly int VerticalSpeedHash = Animator.StringToHash("VerticalSpeed");
        static readonly int IsGroundedHash = Animator.StringToHash("IsGrounded");
        static readonly int IsCrouchingHash = Animator.StringToHash("IsCrouching");
        static readonly int IsSlidingHash = Animator.StringToHash("IsSliding");
        static readonly int IsLedgeHangingHash = Animator.StringToHash("IsLedgeHanging");
        static readonly int IsMantlingHash = Animator.StringToHash("IsMantling");
        static readonly int WallRunSideHash = Animator.StringToHash("WallRunSide");
        static readonly int WallJumpHash = Animator.StringToHash("WallJump");
        static readonly int IsRollingHash = Animator.StringToHash("IsRolling");
        static readonly int IsRecoveringHash = Animator.StringToHash("IsRecovering");

        [SerializeField] PlayerMovement movement;
        [SerializeField] Transform lookCamera;
        [SerializeField] bool isFirstPerson = false;

        Animator animator;
        Transform neck;
        Transform head;
        Vector3 basePosition;
        bool followsMovement;

        void Awake()
        {
            animator = GetComponent<Animator>();
            basePosition = transform.localPosition;
            followsMovement = movement != null && transform.parent == movement.transform;
            neck = FindChildRecursive(transform, NeckBoneName);
            head = FindChildRecursive(transform, HeadBoneName);

            if (isFirstPerson && animator != null)
            {
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }

            SkinnedMeshRenderer[] renderers = GetComponentsInChildren<SkinnedMeshRenderer>();
            for (int i = 0; i < renderers.Length; i++)
            {
                if (isFirstPerson)
                {
                    renderers[i].updateWhenOffscreen = true;
                }

                if (isFirstPerson && renderers[i].name == UpperBodyMeshName)
                {
                    renderers[i].shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                }
                else
                {
                    renderers[i].shadowCastingMode = ShadowCastingMode.On;
                }
            }
        }

        void OnEnable()
        {
            if (movement != null)
            {
                movement.WallJumped += OnWallJumped;
            }
        }

        void OnDisable()
        {
            if (movement != null)
            {
                movement.WallJumped -= OnWallJumped;
            }
        }

        void OnWallJumped()
        {
            if (animator != null && animator.runtimeAnimatorController != null)
            {
                animator.SetTrigger(WallJumpHash);
            }
        }

        void Update()
        {
            if (movement == null)
            {
                return;
            }

            UpdateTuckOffset();

            if (animator == null || animator.runtimeAnimatorController == null)
            {
                return;
            }

            MovementState state = movement.CurrentState;
            animator.SetFloat(SpeedHash, movement.Speed);
            animator.SetFloat(VerticalSpeedHash, movement.VerticalSpeed);
            animator.SetBool(IsGroundedHash, IsGroundedState(state));
            animator.SetBool(IsCrouchingHash, state == MovementState.Crouching);
            animator.SetBool(IsSlidingHash, state == MovementState.Sliding);
            animator.SetBool(IsLedgeHangingHash, state == MovementState.LedgeHanging);
            animator.SetBool(IsMantlingHash, state == MovementState.Mantling);
            animator.SetBool(IsRollingHash, state == MovementState.Rolling);
            animator.SetBool(IsRecoveringHash, state == MovementState.Recovering);
            animator.SetInteger(WallRunSideHash, movement.WallRunSide);

            if (movement.IsGrounded || state == MovementState.Mantling || state == MovementState.LedgeHanging)
            {
                animator.ResetTrigger(WallJumpHash);
            }
        }

        void UpdateTuckOffset()
        {
            if (!followsMovement)
            {
                return;
            }

            float offset = movement.AirTuckHeight;
            if (offset > 0f)
            {
                RaycastHit hit;
                Vector3 origin = movement.transform.position + Vector3.up * 0.05f;
                if (Physics.Raycast(origin, Vector3.down, out hit, offset + 0.05f, movement.EnvironmentMask, QueryTriggerInteraction.Ignore))
                {
                    offset = Mathf.Max(0f, hit.distance - 0.05f);
                }
            }

            transform.localPosition = basePosition + Vector3.down * offset;
        }

        static bool IsGroundedState(MovementState state)
        {
            return state != MovementState.Airborne && state != MovementState.LedgeHanging && state != MovementState.Mantling && state != MovementState.WallRunning;
        }

        void LateUpdate()
        {
            if (lookCamera == null || animator == null || animator.runtimeAnimatorController == null)
            {
                return;
            }

            float pitch = lookCamera.localEulerAngles.x;
            if (pitch > 180f)
            {
                pitch -= 360f;
            }
            pitch = Mathf.Clamp(pitch, -65f, 65f);

            ApplyAdditivePitch(neck, pitch * 0.35f);
            ApplyAdditivePitch(head, pitch * 0.65f);
        }

        void ApplyAdditivePitch(Transform bone, float pitch)
        {
            if (bone == null || bone.parent == null)
            {
                return;
            }
            Quaternion charDelta = Quaternion.Euler(pitch, 0f, 0f);
            Quaternion parentToRoot = Quaternion.Inverse(transform.rotation) * bone.parent.rotation;
            Quaternion localDelta = Quaternion.Inverse(parentToRoot) * charDelta * parentToRoot;
            bone.localRotation = localDelta * bone.localRotation;
        }

        static Transform FindChildRecursive(Transform parent, string targetName)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform child = parent.GetChild(i);
                if (child.name == targetName)
                {
                    return child;
                }
                Transform found = FindChildRecursive(child, targetName);
                if (found != null)
                {
                    return found;
                }
            }
            return null;
        }
    }
}
