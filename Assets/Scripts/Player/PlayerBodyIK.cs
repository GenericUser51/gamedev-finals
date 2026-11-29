using UnityEngine;

namespace ProjectAscent.Player
{
    public class PlayerBodyIK : MonoBehaviour
    {
        const int Left = 0;
        const int Right = 1;
        const float MinFootstepInterval = 0.18f;
        const float FootstepLiftTolerance = 0.08f;

        static readonly string[] UpperLegNames = { "UpperLeg_L", "UpperLeg_R" };
        static readonly string[] LowerLegNames = { "LowerLeg_L", "LowerLeg_R" };
        static readonly string[] FootNames = { "Foot_L", "Foot_R" };
        static readonly string[] UpperArmNames = { "UpperArm_L", "UpperArm_R" };
        static readonly string[] LowerArmNames = { "LowerArm_L", "LowerArm_R" };
        static readonly string[] HandNames = { "Hand_L", "Hand_R" };
        static readonly float[] LedgeProbeHeights = { 0.4f, 0.9f, 1.4f, 1.9f };

        [SerializeField] PlayerMovement movement;
        [SerializeField] LayerMask groundMask = Physics.DefaultRaycastLayers;

        [Header("Feet")]
        [SerializeField, Min(0f)] float footRayHeight = 0.5f;
        [SerializeField, Min(0f)] float footRayDepth = 0.6f;
        [SerializeField, Min(0f)] float maxFootOffset = 0.45f;
        [SerializeField, Min(0f)] float footSmoothing = 18f;
        [SerializeField, Range(0f, 1f)] float runningFootWeight = 0.35f;

        [Header("Landing Dip")]
        [SerializeField, Min(0f)] float landingDipPerSpeed = 0.009f;
        [SerializeField, Min(0f)] float maxLandingDip = 0.14f;
        [SerializeField, Min(0f)] float landingDipRecovery = 7f;

        [Header("Hands")]
        [SerializeField, Min(0f)] float handSpacing = 0.22f;
        [SerializeField, Min(0f)] float handGripSpeed = 30f;
        [SerializeField, Min(0f)] float handReleaseSpeed = 14f;
        [SerializeField, Range(0f, 1f)] float mantleHandRelease = 0.2f;
        [SerializeField, Min(0f)] float maxReachPull = 0.35f;

        [Header("Footsteps")]
        [SerializeField, Min(0f)] float footstepMinSpeed = 0.6f;

        public event System.Action<int, float> Footstep;

        readonly Transform[] upperLegs = new Transform[2];
        readonly Transform[] lowerLegs = new Transform[2];
        readonly Transform[] feet = new Transform[2];
        readonly Transform[] upperArms = new Transform[2];
        readonly Transform[] lowerArms = new Transform[2];
        readonly Transform[] hands = new Transform[2];

        readonly float[] footOffsets = new float[2];
        readonly Vector3[] footNormals = { Vector3.up, Vector3.up };
        readonly float[] footRestHeights = new float[2];
        readonly float[] previousLifts = new float[2];
        readonly float[] previousLiftVelocities = new float[2];
        readonly float[] sinceFootstep = new float[2];

        Transform hips;
        bool hasLegs;
        bool hasArms;
        float footWeight;
        float pelvisOffset;
        float landingDip;
        float landingDipTarget;
        float handWeight;
        bool hasLedge;
        Vector3 ledgePoint;
        Vector3 ledgeIntoWall;
        MovementState previousState;

        void Awake()
        {
            hips = FindChildRecursive(transform, "Hips");
            hasLegs = hips != null;
            hasArms = true;
            for (int i = 0; i < 2; i++)
            {
                upperLegs[i] = FindChildRecursive(transform, UpperLegNames[i]);
                lowerLegs[i] = FindChildRecursive(transform, LowerLegNames[i]);
                feet[i] = FindChildRecursive(transform, FootNames[i]);
                upperArms[i] = FindChildRecursive(transform, UpperArmNames[i]);
                lowerArms[i] = FindChildRecursive(transform, LowerArmNames[i]);
                hands[i] = FindChildRecursive(transform, HandNames[i]);

                hasLegs &= upperLegs[i] != null && lowerLegs[i] != null && feet[i] != null;
                hasArms &= upperArms[i] != null && lowerArms[i] != null && hands[i] != null;
                hasArms &= movement != null && transform.IsChildOf(movement.transform);

                if (feet[i] != null)
                {
                    footRestHeights[i] = feet[i].position.y - transform.position.y;
                    previousLifts[i] = footRestHeights[i];
                }
            }
        }

        void OnEnable()
        {
            if (movement != null)
            {
                movement.Landed += OnLanded;
                previousState = movement.CurrentState;
            }
        }

        void OnDisable()
        {
            if (movement != null)
            {
                movement.Landed -= OnLanded;
            }
        }

        void OnLanded(float fallSpeed)
        {
            landingDipTarget = Mathf.Min(maxLandingDip, Mathf.Max(landingDipTarget, fallSpeed * landingDipPerSpeed));
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (movement == null || dt <= 0f)
            {
                return;
            }

            MovementState state = movement.CurrentState;
            if (hasLegs)
            {
                UpdateFeet(state, dt);
            }
            if (hasArms)
            {
                UpdateHands(state, dt);
            }
            previousState = state;
        }

        void UpdateFeet(MovementState state, float dt)
        {
            bool planted = movement.IsGrounded && (state == MovementState.Grounded || state == MovementState.Crouching || state == MovementState.Recovering);

            float targetWeight = 0f;
            if (planted)
            {
                targetWeight = Mathf.Lerp(1f, runningFootWeight, movement.RunRatio);
            }
            footWeight = Smooth(footWeight, targetWeight, 10f, dt);

            landingDipTarget = Smooth(landingDipTarget, 0f, landingDipRecovery, dt);
            landingDip = Smooth(landingDip, planted ? landingDipTarget : 0f, 30f, dt);

            float rootY = transform.position.y;
            Vector3[] animatedFeet = { feet[Left].position, feet[Right].position };
            Quaternion[] animatedFootRotations = { feet[Left].rotation, feet[Right].rotation };

            for (int i = 0; i < 2; i++)
            {
                TrackFootstep(i, animatedFeet[i].y - rootY, planted, dt);

                float offset = 0f;
                Vector3 normal = Vector3.up;
                if (footWeight > 0.001f)
                {
                    Vector3 origin = new Vector3(animatedFeet[i].x, rootY + footRayHeight, animatedFeet[i].z);
                    RaycastHit hit;
                    if (Physics.Raycast(origin, Vector3.down, out hit, footRayHeight + footRayDepth, groundMask, QueryTriggerInteraction.Ignore))
                    {
                        offset = Mathf.Clamp(hit.point.y - rootY, -maxFootOffset, maxFootOffset);
                        normal = hit.normal;
                    }
                }

                float factor = 1f - Mathf.Exp(-footSmoothing * dt);
                footOffsets[i] = Mathf.Lerp(footOffsets[i], offset, factor);
                footNormals[i] = Vector3.Slerp(footNormals[i], normal, factor);
            }

            float pelvisTarget = Mathf.Min(0f, Mathf.Min(footOffsets[Left], footOffsets[Right]));
            pelvisOffset = Smooth(pelvisOffset, pelvisTarget, footSmoothing, dt);

            float hipsShift = pelvisOffset * footWeight - landingDip;
            if (footWeight <= 0.001f && Mathf.Abs(hipsShift) <= 0.0001f)
            {
                return;
            }

            hips.position += Vector3.up * hipsShift;

            for (int i = 0; i < 2; i++)
            {
                Vector3 target = animatedFeet[i] + Vector3.up * (footOffsets[i] * footWeight);
                SolveTwoBone(upperLegs[i], lowerLegs[i], feet[i], target, transform.forward);

                Vector3 groundUp = Vector3.Slerp(Vector3.up, footNormals[i], footWeight);
                feet[i].rotation = Quaternion.FromToRotation(Vector3.up, groundUp) * animatedFootRotations[i];
            }
        }

        void TrackFootstep(int foot, float lift, bool planted, float dt)
        {
            sinceFootstep[foot] += dt;
            float velocity = (lift - previousLifts[foot]) / dt;

            bool touchedDown = previousLiftVelocities[foot] < 0f && velocity >= 0f;
            bool nearGround = lift < footRestHeights[foot] + FootstepLiftTolerance;
            if (planted && touchedDown && nearGround && movement.Speed > footstepMinSpeed && sinceFootstep[foot] > MinFootstepInterval)
            {
                sinceFootstep[foot] = 0f;
                Footstep?.Invoke(foot, movement.Speed);
            }

            previousLifts[foot] = lift;
            previousLiftVelocities[foot] = velocity;
        }

        void UpdateHands(MovementState state, float dt)
        {
            bool onLedge = state == MovementState.LedgeHanging || state == MovementState.Mantling;
            bool wasOnLedge = previousState == MovementState.LedgeHanging || previousState == MovementState.Mantling;
            if (onLedge && !wasOnLedge)
            {
                hasLedge = TryFindLedge(out ledgePoint, out ledgeIntoWall);
            }
            else if (!onLedge)
            {
                hasLedge = false;
            }

            bool gripping = state == MovementState.LedgeHanging || (state == MovementState.Mantling && movement.MantleProgress < mantleHandRelease);
            float targetWeight = 0f;
            if (gripping && hasLedge)
            {
                targetWeight = 1f;
            }
            float handSpeed = handReleaseSpeed;
            if (targetWeight > handWeight)
            {
                handSpeed = handGripSpeed;
            }
            handWeight = Smooth(handWeight, targetWeight, handSpeed, dt);
            if (handWeight <= 0.001f)
            {
                return;
            }

            Vector3 right = Vector3.Cross(Vector3.up, ledgeIntoWall);
            PullBodyIntoReach(right);

            for (int i = 0; i < 2; i++)
            {
                float side = i == Left ? -1f : 1f;
                Vector3 grip = ledgePoint + right * (handSpacing * side);
                Vector3 target = Vector3.Lerp(hands[i].position, grip, handWeight);
                Vector3 elbowHint = -ledgeIntoWall + right * (0.5f * side);
                SolveTwoBone(upperArms[i], lowerArms[i], hands[i], target, elbowHint);
            }
        }

        void PullBodyIntoReach(Vector3 right)
        {
            if (hips == null)
            {
                return;
            }

            float worstShortfall = 0f;
            Vector3 pull = Vector3.zero;
            for (int i = 0; i < 2; i++)
            {
                float side = i == Left ? -1f : 1f;
                Vector3 grip = ledgePoint + right * (handSpacing * side);
                Vector3 shoulder = upperArms[i].position;
                float armLength = Vector3.Distance(shoulder, lowerArms[i].position) + Vector3.Distance(lowerArms[i].position, hands[i].position);
                Vector3 toGrip = grip - shoulder;
                float shortfall = toGrip.magnitude - armLength * 0.95f;
                if (shortfall > worstShortfall)
                {
                    worstShortfall = shortfall;
                    pull = toGrip.normalized;
                }
            }

            if (worstShortfall > 0f)
            {
                hips.position += pull * (Mathf.Min(worstShortfall, maxReachPull) * handWeight);
            }
        }

        bool TryFindLedge(out Vector3 point, out Vector3 intoWall)
        {
            Transform root = movement.transform;
            point = Vector3.zero;
            intoWall = root.forward;

            float reach = 1.4f;
            float searchTop = 2.6f;
            if (movement.Config != null)
            {
                reach = movement.Config.mantleReach + 0.4f;
                searchTop = movement.Config.mantleMaxClimbHeight + 0.6f;
            }

            Vector3 forward = new Vector3(root.forward.x, 0f, root.forward.z).normalized;
            RaycastHit wallHit = default;
            bool hitWall = false;
            for (int i = 0; i < LedgeProbeHeights.Length && !hitWall; i++)
            {
                Vector3 origin = root.position + Vector3.up * LedgeProbeHeights[i];
                hitWall = Physics.Raycast(origin, forward, out wallHit, reach, groundMask, QueryTriggerInteraction.Ignore) && wallHit.normal.y < 0.3f;
            }
            if (!hitWall)
            {
                return false;
            }

            intoWall = new Vector3(-wallHit.normal.x, 0f, -wallHit.normal.z);
            if (intoWall.sqrMagnitude < 0.01f)
            {
                return false;
            }
            intoWall.Normalize();

            Vector3 downOrigin = new Vector3(wallHit.point.x, root.position.y + searchTop, wallHit.point.z) + intoWall * 0.08f;
            RaycastHit topHit;
            if (!Physics.Raycast(downOrigin, Vector3.down, out topHit, searchTop + 0.2f, groundMask, QueryTriggerInteraction.Ignore) || topHit.normal.y < 0.7f)
            {
                return false;
            }

            point = new Vector3(wallHit.point.x, topHit.point.y + 0.02f, wallHit.point.z) + intoWall * 0.04f;
            return true;
        }

        static void SolveTwoBone(Transform upper, Transform lower, Transform end, Vector3 target, Vector3 hint)
        {
            Vector3 a = upper.position;
            Vector3 b = lower.position;
            Vector3 c = end.position;
            float upperLength = Vector3.Distance(a, b);
            float lowerLength = Vector3.Distance(b, c);
            if (upperLength < 0.0001f || lowerLength < 0.0001f)
            {
                return;
            }

            float reach = Mathf.Clamp(Vector3.Distance(a, target), Mathf.Abs(upperLength - lowerLength) + 0.001f, upperLength + lowerLength - 0.001f);

            Vector3 upperDir = b - a;
            Vector3 axis = Vector3.Cross(upperDir, c - b);
            if (axis.sqrMagnitude < 0.00000001f)
            {
                axis = Vector3.Cross(hint, upperDir);
            }
            if (axis.sqrMagnitude < 0.00000001f)
            {
                return;
            }
            axis.Normalize();

            float currentAngle = Vector3.Angle(a - b, c - b);
            float cos = (upperLength * upperLength + lowerLength * lowerLength - reach * reach) / (2f * upperLength * lowerLength);
            float desiredAngle = Mathf.Acos(Mathf.Clamp(cos, -1f, 1f)) * Mathf.Rad2Deg;
            lower.rotation = Quaternion.AngleAxis(currentAngle - desiredAngle, axis) * lower.rotation;

            Vector3 toEnd = end.position - a;
            Vector3 toTarget = target - a;
            if (toEnd.sqrMagnitude > 0.00000001f && toTarget.sqrMagnitude > 0.00000001f)
            {
                upper.rotation = Quaternion.FromToRotation(toEnd, toTarget) * upper.rotation;
            }
        }

        static float Smooth(float current, float target, float speed, float dt)
        {
            return Mathf.Lerp(current, target, 1f - Mathf.Exp(-speed * dt));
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
