using UnityEngine;

namespace ProjectAscent.Player
{
    public class PlayerViewmodel : MonoBehaviour
    {
        [SerializeField] PlayerMovement movement;
        [SerializeField] Transform leftArm;
        [SerializeField] Transform rightArm;

        [SerializeField, Min(0f)] float runPumpRate = 9.5f;
        [SerializeField, Min(0f)] float sprintPumpRate = 13.5f;
        [SerializeField, Min(0f)] float smoothing = 14f;
        [SerializeField, Min(0f)] float lookSwayPerDegree = 0.00035f;
        [SerializeField, Min(0f)] float maxLookSway = 0.035f;
        [SerializeField, Min(0f)] float breathRate = 1.7f;
        [SerializeField, Min(0f)] float breathAmount = 0.004f;

        Vector3 leftBasePos;
        Vector3 rightBasePos;
        Quaternion leftBaseRot;
        Quaternion rightBaseRot;

        float pumpPhase;
        float runBlend;
        float slideBlend;
        float airBlend;
        float mantleBlend;
        float rollBlend;
        float landDip;
        float wallJumpKick;
        float jumpKick;
        float crouchBlend;
        float wallBlend;
        int wallSide;
        float breathPhase;
        Vector2 lookSway;
        Quaternion previousLook;

        void Awake()
        {
            previousLook = transform.rotation;
            if (leftArm != null)
            {
                leftBasePos = leftArm.localPosition;
                leftBaseRot = leftArm.localRotation;
            }
            if (rightArm != null)
            {
                rightBasePos = rightArm.localPosition;
                rightBaseRot = rightArm.localRotation;
            }
        }

        void OnEnable()
        {
            if (movement != null)
            {
                movement.Landed += OnLanded;
                movement.WallJumped += OnWallJumped;
                movement.Jumped += OnJumped;
            }
            previousLook = transform.rotation;
        }

        void OnDisable()
        {
            if (movement != null)
            {
                movement.Landed -= OnLanded;
                movement.WallJumped -= OnWallJumped;
                movement.Jumped -= OnJumped;
            }
        }

        void OnJumped()
        {
            jumpKick = 0.035f;
        }

        void OnLanded(float fallSpeed)
        {
            landDip = Mathf.Clamp(fallSpeed * 0.008f, 0.02f, 0.08f);
        }

        void OnWallJumped()
        {
            wallJumpKick = 0.06f;
        }

        void LateUpdate()
        {
            if (movement == null || leftArm == null || rightArm == null)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            MovementState state = movement.CurrentState;
            UpdateBlends(state, dt);

            Vector3 leftPos = leftBasePos + new Vector3(0f, -0.22f, -0.08f);
            Vector3 rightPos = rightBasePos + new Vector3(0f, -0.22f, -0.08f);
            Vector3 leftEuler = new Vector3(24f, 0f, 0f);
            Vector3 rightEuler = new Vector3(24f, 0f, 0f);

            BlendRunPose(ref leftPos, ref rightPos, ref leftEuler, ref rightEuler);
            BlendAirPose(ref leftPos, ref rightPos, ref leftEuler, ref rightEuler);
            BlendSlidePose(ref leftPos, ref rightPos, ref leftEuler, ref rightEuler);
            BlendRollPose(ref leftPos, ref rightPos, ref leftEuler, ref rightEuler);
            BlendMantlePose(state, ref leftPos, ref rightPos, ref leftEuler, ref rightEuler);
            BlendCrouchPose(ref leftPos, ref rightPos, ref leftEuler, ref rightEuler);
            BlendWallRunPose(ref leftPos, ref rightPos, ref leftEuler, ref rightEuler);
            ApplyBreathing(ref leftPos, ref rightPos, dt);
            ApplyLookSway(ref leftPos, ref rightPos, ref leftEuler, ref rightEuler, dt);

            float kick = wallJumpKick + jumpKick - landDip;
            leftPos.y += kick;
            rightPos.y += kick;

            leftArm.localPosition = leftPos;
            rightArm.localPosition = rightPos;
            leftArm.localRotation = leftBaseRot * Quaternion.Euler(leftEuler);
            rightArm.localRotation = rightBaseRot * Quaternion.Euler(rightEuler);
        }

        void UpdateBlends(MovementState state, float dt)
        {
            float targetSlide = 0f;
            if (state == MovementState.Sliding)
            {
                targetSlide = 1f;
            }

            float targetAir = 0f;
            if (state == MovementState.Airborne)
            {
                targetAir = 1f;
            }

            float targetMantle = 0f;
            if (state == MovementState.Mantling || state == MovementState.LedgeHanging)
            {
                targetMantle = 1f;
            }

            float targetRoll = 0f;
            if (state == MovementState.Rolling)
            {
                targetRoll = 1f;
            }

            float targetCrouch = 0f;
            if (state == MovementState.Crouching)
            {
                targetCrouch = 1f;
            }

            float targetWall = 0f;
            if (state == MovementState.WallRunning && movement.WallRunSide != 0)
            {
                targetWall = 1f;
                wallSide = movement.WallRunSide;
            }

            crouchBlend = Smooth(crouchBlend, targetCrouch, smoothing, dt);
            wallBlend = Smooth(wallBlend, targetWall, smoothing, dt);
            jumpKick = Smooth(jumpKick, 0f, 9f, dt);

            float mantleSpeed = smoothing;
            if (targetMantle > mantleBlend)
            {
                mantleSpeed = 32f;
            }

            slideBlend = Smooth(slideBlend, targetSlide, smoothing, dt);
            airBlend = Smooth(airBlend, targetAir, smoothing, dt);
            mantleBlend = Smooth(mantleBlend, targetMantle, mantleSpeed, dt);
            rollBlend = Smooth(rollBlend, targetRoll, 20f, dt);
            landDip = Smooth(landDip, 0f, 12f, dt);
            wallJumpKick = Smooth(wallJumpKick, 0f, 10f, dt);

            float strideWeight = Mathf.Clamp01(1f - slideBlend - airBlend - mantleBlend - rollBlend);
            float sprintRatio = movement.SprintRatio;
            float targetRun = Mathf.Clamp01(movement.RunAboveWalkRatio * 0.65f + sprintRatio * 0.45f) * strideWeight;
            if (state == MovementState.WallRunning)
            {
                targetRun = Mathf.Max(targetRun, 0.85f * strideWeight);
            }
            runBlend = Smooth(runBlend, targetRun, 10f, dt);

            float pumpRate = Mathf.Lerp(runPumpRate, sprintPumpRate, sprintRatio);
            if (runBlend > 0.02f)
            {
                pumpPhase = (pumpPhase + pumpRate * dt) % (Mathf.PI * 4f);
            }
        }

        void BlendRunPose(ref Vector3 leftPos, ref Vector3 rightPos, ref Vector3 leftEuler, ref Vector3 rightEuler)
        {
            float sinL = Mathf.Sin(pumpPhase);
            float sinR = -sinL;
            float intensity = Mathf.Lerp(0.75f, 1.10f, movement.SprintRatio);

            Vector3 leftRunPos = leftBasePos + new Vector3(
                Mathf.Max(0f, sinL) * 0.04f * intensity,
                -0.02f + sinL * 0.075f * intensity,
                0.04f + sinL * 0.09f * intensity
            );
            Vector3 rightRunPos = rightBasePos + new Vector3(
                -Mathf.Max(0f, sinR) * 0.04f * intensity,
                -0.02f + sinR * 0.075f * intensity,
                0.04f + sinR * 0.09f * intensity
            );

            Vector3 leftRunEuler = new Vector3(8f - sinL * 10f * intensity, sinL * 8f * intensity, -sinL * 6f);
            Vector3 rightRunEuler = new Vector3(8f - sinR * 10f * intensity, -sinR * 8f * intensity, sinR * 6f);

            leftPos = Vector3.Lerp(leftPos, leftRunPos, runBlend);
            rightPos = Vector3.Lerp(rightPos, rightRunPos, runBlend);
            leftEuler = Vector3.Lerp(leftEuler, leftRunEuler, runBlend);
            rightEuler = Vector3.Lerp(rightEuler, rightRunEuler, runBlend);
        }

        void BlendAirPose(ref Vector3 leftPos, ref Vector3 rightPos, ref Vector3 leftEuler, ref Vector3 rightEuler)
        {
            float fallT = Mathf.Clamp01(-movement.VerticalSpeed / 12f);
            float airY = Mathf.Lerp(-0.04f, 0.01f, fallT);
            float airOutX = Mathf.Lerp(0.01f, 0.035f, fallT);
            float airZ = Mathf.Lerp(0.08f, 0.05f, fallT);
            float airPitch = Mathf.Lerp(-6f, 10f, fallT);

            Vector3 leftAirPos = leftBasePos + new Vector3(-airOutX, airY, airZ);
            Vector3 rightAirPos = rightBasePos + new Vector3(airOutX, airY, airZ);
            leftPos = Vector3.Lerp(leftPos, leftAirPos, airBlend);
            rightPos = Vector3.Lerp(rightPos, rightAirPos, airBlend);
            leftEuler = Vector3.Lerp(leftEuler, new Vector3(airPitch, -6f, 10f), airBlend);
            rightEuler = Vector3.Lerp(rightEuler, new Vector3(airPitch, 6f, -10f), airBlend);
        }

        void BlendSlidePose(ref Vector3 leftPos, ref Vector3 rightPos, ref Vector3 leftEuler, ref Vector3 rightEuler)
        {
            Vector3 leftSlidePos = leftBasePos + new Vector3(-0.02f, -0.06f, 0.06f);
            Vector3 rightSlidePos = rightBasePos + new Vector3(0.02f, -0.02f, 0.10f);
            leftPos = Vector3.Lerp(leftPos, leftSlidePos, slideBlend);
            rightPos = Vector3.Lerp(rightPos, rightSlidePos, slideBlend);
            leftEuler = Vector3.Lerp(leftEuler, new Vector3(16f, 0f, 22f), slideBlend);
            rightEuler = Vector3.Lerp(rightEuler, new Vector3(4f, -10f, -16f), slideBlend);
        }

        void BlendRollPose(ref Vector3 leftPos, ref Vector3 rightPos, ref Vector3 leftEuler, ref Vector3 rightEuler)
        {
            Vector3 leftRollPos = leftBasePos + new Vector3(0.08f, -0.14f, 0.02f);
            Vector3 rightRollPos = rightBasePos + new Vector3(-0.08f, -0.14f, 0.02f);
            leftPos = Vector3.Lerp(leftPos, leftRollPos, rollBlend);
            rightPos = Vector3.Lerp(rightPos, rightRollPos, rollBlend);
            leftEuler = Vector3.Lerp(leftEuler, new Vector3(32f, 22f, -30f), rollBlend);
            rightEuler = Vector3.Lerp(rightEuler, new Vector3(32f, -22f, 30f), rollBlend);
        }

        void BlendMantlePose(MovementState state, ref Vector3 leftPos, ref Vector3 rightPos, ref Vector3 leftEuler, ref Vector3 rightEuler)
        {
            float pullT = 0f;
            if (state == MovementState.Mantling)
            {
                pullT = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 1f, movement.MantleProgress));
            }

            float mantleY = Mathf.Lerp(0.18f, -0.14f, pullT);
            float mantleZ = Mathf.Lerp(0.16f, -0.02f, pullT);
            float mantlePitch = Mathf.Lerp(12f, 44f, pullT);

            Vector3 leftMantlePos = leftBasePos + new Vector3(0.10f, mantleY, mantleZ);
            Vector3 rightMantlePos = rightBasePos + new Vector3(-0.10f, mantleY, mantleZ);
            Vector3 leftMantleEuler = new Vector3(mantlePitch, 18f, -85f);
            Vector3 rightMantleEuler = new Vector3(mantlePitch, -18f, 85f);

            leftPos = Vector3.Lerp(leftPos, leftMantlePos, mantleBlend);
            rightPos = Vector3.Lerp(rightPos, rightMantlePos, mantleBlend);
            leftEuler = Vector3.Lerp(leftEuler, leftMantleEuler, mantleBlend);
            rightEuler = Vector3.Lerp(rightEuler, rightMantleEuler, mantleBlend);
        }

        void BlendCrouchPose(ref Vector3 leftPos, ref Vector3 rightPos, ref Vector3 leftEuler, ref Vector3 rightEuler)
        {
            leftPos = Vector3.Lerp(leftPos, leftPos + new Vector3(0.025f, -0.05f, -0.02f), crouchBlend);
            rightPos = Vector3.Lerp(rightPos, rightPos + new Vector3(-0.025f, -0.05f, -0.02f), crouchBlend);
            leftEuler = Vector3.Lerp(leftEuler, leftEuler + new Vector3(8f, 6f, 0f), crouchBlend);
            rightEuler = Vector3.Lerp(rightEuler, rightEuler + new Vector3(8f, -6f, 0f), crouchBlend);
        }

        void BlendWallRunPose(ref Vector3 leftPos, ref Vector3 rightPos, ref Vector3 leftEuler, ref Vector3 rightEuler)
        {
            if (wallBlend <= 0.001f || wallSide == 0)
            {
                return;
            }

            float brace = Mathf.Sin(pumpPhase * 0.5f) * 0.01f;
            if (wallSide < 0)
            {
                Vector3 reachPos = leftBasePos + new Vector3(-0.13f, 0.07f + brace, 0.06f);
                leftPos = Vector3.Lerp(leftPos, reachPos, wallBlend);
                leftEuler = Vector3.Lerp(leftEuler, new Vector3(-10f, -22f, 12f), wallBlend);
            }
            else
            {
                Vector3 reachPos = rightBasePos + new Vector3(0.13f, 0.07f + brace, 0.06f);
                rightPos = Vector3.Lerp(rightPos, reachPos, wallBlend);
                rightEuler = Vector3.Lerp(rightEuler, new Vector3(-10f, 22f, -12f), wallBlend);
            }
        }

        void ApplyBreathing(ref Vector3 leftPos, ref Vector3 rightPos, float dt)
        {
            float idleWeight = Mathf.Clamp01(1f - runBlend - airBlend - mantleBlend - rollBlend - slideBlend - wallBlend);
            breathPhase = (breathPhase + breathRate * dt) % (Mathf.PI * 2f);
            float breath = Mathf.Sin(breathPhase) * breathAmount * idleWeight;
            leftPos.y += breath;
            rightPos.y += breath;
        }

        void ApplyLookSway(ref Vector3 leftPos, ref Vector3 rightPos, ref Vector3 leftEuler, ref Vector3 rightEuler, float dt)
        {
            Quaternion look = transform.rotation;
            Vector3 delta = (Quaternion.Inverse(previousLook) * look).eulerAngles;
            previousLook = look;

            float yawRate = Mathf.DeltaAngle(0f, delta.y) / dt;
            float pitchRate = Mathf.DeltaAngle(0f, delta.x) / dt;
            Vector2 target = new Vector2(-yawRate, pitchRate) * lookSwayPerDegree;
            target = Vector2.ClampMagnitude(target, maxLookSway);
            lookSway = Vector2.Lerp(lookSway, target, 1f - Mathf.Exp(-10f * dt));

            Vector3 offset = new Vector3(lookSway.x, lookSway.y, 0f);
            leftPos += offset;
            rightPos += offset;

            float roll = lookSway.x * 120f;
            leftEuler.z += roll;
            rightEuler.z += roll;
        }

        static float Smooth(float current, float target, float speed, float dt)
        {
            float factor = 1f - Mathf.Exp(-speed * dt);
            return Mathf.Lerp(current, target, factor);
        }
    }
}
