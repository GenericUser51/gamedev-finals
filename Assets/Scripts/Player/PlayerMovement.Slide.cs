using UnityEngine;

namespace ProjectAscent.Player
{
    public partial class PlayerMovement
    {
        float slideCooldownTimer;
        float slideTimer;
        bool isCrouching;
        bool isSliding;
        bool slidOffLedge;

        public event System.Action SlideStarted;

        public bool IsCrouching => isCrouching;
        public bool IsSliding => isSliding;

        public float HeightRatio
        {
            get
            {
                if (controller == null || config == null)
                {
                    return 1f;
                }
                return Mathf.InverseLerp(config.crouchHeight, config.standingHeight, controller.height);
            }
        }

        void UpdateCrouchAndSlide(bool isGrounded, bool isRecovering, float dt)
        {
            bool crouchPressed = crouchAction.action.IsPressed();

            if (isGrounded)
            {
                slidOffLedge = false;
            }

            if (isSliding)
            {
                slideTimer += dt;
                bool canReleaseSlide = !crouchPressed && slideTimer >= config.slideMinDuration;
                if (!isGrounded || isRecovering || canReleaseSlide || horizontalVelocity.magnitude <= config.slideStopSpeed)
                {
                    if (!isGrounded)
                    {
                        slidOffLedge = true;
                    }
                    isSliding = false;
                    slideCooldownTimer = config.slideCooldown;
                    if (isGrounded && (crouchPressed || !CanStandUp()))
                    {
                        isCrouching = true;
                    }
                    else if (CanStandUp())
                    {
                        isCrouching = false;
                    }
                }
                return;
            }

            if (isGrounded && !isRecovering && !isCrouching && crouchPressed && slideCooldownTimer <= 0f && horizontalVelocity.magnitude >= config.slideMinSpeed)
            {
                isSliding = true;
                isCrouching = true;
                slideTimer = 0f;

                float speed = horizontalVelocity.magnitude;
                float sprintFactor = Mathf.InverseLerp(config.runSpeed, config.sprintSpeed, speed);
                float maxSlideSpeed = config.sprintSpeed + config.slideBoost;
                float boosted = Mathf.Min(speed + config.slideBoost * sprintFactor, maxSlideSpeed);
                if (speed > 0.01f)
                {
                    horizontalVelocity *= boosted / speed;
                }
                SlideStarted?.Invoke();
                return;
            }

            if (crouchPressed && isGrounded)
            {
                isCrouching = true;
            }
            else if (isCrouching && CanStandUp())
            {
                isCrouching = false;
            }
        }

        void UpdateSlideMovement(float dt)
        {
            horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, Vector3.zero, config.slideFriction * dt);
            tierSpeed = config.sprintSpeed;
            airSpeedLimit = Mathf.Max(config.runSpeed, horizontalVelocity.magnitude);
        }

        void UpdateCapsuleHeight()
        {
            float targetHeight = config.standingHeight;
            if (isCrouching || isSliding)
            {
                targetHeight = config.crouchHeight;
            }

            if (Mathf.Abs(controller.height - targetHeight) > 0.001f)
            {
                controller.height = targetHeight;
                controller.center = new Vector3(0f, targetHeight * 0.5f + controller.skinWidth, 0f);
            }
        }

        bool CanStandUp()
        {
            float radius = controller.radius * 0.9f;
            Vector3 bottom = transform.position + Vector3.up * (config.crouchHeight - radius + controller.skinWidth);
            Vector3 top = transform.position + Vector3.up * (config.standingHeight - radius + controller.skinWidth);
            return !Physics.CheckCapsule(bottom, top, radius, ~0, QueryTriggerInteraction.Ignore);
        }
    }
}
