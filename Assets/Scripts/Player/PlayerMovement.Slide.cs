using UnityEngine;

namespace ProjectAscent.Player
{
    public partial class PlayerMovement
    {
        [SerializeField, Min(0f)] float crouchSpeed = 2.8f;
        [SerializeField, Min(0.5f)] float standingHeight = 1.8f;
        [SerializeField, Min(0.5f)] float crouchHeight = 1f;

        [SerializeField, Min(0f)] float slideMinSpeed = 7f;
        [SerializeField, Min(0f)] float slideStopSpeed = 4f;
        [SerializeField, Min(0f)] float slideBoost = 2f;
        [SerializeField, Min(0f)] float slideFriction = 3f;
        [SerializeField, Min(0f)] float slideMinDuration = 0.2f;
        [SerializeField, Min(0f)] float slideCooldown = 0.5f;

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
                if (controller == null)
                {
                    return 1f;
                }
                return Mathf.InverseLerp(crouchHeight, standingHeight, controller.height);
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
                bool canReleaseSlide = !crouchPressed && slideTimer >= slideMinDuration;
                if (!isGrounded || isRecovering || canReleaseSlide || horizontalVelocity.magnitude <= slideStopSpeed)
                {
                    if (!isGrounded)
                    {
                        slidOffLedge = true;
                    }
                    isSliding = false;
                    slideCooldownTimer = slideCooldown;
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

            if (isGrounded && !isRecovering && !isCrouching && crouchPressed && slideCooldownTimer <= 0f && horizontalVelocity.magnitude >= slideMinSpeed)
            {
                isSliding = true;
                isCrouching = true;
                slideTimer = 0f;

                float speed = horizontalVelocity.magnitude;
                float sprintFactor = Mathf.InverseLerp(runSpeed, sprintSpeed, speed);
                float maxSlideSpeed = sprintSpeed + slideBoost;
                float boosted = Mathf.Min(speed + slideBoost * sprintFactor, maxSlideSpeed);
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
            horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, Vector3.zero, slideFriction * dt);
            tierSpeed = sprintSpeed;
            airSpeedLimit = Mathf.Max(runSpeed, horizontalVelocity.magnitude);
        }

        void UpdateCapsuleHeight()
        {
            float targetHeight = standingHeight;
            if (isCrouching || isSliding)
            {
                targetHeight = crouchHeight;
            }

            if (Mathf.Abs(controller.height - targetHeight) > 0.001f)
            {
                controller.height = targetHeight;
                controller.center = new Vector3(0f, targetHeight * 0.5f + controller.skinWidth, 0f);
            }
        }

        bool CanStandUp()
        {
            float needed = standingHeight - controller.height;
            if (needed <= 0.01f)
            {
                return true;
            }

            float radius = controller.radius * 0.95f;
            Vector3 origin = transform.position + Vector3.up * (controller.height - radius + controller.skinWidth);
            return !Physics.SphereCast(origin, radius, Vector3.up, out _, needed, ~0, QueryTriggerInteraction.Ignore);
        }
    }
}
