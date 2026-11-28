using UnityEngine;

namespace ProjectAscent.Player
{
    public partial class PlayerMovement
    {
        float ledgeCooldownTimer;
        bool isLedgeHanging;
        bool isMantling;
        Vector3 ledgeHangPosition;
        Vector3 mantleStart;
        Vector3 mantleEnd;
        Vector3 mantleForward;
        float mantleElapsed;
        float activeMantleDuration;

        public event System.Action LedgeGrabbed;
        public event System.Action Mantled;

        public bool IsLedgeHanging => isLedgeHanging;
        public bool IsMantling => isMantling;

        public float MantleProgress
        {
            get
            {
                if (!isMantling || activeMantleDuration <= 0f)
                {
                    return 0f;
                }
                return Mathf.Clamp01(mantleElapsed / activeMantleDuration);
            }
        }

        bool TryDetectLedge(Vector2 input, bool isGrounded, bool isRecovering)
        {
            if (isGrounded || isRecovering || ledgeCooldownTimer > 0f || verticalSpeed > 2f || !jumpAction.action.IsPressed())
            {
                return false;
            }

            Vector3 headOrigin = transform.position + Vector3.up * 1.65f;
            Vector3 chestOrigin = transform.position + Vector3.up * 1.1f;
            RaycastHit wallHit;
            bool hitWall = Physics.Raycast(headOrigin, transform.forward, out wallHit, config.mantleReach, ~0, QueryTriggerInteraction.Ignore);
            if (!hitWall)
            {
                hitWall = Physics.Raycast(chestOrigin, transform.forward, out wallHit, config.mantleReach, ~0, QueryTriggerInteraction.Ignore);
            }
            if (!hitWall || wallHit.normal.y >= 0.3f)
            {
                return false;
            }

            Vector3 intoWall = new Vector3(-wallHit.normal.x, 0f, -wallHit.normal.z);
            if (intoWall.sqrMagnitude < 0.01f)
            {
                return false;
            }
            intoWall.Normalize();

            if (Vector3.Dot(transform.forward, intoWall) < 0.5f)
            {
                return false;
            }

            Vector3 downOrigin = new Vector3(wallHit.point.x, transform.position.y + config.mantleMaxClimbHeight + 0.1f, wallHit.point.z) + intoWall * config.mantleForwardOffset;
            float downDistance = config.mantleMaxClimbHeight - config.mantleMinClimbHeight + 0.25f;
            RaycastHit topHit;
            if (!Physics.Raycast(downOrigin, Vector3.down, out topHit, downDistance, ~0, QueryTriggerInteraction.Ignore))
            {
                return false;
            }
            if (topHit.normal.y <= 0.7f)
            {
                return false;
            }

            float climbHeight = topHit.point.y - transform.position.y;
            if (climbHeight < config.mantleMinClimbHeight || climbHeight > config.mantleMaxClimbHeight)
            {
                return false;
            }

            Vector3 targetPos = new Vector3(downOrigin.x, topHit.point.y, downOrigin.z);
            float checkRadius = controller.radius * 0.9f;
            Vector3 bottomSphere = targetPos + Vector3.up * (checkRadius + controller.skinWidth + 0.05f);
            Vector3 topSphere = targetPos + Vector3.up * (config.crouchHeight - checkRadius + controller.skinWidth);
            if (Physics.CheckCapsule(bottomSphere, topSphere, checkRadius, ~0, QueryTriggerInteraction.Ignore))
            {
                return false;
            }

            float wallHeight = MeasureWallHeight(topHit.point.y);
            if (wallHeight < config.quickMantleMinWallHeight)
            {
                return false;
            }

            bool pushingForward = input.y > 0.1f;
            if (wallHeight < config.hangMinWallHeight && !pushingForward)
            {
                return false;
            }

            isSliding = false;
            isJumpHeld = false;
            hasLastWall = false;
            verticalSpeed = 0f;
            jumpBufferTimer = 0f;
            coyoteTimer = 0f;
            mantleEnd = targetPos;
            mantleForward = intoWall;
            controller.enabled = false;

            if (wallHeight >= config.hangMinWallHeight && !pushingForward)
            {
                isLedgeHanging = true;
                isCrouching = false;
                horizontalVelocity = Vector3.zero;
                ledgeHangPosition = new Vector3(wallHit.point.x, topHit.point.y - config.ledgeHangDrop, wallHit.point.z) - intoWall * config.ledgeHangWallOffset;
                CurrentState = MovementState.LedgeHanging;
                LedgeGrabbed?.Invoke();
            }
            else if (wallHeight >= config.hangMinWallHeight)
            {
                StartMantleClimb(config.tallMantleDuration);
                CurrentState = MovementState.Mantling;
            }
            else
            {
                StartMantleClimb(config.quickMantleDuration);
                CurrentState = MovementState.Mantling;
            }

            return true;
        }

        float MeasureWallHeight(float ledgeY)
        {
            RaycastHit floorHit;
            Vector3 probeOrigin = transform.position + Vector3.up * 0.2f;
            if (Physics.Raycast(probeOrigin, Vector3.down, out floorHit, 5f, ~0, QueryTriggerInteraction.Ignore))
            {
                return ledgeY - floorHit.point.y;
            }
            return config.hangMinWallHeight + 1f;
        }

        void StartMantleClimb(float duration)
        {
            isLedgeHanging = false;
            isMantling = true;
            isCrouching = true;
            mantleStart = transform.position;
            mantleElapsed = 0f;
            activeMantleDuration = duration;
            Mantled?.Invoke();
        }

        void UpdateLedgeHang(Vector2 input, float dt)
        {
            UpdateCapsuleHeight();
            transform.position = Vector3.Lerp(transform.position, ledgeHangPosition, 1f - Mathf.Exp(-18f * dt));

            bool dropPressed = input.y < -0.5f || crouchAction.action.WasPressedThisFrame();

            if (dropPressed)
            {
                isLedgeHanging = false;
                ledgeCooldownTimer = config.ledgeGrabCooldown;
                controller.enabled = true;
                verticalSpeed = -1f;
                wasGrounded = false;
                lastGroundY = transform.position.y;
                return;
            }

            if (input.y > 0.1f || jumpAction.action.WasPressedThisFrame())
            {
                StartMantleClimb(config.tallMantleDuration);
            }
        }

        void UpdateMantle(Vector2 input, float dt)
        {
            mantleElapsed += dt;
            float u = Mathf.Clamp01(mantleElapsed / activeMantleDuration);

            float upProgress = 1f - (1f - u) * (1f - u);
            float forwardProgress = u * u;
            float x = Mathf.Lerp(mantleStart.x, mantleEnd.x, forwardProgress);
            float z = Mathf.Lerp(mantleStart.z, mantleEnd.z, forwardProgress);
            float y = Mathf.Lerp(mantleStart.y, mantleEnd.y, upProgress);
            transform.position = new Vector3(x, y, z);

            if (u >= 0.75f && CanStandUp())
            {
                isCrouching = false;
            }
            else
            {
                isCrouching = true;
            }

            UpdateCapsuleHeight();

            if (u >= 1f)
            {
                isMantling = false;
                if (CanStandUp())
                {
                    isCrouching = false;
                }

                controller.enabled = true;
                controller.Move(Vector3.down * 0.05f);
                lastGroundY = transform.position.y;
                wasGrounded = true;
                verticalSpeed = config.groundedVerticalSpeed;

                if (input.y > 0.1f)
                {
                    float exitSpeed = Mathf.Max(horizontalVelocity.magnitude, config.mantleExitSpeed);
                    horizontalVelocity = mantleForward * exitSpeed;
                }
                else
                {
                    horizontalVelocity = Vector3.zero;
                }

                airSpeedLimit = Mathf.Max(config.runSpeed, horizontalVelocity.magnitude);
            }
        }
    }
}
