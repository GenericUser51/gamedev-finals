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
        [SerializeField] CameraEffectsConfig config;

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
        float currentRollDrop;
        float currentRollPitch;
        float currentRollBank;
        float currentVignette;

        void Awake()
        {
            cam = GetComponent<Camera>();
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<CameraEffectsConfig>();
            }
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
                movement.AirCrouchShifted += OnAirCrouchShifted;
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
                movement.AirCrouchShifted -= OnAirCrouchShifted;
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
            vignette.smoothness.value = config.vignetteSmoothness;
            vignetteVolume.profile = vignetteProfile;
        }

        void OnLanded(float fallSpeed)
        {
            if (config.landingDipStrength <= 0f || fallSpeed < config.landingDipMinSpeed)
            {
                return;
            }

            float impact = fallSpeed + movement.Speed * config.landingDipSpeedInfluence;
            dipVelocity -= impact * config.landingDipStrength;
        }

        void OnHardLanded(float fallSpeed)
        {
            shakeTimer = config.hardLandingShakeDuration;
        }

        void OnJumped()
        {
            currentJumpKick = -config.jumpPitchKick;
        }

        void OnLedgeGrabbed()
        {
            dipVelocity -= config.ledgeGrabDip;
        }

        void OnMantled()
        {
            mantleRollSide = -mantleRollSide;
            dipVelocity -= config.mantleStartDip;
        }

        void OnAirCrouchShifted(float bodyDelta)
        {
            currentCrouchDrop -= bodyDelta;
        }

        void OnSlideStarted()
        {
            dipVelocity -= config.slideEntryDip;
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
            float wallFov = UpdateWallRunFov(dt);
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
            float slidePitch = UpdateSlidePitch(dt);
            UpdateRollCamera(dt);
            UpdateVignette(dt);

            cam.fieldOfView = baseFov + sprintFov + slideFov + fallFov + wallFov;

            Vector3 totalPosition = bobOffset + shakeOffset + slideRumble + Vector3.up * (dip + sprintDrop + crouchDrop + currentRollDrop);
            Vector3 localOffset = totalPosition;
            if (transform.parent != null)
            {
                localOffset = Quaternion.Inverse(transform.parent.localRotation) * totalPosition;
            }
            transform.localPosition = basePosition + localOffset;

            float totalPitch = -dip * config.landingPitchPerMeter + jumpKick + currentMantlePitch + slidePitch + currentRollPitch;
            float totalRoll = turnLean + strafeTilt + slideTilt + wallTilt + bobRoll + currentMantleRoll + currentRollBank;
            transform.localRotation = Quaternion.Euler(totalPitch, 0f, totalRoll);
        }

        void UpdateRollCamera(float dt)
        {
            if (movement.IsRolling)
            {
                float t = movement.RollProgress;
                float smoothT = Mathf.SmoothStep(0f, 1f, t);
                float wave = Mathf.Sin(t * Mathf.PI);
                currentRollDrop = -wave * config.rollCameraDrop;
                currentRollPitch = smoothT * config.rollPitchAngle;
                currentRollBank = wave * config.rollBankAngle;
            }
            else
            {
                currentRollDrop = Smooth(currentRollDrop, 0f, 16f, dt);
                currentRollPitch = Smooth(Mathf.DeltaAngle(0f, currentRollPitch), 0f, 16f, dt);
                currentRollBank = Smooth(currentRollBank, 0f, 16f, dt);
            }
        }

        static float Smooth(float current, float target, float speed, float dt)
        {
            return Mathf.Lerp(current, target, 1f - Mathf.Exp(-speed * dt));
        }

        float UpdateSprintFov(float dt)
        {
            float target = movement.SprintRatio * config.sprintFovKick;
            currentFovKick = Smooth(currentFovKick, target, config.fovSmoothing, dt);
            return currentFovKick;
        }

        float UpdateSlideFov(float dt)
        {
            float target = 0f;
            if (movement.IsSliding)
            {
                target = config.slideFovKick;
            }
            currentSlideFov = Smooth(currentSlideFov, target, config.fovSmoothing, dt);
            return currentSlideFov;
        }

        float UpdateFallFov(float dt)
        {
            float target = 0f;
            float minSpeed = movement.FallFovMinSpeed;
            if (!movement.IsGrounded && !movement.IsLedgeHanging && !movement.IsMantling && movement.VerticalSpeed < -minSpeed)
            {
                float fallRatio = Mathf.InverseLerp(minSpeed, movement.FallFovMaxSpeed, -movement.VerticalSpeed);
                target = fallRatio * config.maxFallFovKick;
            }

            currentFallFov = Smooth(currentFallFov, target, config.fallFovSmoothing, dt);
            return currentFallFov;
        }

        float UpdateWallRunFov(float dt)
        {
            float target = 0f;
            if (movement.IsWallRunning)
            {
                target = config.wallRunFovKick;
            }
            currentWallFov = Smooth(currentWallFov, target, config.wallRunFovSmoothing, dt);
            return currentWallFov;
        }

        float UpdateSprintHeadDrop(float dt)
        {
            float target = 0f;
            if (movement.IsGrounded && !movement.IsCrouching && !movement.IsSliding && !movement.IsRolling)
            {
                target = -config.sprintHeadDrop * movement.SprintRatio;
            }

            currentSprintDrop = Smooth(currentSprintDrop, target, config.sprintDropSmoothing, dt);
            return currentSprintDrop;
        }

        float UpdateCrouchCameraDrop(float dt)
        {
            float target = 0f;
            if (!movement.IsRolling)
            {
                target = -(1f - movement.HeightRatio) * config.crouchCameraDrop;
            }
            currentCrouchDrop = Smooth(currentCrouchDrop, target, config.crouchDropSmoothing, dt);
            return currentCrouchDrop;
        }

        Vector3 UpdateHeadBob(float dt)
        {
            if (config.bobStrength <= 0f)
            {
                bobRoll = 0f;
                return Vector3.zero;
            }

            float sprint = movement.SprintRatio;
            bool canBob = (movement.IsGrounded || movement.IsWallRunning) && !movement.IsSliding && !movement.IsRolling && !movement.IsLedgeHanging && !movement.IsMantling;
            float targetWeight = 0f;
            if (canBob)
            {
                targetWeight = movement.RunRatio;
            }
            bobWeight = Smooth(bobWeight, targetWeight, config.bobBlendSpeed, dt);

            if (canBob && movement.Speed > 0.05f)
            {
                float stepRate = Mathf.Lerp(config.walkStepRate, config.sprintStepRate, sprint);
                bobPhase = (bobPhase + stepRate * Mathf.PI * dt) % (Mathf.PI * 2f);
            }

            float factor = bobWeight * config.bobStrength;
            float height = Mathf.Lerp(config.walkBobHeight, config.sprintBobHeight, sprint);
            float bounce = Mathf.Sin(bobPhase * 2f) * height;
            float sway = Mathf.Sin(bobPhase) * config.bobSway;
            bobRoll = Mathf.Sin(bobPhase) * config.bobRollAngle * factor;

            return new Vector3(sway, bounce, 0f) * factor;
        }

        float UpdateLandingDip(float dt)
        {
            float remaining = Mathf.Min(dt, 0.1f);
            float dampingCoeff = 2f * config.dipDamping * Mathf.Sqrt(config.dipStiffness);

            while (remaining > 0f)
            {
                float step = Mathf.Min(remaining, MaxSpringStep);
                float accel = -config.dipStiffness * dipOffset - dampingCoeff * dipVelocity;
                dipVelocity += accel * step;
                dipOffset += dipVelocity * step;
                remaining -= step;
            }

            return dipOffset;
        }

        Vector3 UpdateHardLandingShake(float dt)
        {
            if (shakeTimer <= 0f || config.hardLandingShakeDuration <= 0f)
            {
                return Vector3.zero;
            }

            shakeTimer = Mathf.Max(0f, shakeTimer - dt);
            float decay = shakeTimer / config.hardLandingShakeDuration;
            float amplitude = config.hardLandingShakeIntensity * decay;
            float x = Mathf.Sin(shakeTimer * 85f) * amplitude;
            float y = Mathf.Cos(shakeTimer * 105f) * amplitude;
            return new Vector3(x, y, 0f);
        }

        float UpdateJumpKick(float dt)
        {
            currentJumpKick = Smooth(currentJumpKick, 0f, config.jumpKickRecovery, dt);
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
                    targetPitch = wave * config.mantlePullPitch;
                    targetRoll = wave * config.mantleRollAngle * mantleRollSide;
                }
                else
                {
                    float u = (t - 0.6f) / 0.4f;
                    targetPitch = -Mathf.Sin(u * Mathf.PI) * config.mantleLiftPitch;
                }
            }

            currentMantlePitch = Smooth(currentMantlePitch, targetPitch, config.mantleSmoothing, dt);
            currentMantleRoll = Smooth(currentMantleRoll, targetRoll, config.mantleSmoothing, dt);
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
            float target = Mathf.Clamp(-sidewaysAccel * config.leanPerAcceleration, -config.maxLean, config.maxLean) * config.leanStrength * speedScale;
            currentLean = Smooth(currentLean, target, config.leanSmoothing, dt);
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
            float target = -normalizedStrafe * config.strafeTiltAngle * config.leanStrength * speedScale;
            currentStrafeTilt = Smooth(currentStrafeTilt, target, config.strafeTiltSmoothing, dt);
            return currentStrafeTilt;
        }

        float UpdateSlideTilt(float dt)
        {
            float target = 0f;
            if (movement.IsSliding)
            {
                target = config.slideTiltAngle * config.leanStrength;
            }
            currentSlideTilt = Smooth(currentSlideTilt, target, config.slideTiltSmoothing, dt);
            return currentSlideTilt;
        }

        float UpdateWallRunTilt(float dt)
        {
            float target = 0f;
            if (movement.IsWallRunning)
            {
                target = movement.WallRunSide * config.wallRunTiltAngle;
            }
            currentWallTilt = Smooth(currentWallTilt, target, config.wallRunTiltSmoothing, dt);
            return currentWallTilt;
        }

        float UpdateSlidePitch(float dt)
        {
            float target = 0f;
            if (movement.IsSliding)
            {
                target = -config.slidePitchAngle;
            }
            currentSlidePitch = Smooth(currentSlidePitch, target, config.slideTiltSmoothing, dt);
            return currentSlidePitch;
        }

        Vector3 UpdateSlideRumble(float dt)
        {
            if (!movement.IsSliding || config.slideRumbleIntensity <= 0f)
            {
                return Vector3.zero;
            }

            slideRumbleTime += dt;
            float speedScale = 0f;
            if (movement.SprintSpeed > 0f)
            {
                speedScale = Mathf.Clamp01(movement.Speed / movement.SprintSpeed);
            }
            float amplitude = config.slideRumbleIntensity * speedScale;
            float x = Mathf.Sin(slideRumbleTime * 70f) * amplitude;
            float y = Mathf.Cos(slideRumbleTime * 95f) * amplitude;
            return new Vector3(x, y, 0f);
        }

        void UpdateVignette(float dt)
        {
            float targetVignette = movement.SprintRatio * config.sprintVignetteIntensity;
            if (movement.IsSliding)
            {
                targetVignette = config.sprintVignetteIntensity;
            }
            currentVignette = Smooth(currentVignette, targetVignette, config.fovSmoothing, dt);
            if (vignette != null)
            {
                vignette.intensity.value = currentVignette;
                vignette.smoothness.value = config.vignetteSmoothness;
            }
        }
    }
}
