using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ProjectAscent.Player
{
    [RequireComponent(typeof(Camera))]
    public class PlayerCameraEffects : MonoBehaviour
    {
        const float MaxSpringStep = 1f / 60f;

        [SerializeField] PlayerMovement movement;

        [SerializeField, Min(0f)] float sprintFovKick = 8f;
        [SerializeField, Min(0f)] float fovSmoothing = 6f;

        [SerializeField, Min(0f)] float sprintHeadDrop = 0.08f;
        [SerializeField, Min(0f)] float sprintDropSmoothing = 8f;

        [SerializeField, Min(0f)] float crouchCameraDrop = 0.75f;
        [SerializeField, Min(0f)] float crouchDropSmoothing = 14f;
        [SerializeField, Min(0f)] float slideFovKick = 5f;
        [SerializeField, Min(0f)] float slideTiltAngle = 4f;
        [SerializeField, Min(0f)] float slideTiltSmoothing = 10f;
        [SerializeField, Min(0f)] float slideEntryDip = 3.2f;
        [SerializeField, Min(0f)] float slidePitchAngle = 3f;
        [SerializeField, Min(0f)] float slideRumbleIntensity = 0.006f;

        [SerializeField, Min(0f)] float fallFovMinSpeed = 12f;
        [SerializeField, Min(0f)] float fallFovMaxSpeed = 24f;
        [SerializeField, Min(0f)] float maxFallFovKick = 4f;
        [SerializeField, Min(0f)] float fallFovSmoothing = 5f;

        [SerializeField, Range(0f, 1f)] float bobStrength = 1f;
        [SerializeField, Min(0f)] float walkStepRate = 2f;
        [SerializeField, Min(0f)] float sprintStepRate = 3f;
        [SerializeField, Min(0f)] float walkBobHeight = 0.015f;
        [SerializeField, Min(0f)] float sprintBobHeight = 0.03f;
        [SerializeField, Min(0f)] float bobSway = 0.01f;
        [SerializeField, Min(0f)] float bobRollAngle = 0.5f;
        [SerializeField, Min(0f)] float bobBlendSpeed = 10f;

        [SerializeField, Min(0f)] float landingDipStrength = 0.25f;
        [SerializeField, Min(0f)] float landingDipSpeedInfluence = 0.15f;
        [SerializeField, Min(0f)] float landingDipMinSpeed = 3f;
        [SerializeField, Min(0f)] float dipStiffness = 180f;
        [SerializeField, Range(0f, 1f)] float dipDamping = 1f;
        [SerializeField, Min(0f)] float landingPitchPerMeter = 25f;

        [SerializeField, Min(0f)] float hardLandingShakeIntensity = 0.03f;
        [SerializeField, Min(0f)] float hardLandingShakeDuration = 0.16f;

        [SerializeField, Min(0f)] float jumpPitchKick = 2.5f;
        [SerializeField, Min(0f)] float jumpKickRecovery = 10f;
        [SerializeField, Min(0f)] float ledgeGrabDip = 3.5f;
        [SerializeField, Min(0f)] float mantleStartDip = 1.5f;
        [SerializeField, Min(0f)] float mantlePullPitch = 7f;
        [SerializeField, Min(0f)] float mantleLiftPitch = 2.5f;
        [SerializeField, Min(0f)] float mantleRollAngle = 3f;
        [SerializeField, Min(0f)] float mantleSmoothing = 14f;

        [SerializeField, Range(0f, 1f)] float leanStrength = 1f;
        [SerializeField, Min(0f)] float leanPerAcceleration = 0.05f;
        [SerializeField, Min(0f)] float maxLean = 2f;
        [SerializeField, Min(0f)] float leanSmoothing = 10f;

        [SerializeField, Min(0f)] float strafeTiltAngle = 1.2f;
        [SerializeField, Min(0f)] float strafeTiltSmoothing = 10f;

        [SerializeField, Min(0f)] float wallRunTiltAngle = 14f;
        [SerializeField, Min(0f)] float wallRunTiltSmoothing = 14f;
        [SerializeField, Min(0f)] float wallRunFovKick = 5f;
        [SerializeField, Min(0f)] float wallRunFovSmoothing = 10f;

        [SerializeField, Range(0f, 1f)] float sprintVignetteIntensity = 0.25f;
        [SerializeField, Range(0.01f, 1f)] float vignetteSmoothness = 0.45f;

        [SerializeField] bool showCenterDot = true;
        [SerializeField, Min(1f)] float centerDotSize = 4f;
        [SerializeField, Min(0f)] float dotLandingPulse = 3f;
        [SerializeField, Min(0f)] float dotPulseRecovery = 10f;

        Camera cam;
        Volume vignetteVolume;
        VolumeProfile vignetteProfile;
        Vignette vignette;
        float baseFov;
        Vector3 basePosition;

        float currentFovKick;
        float currentSlideFov;
        float currentFallFov;
        float currentSprintDrop;
        float currentCrouchDrop;
        float currentSlideTilt;
        float currentSlidePitch;
        float slideRumbleTime;
        float bobPhase;
        float bobWeight;
        float bobRoll;
        float dipOffset;
        float dipVelocity;
        float shakeTimer;
        float currentJumpKick;
        float currentMantlePitch;
        float currentMantleRoll;
        float mantleRollSide = 1f;
        Vector3 lastVelocity;
        float currentLean;
        float currentStrafeTilt;
        float currentWallTilt;
        float currentWallFov;
        float currentVignette;
        float dotPulse;

        void Awake()
        {
            cam = GetComponent<Camera>();
            baseFov = cam.fieldOfView;
            basePosition = transform.localPosition;
            SetupPostProcessingVignette();
        }

        void OnDestroy()
        {
            if (vignetteProfile != null)
            {
                Destroy(vignetteProfile);
            }
        }

        void OnEnable()
        {
            if (movement != null)
            {
                movement.Landed += OnLanded;
                movement.HardLanded += OnHardLanded;
                movement.Jumped += OnJumped;
                movement.LedgeGrabbed += OnLedgeGrabbed;
                movement.Mantled += OnMantled;
                movement.SlideStarted += OnSlideStarted;
            }
        }

        void OnDisable()
        {
            if (movement != null)
            {
                movement.Landed -= OnLanded;
                movement.HardLanded -= OnHardLanded;
                movement.Jumped -= OnJumped;
                movement.LedgeGrabbed -= OnLedgeGrabbed;
                movement.Mantled -= OnMantled;
                movement.SlideStarted -= OnSlideStarted;
            }
        }

        void SetupPostProcessingVignette()
        {
            UniversalAdditionalCameraData cameraData = cam.GetUniversalAdditionalCameraData();
            cameraData.renderPostProcessing = true;

            vignetteVolume = gameObject.AddComponent<Volume>();
            vignetteVolume.isGlobal = true;
            vignetteVolume.priority = 10f;

            vignetteProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            vignette = vignetteProfile.Add<Vignette>(true);
            vignette.intensity.value = 0f;
            vignette.smoothness.value = vignetteSmoothness;
            vignetteVolume.profile = vignetteProfile;
        }

        void OnLanded(float fallSpeed)
        {
            if (landingDipStrength <= 0f || fallSpeed < landingDipMinSpeed)
            {
                return;
            }

            float impact = fallSpeed + movement.Speed * landingDipSpeedInfluence;
            dipVelocity -= impact * landingDipStrength;
            dotPulse = Mathf.Max(dotPulse, dotLandingPulse * 0.5f);
        }

        void OnHardLanded(float fallSpeed)
        {
            shakeTimer = hardLandingShakeDuration;
            dotPulse = dotLandingPulse;
        }

        void OnJumped()
        {
            currentJumpKick = -jumpPitchKick;
        }

        void OnLedgeGrabbed()
        {
            dipVelocity -= ledgeGrabDip;
        }

        void OnMantled()
        {
            mantleRollSide = -mantleRollSide;
            dipVelocity -= mantleStartDip;
        }

        void OnSlideStarted()
        {
            dipVelocity -= slideEntryDip;
            slideRumbleTime = 0f;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || movement == null)
            {
                return;
            }

            float sprintFov = UpdateSprintFov(dt);
            float slideFov = UpdateSlideFov(dt);
            float fallFov = UpdateFallFov(dt);
            float sprintDrop = UpdateSprintHeadDrop(dt);
            float crouchDrop = UpdateCrouchCameraDrop(dt);
            Vector3 bobOffset = UpdateHeadBob(dt);
            float dip = UpdateLandingDip(dt);
            Vector3 shakeOffset = UpdateHardLandingShake(dt);
            Vector3 slideRumble = UpdateSlideRumble(dt);
            float jumpKick = UpdateJumpKick(dt);
            UpdateMantleCamera(dt);
            float turnLean = UpdateTurnLean(dt);
            float strafeTilt = UpdateStrafeTilt(dt);
            float slideTilt = UpdateSlideTilt(dt);
            float wallTilt = UpdateWallRunTilt(dt);
            float wallFov = UpdateWallRunFov(dt);
            float slidePitch = UpdateSlidePitch(dt);
            UpdateVignetteAndDot(dt);

            cam.fieldOfView = baseFov + sprintFov + slideFov + fallFov + wallFov;

            Vector3 totalPosition = bobOffset + shakeOffset + slideRumble + Vector3.up * (dip + sprintDrop + crouchDrop);
            Vector3 localOffset = totalPosition;
            if (transform.parent != null)
            {
                localOffset = Quaternion.Inverse(transform.parent.localRotation) * totalPosition;
            }
            transform.localPosition = basePosition + localOffset;

            float totalPitch = -dip * landingPitchPerMeter + jumpKick + currentMantlePitch + slidePitch;
            float totalRoll = turnLean + strafeTilt + slideTilt + wallTilt + bobRoll + currentMantleRoll;
            transform.localRotation = Quaternion.Euler(totalPitch, 0f, totalRoll);
        }

        float UpdateWallRunTilt(float dt)
        {
            float target = 0f;
            if (movement.IsWallRunning)
            {
                target = movement.WallRunSide * wallRunTiltAngle;
            }
            currentWallTilt = Smooth(currentWallTilt, target, wallRunTiltSmoothing, dt);
            return currentWallTilt;
        }

        float UpdateWallRunFov(float dt)
        {
            float target = 0f;
            if (movement.IsWallRunning)
            {
                target = wallRunFovKick;
            }
            currentWallFov = Smooth(currentWallFov, target, wallRunFovSmoothing, dt);
            return currentWallFov;
        }

        static float Smooth(float current, float target, float speed, float dt)
        {
            return Mathf.Lerp(current, target, 1f - Mathf.Exp(-speed * dt));
        }

        float UpdateSprintFov(float dt)
        {
            float target = movement.SprintRatio * sprintFovKick;
            currentFovKick = Smooth(currentFovKick, target, fovSmoothing, dt);
            return currentFovKick;
        }

        float UpdateSlideFov(float dt)
        {
            float target = 0f;
            if (movement.IsSliding)
            {
                target = slideFovKick;
            }
            currentSlideFov = Smooth(currentSlideFov, target, fovSmoothing, dt);
            return currentSlideFov;
        }

        float UpdateFallFov(float dt)
        {
            float target = 0f;
            if (!movement.IsGrounded && !movement.IsLedgeHanging && !movement.IsMantling && movement.VerticalSpeed < -fallFovMinSpeed)
            {
                float fallRatio = Mathf.InverseLerp(fallFovMinSpeed, fallFovMaxSpeed, -movement.VerticalSpeed);
                target = fallRatio * maxFallFovKick;
            }

            currentFallFov = Smooth(currentFallFov, target, fallFovSmoothing, dt);
            return currentFallFov;
        }

        float UpdateSprintHeadDrop(float dt)
        {
            float target = 0f;
            if (movement.IsGrounded && !movement.IsCrouching && !movement.IsSliding)
            {
                target = -sprintHeadDrop * movement.SprintRatio;
            }

            currentSprintDrop = Smooth(currentSprintDrop, target, sprintDropSmoothing, dt);
            return currentSprintDrop;
        }

        float UpdateCrouchCameraDrop(float dt)
        {
            float target = -(1f - movement.HeightRatio) * crouchCameraDrop;
            currentCrouchDrop = Smooth(currentCrouchDrop, target, crouchDropSmoothing, dt);
            return currentCrouchDrop;
        }

        Vector3 UpdateHeadBob(float dt)
        {
            if (bobStrength <= 0f)
            {
                bobRoll = 0f;
                return Vector3.zero;
            }

            float sprint = movement.SprintRatio;
            bool canBob = (movement.IsGrounded || movement.IsWallRunning) && !movement.IsSliding && !movement.IsLedgeHanging && !movement.IsMantling;
            float targetWeight = 0f;
            if (canBob)
            {
                targetWeight = movement.RunRatio;
            }
            bobWeight = Smooth(bobWeight, targetWeight, bobBlendSpeed, dt);

            if (canBob && movement.Speed > 0.05f)
            {
                float stepRate = Mathf.Lerp(walkStepRate, sprintStepRate, sprint);
                bobPhase = (bobPhase + stepRate * Mathf.PI * dt) % (Mathf.PI * 2f);
            }

            float factor = bobWeight * bobStrength;
            float height = Mathf.Lerp(walkBobHeight, sprintBobHeight, sprint);
            float bounce = Mathf.Sin(bobPhase * 2f) * height;
            float sway = Mathf.Sin(bobPhase) * bobSway;
            bobRoll = Mathf.Sin(bobPhase) * bobRollAngle * factor;

            return new Vector3(sway, bounce, 0f) * factor;
        }

        float UpdateLandingDip(float dt)
        {
            float remaining = Mathf.Min(dt, 0.1f);
            float dampingCoeff = 2f * dipDamping * Mathf.Sqrt(dipStiffness);

            while (remaining > 0f)
            {
                float step = Mathf.Min(remaining, MaxSpringStep);
                float accel = -dipStiffness * dipOffset - dampingCoeff * dipVelocity;
                dipVelocity += accel * step;
                dipOffset += dipVelocity * step;
                remaining -= step;
            }

            return dipOffset;
        }

        Vector3 UpdateHardLandingShake(float dt)
        {
            if (shakeTimer <= 0f || hardLandingShakeDuration <= 0f)
            {
                return Vector3.zero;
            }

            shakeTimer = Mathf.Max(0f, shakeTimer - dt);
            float decay = shakeTimer / hardLandingShakeDuration;
            float amplitude = hardLandingShakeIntensity * decay;
            float x = Mathf.Sin(shakeTimer * 85f) * amplitude;
            float y = Mathf.Cos(shakeTimer * 105f) * amplitude;
            return new Vector3(x, y, 0f);
        }

        float UpdateJumpKick(float dt)
        {
            currentJumpKick = Smooth(currentJumpKick, 0f, jumpKickRecovery, dt);
            return currentJumpKick;
        }

        void UpdateMantleCamera(float dt)
        {
            float targetPitch = 0f;
            float targetRoll = 0f;

            if (movement.IsMantling)
            {
                float t = movement.MantleProgress;
                if (t < 0.6f)
                {
                    float u = t / 0.6f;
                    float wave = Mathf.Sin(u * Mathf.PI);
                    targetPitch = wave * mantlePullPitch;
                    targetRoll = wave * mantleRollAngle * mantleRollSide;
                }
                else
                {
                    float u = (t - 0.6f) / 0.4f;
                    targetPitch = -Mathf.Sin(u * Mathf.PI) * mantleLiftPitch;
                }
            }

            currentMantlePitch = Smooth(currentMantlePitch, targetPitch, mantleSmoothing, dt);
            currentMantleRoll = Smooth(currentMantleRoll, targetRoll, mantleSmoothing, dt);
        }

        float UpdateTurnLean(float dt)
        {
            Vector3 velocity = movement.HorizontalVelocity;
            float turnRate = 0f;
            if (!movement.IsLedgeHanging && !movement.IsMantling && velocity.sqrMagnitude > 0.01f && lastVelocity.sqrMagnitude > 0.01f)
            {
                turnRate = Vector3.SignedAngle(lastVelocity, velocity, Vector3.up) * Mathf.Deg2Rad / dt;
            }
            lastVelocity = velocity;

            float sidewaysAccel = velocity.magnitude * turnRate;
            float speedScale = movement.RunAboveWalkRatio;
            float target = Mathf.Clamp(-sidewaysAccel * leanPerAcceleration, -maxLean, maxLean) * leanStrength * speedScale;
            currentLean = Smooth(currentLean, target, leanSmoothing, dt);
            return currentLean;
        }

        float UpdateStrafeTilt(float dt)
        {
            float normalizedStrafe = 0f;
            if (movement.RunSpeed > 0f && !movement.IsSliding && !movement.IsLedgeHanging && !movement.IsMantling)
            {
                float strafeSpeed = Vector3.Dot(movement.HorizontalVelocity, movement.transform.right);
                normalizedStrafe = Mathf.Clamp(strafeSpeed / movement.RunSpeed, -1f, 1f);
            }
            float speedScale = movement.RunAboveWalkRatio;
            float target = -normalizedStrafe * strafeTiltAngle * leanStrength * speedScale;
            currentStrafeTilt = Smooth(currentStrafeTilt, target, strafeTiltSmoothing, dt);
            return currentStrafeTilt;
        }

        float UpdateSlideTilt(float dt)
        {
            float target = 0f;
            if (movement.IsSliding)
            {
                target = slideTiltAngle * leanStrength;
            }
            currentSlideTilt = Smooth(currentSlideTilt, target, slideTiltSmoothing, dt);
            return currentSlideTilt;
        }

        float UpdateSlidePitch(float dt)
        {
            float target = 0f;
            if (movement.IsSliding)
            {
                target = -slidePitchAngle;
            }
            currentSlidePitch = Smooth(currentSlidePitch, target, slideTiltSmoothing, dt);
            return currentSlidePitch;
        }

        Vector3 UpdateSlideRumble(float dt)
        {
            if (!movement.IsSliding || slideRumbleIntensity <= 0f)
            {
                return Vector3.zero;
            }

            slideRumbleTime += dt;
            float speedScale = 0f;
            if (movement.SprintSpeed > 0f)
            {
                speedScale = Mathf.Clamp01(movement.Speed / movement.SprintSpeed);
            }
            float amplitude = slideRumbleIntensity * speedScale;
            float x = Mathf.Sin(slideRumbleTime * 70f) * amplitude;
            float y = Mathf.Cos(slideRumbleTime * 95f) * amplitude;
            return new Vector3(x, y, 0f);
        }

        void UpdateVignetteAndDot(float dt)
        {
            float targetVignette = movement.SprintRatio * sprintVignetteIntensity;
            if (movement.IsSliding)
            {
                targetVignette = sprintVignetteIntensity;
            }
            currentVignette = Smooth(currentVignette, targetVignette, fovSmoothing, dt);
            if (vignette != null)
            {
                vignette.intensity.value = currentVignette;
                vignette.smoothness.value = vignetteSmoothness;
            }

            dotPulse = Smooth(dotPulse, 0f, dotPulseRecovery, dt);
        }

        void OnGUI()
        {
            if (!showCenterDot)
            {
                return;
            }

            float size = centerDotSize + dotPulse;
            float x = Screen.width * 0.5f;
            float y = Screen.height * 0.5f;
            float half = size * 0.5f;

            Color previous = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.5f);
            GUI.DrawTexture(new Rect(x - half - 1f, y - half - 1f, size + 2f, size + 2f), Texture2D.whiteTexture);
            GUI.color = new Color(1f, 1f, 1f, 0.85f);
            GUI.DrawTexture(new Rect(x - half, y - half, size, size), Texture2D.whiteTexture);
            GUI.color = previous;
        }
    }
}
