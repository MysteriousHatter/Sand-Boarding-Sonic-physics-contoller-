using UnityEngine;

public class PlayerRollingState : PlayerBaseState
{
    public PlayerRollingState(PlayerStateMachine playerStateMachine) : base(playerStateMachine)
    {
    }

    public override void Enter()
    {
        playerStateMachine.isBall = true;
        playerStateMachine.inputReader.JumpPressedEvent += OnJump;
        playerStateMachine.animatorController.SetBool("Grounded", false);
        playerStateMachine.animatorController.SetBool("Braking", false);
        playerStateMachine.collisionCheck.EnableGroundSensors();
        playerStateMachine.forceReciever.verticalVelocity = 0f;
        playerStateMachine.animatorController.speed = 1f;
        if (playerStateMachine.animatorController != null)
        {
            playerStateMachine.animatorController.SetTrigger("Roll");
        }
    }

    public override void Tick(float deltaTime)
    {
        
    }
    public override void FixedTick(float fixedDeltaTime)
    {
            CollisionCheck collision = playerStateMachine.collisionCheck;
            collision.UpdateHitbox(playerStateMachine.characterGameObject.transform.position);

            // Current-position check.
            collision.RefreshSensors(Vector2.zero);

            if (!collision.isGrounded)
            {
                DetachFromSurface();
                playerStateMachine.SwitchState(new PlayerAirState(playerStateMachine));
                return;
            }

            // Require momentum to stay attached in two cases: a true overhang
            // (gravity pulls you away from the surface, e.g. the top of a
            // loop), or terrain steeper than maxWalkableAngle (e.g. a near-
            // vertical wall you've slowed almost to a stop on - rather than
            // let the character crawl/clip along the wall face at ~0 speed,
            // it falls away like it would in real life). Ordinary half-pipe/
            // hillside slopes below that angle always stay attached
            // regardless of speed, since gravity there pulls you along the
            // surface, not off it.
            float slopeAngle = Vector2.Angle(Vector2.up, collision.SurfaceNormal);
            bool isOverhang = Vector2.Dot(Vector2.down, collision.SurfaceNormal) > 0f;
            bool isTooSteepToStick = slopeAngle > playerStateMachine.maxWalkableAngle;
            bool requiresMomentum = isOverhang || isTooSteepToStick;

            if (requiresMomentum && Mathf.Abs(playerStateMachine.groundSpeed) < playerStateMachine.minSpeedToStick)
            {
                DetachFromSurface();
                playerStateMachine.SwitchState(new PlayerAirState(playerStateMachine));
                return;
            }

            Vector2 normal = collision.SurfaceNormal;
            Vector2 tangent = Vector2.Perpendicular(normal);

            if (Vector2.Dot(tangent, playerStateMachine.characterGameObject.transform.right) < 0f)
            {
                tangent = -tangent;
            }

            Vector2 input = CalculateMovement2D();


            UpdateGroundSpeed(input.x, tangent, fixedDeltaTime);
            playerStateMachine.UpdateRunAnimationSpeed();

            // Face the direction of actual momentum, not the direction currently pressed.
            playerStateMachine.UpdateMovementSprite(playerStateMachine.groundSpeed);


            Vector2 rollingVelocity = tangent * playerStateMachine.groundSpeed;
            rollingVelocity.x = Mathf.Clamp(
                rollingVelocity.x,
                -playerStateMachine.RollXSpeedCap,
                playerStateMachine.RollXSpeedCap);

            Vector2 intendedDisplacement = rollingVelocity * fixedDeltaTime;
            // Update the ground mode first.
            collision.RefreshSensors(intendedDisplacement);

            // Get current-frame push information before reading it.
            collision.RefreshPushSensors(intendedDisplacement);
            // A horizontal ray pointing into the current supporting wall // should not stop surface movement.
            bool leftIsGroundSupport = collision.isGrounded && collision.CurrentSurfaceState == CollisionCheck.SurfaceState.WALL_L;

            bool rightIsGroundSupport = collision.isGrounded && collision.CurrentSurfaceState == CollisionCheck.SurfaceState.WALL_R;

            bool displacementWasClamped = false;

            if (intendedDisplacement.x > 0f && collision.IsTouchingWallRight && !rightIsGroundSupport && collision.PushDistanceRight < intendedDisplacement.x)
            {
                intendedDisplacement.x = collision.PushDistanceRight;
                playerStateMachine.groundSpeed = 0f;
                displacementWasClamped = true;
            }
            else if (intendedDisplacement.x < 0f && collision.IsTouchingWallLeft && !leftIsGroundSupport && collision.PushDistanceLeft < -intendedDisplacement.x)
            {
                intendedDisplacement.x = -collision.PushDistanceLeft;
                playerStateMachine.groundSpeed = 0f;
                displacementWasClamped = true;
            }

            // If an actual obstacle changed the destination,
            // refresh the ground sensors using the corrected displacement.
            if (displacementWasClamped)
            {
                collision.RefreshSensors(intendedDisplacement);
            }

            if (!collision.isGrounded)
            {
                // The predicted position might have landed in a tiny collider
                // seam or just beyond the edge of one ray.
                collision.RefreshSensors(Vector2.zero);
                // Only detach if the fallback also failed.
                if (!collision.isGrounded)
                {
                    MoveInPhysicsStep(rollingVelocity, fixedDeltaTime);

                    DetachFromSurface();

                    playerStateMachine.SwitchState(new PlayerAirState(playerStateMachine));

                    return;
                }
            }

            SensorContact ground = collision.PrimaryGroundSensor;

            float snapAmount =
                ground.signedDistance - collision.RollingSurfaceOffset;

            Vector2 snapCorrection =
                ground.castDirection * snapAmount;

            Vector2 finalDisplacement =
                intendedDisplacement + snapCorrection;

            MoveInPhysicsStep(finalDisplacement / fixedDeltaTime, fixedDeltaTime);
            AlignToSurface(fixedDeltaTime);
    }

    private Vector2 CalculateMovement2D()
    {
        // Read raw input and clamp so diagonal/analog never exceeds magnitude 1.
        Vector2 input = playerStateMachine.inputReader.MovementValueX;
        input = Vector2.ClampMagnitude(input, 1f);

        return Vector2.right * input.x;
    }

    private void UpdateGroundSpeed(float input, Vector2 surfaceTangent, float fixedDeltaTime)
    {
        float oldSpeed = playerStateMachine.groundSpeed;
        bool isReversing = input != 0f
            && oldSpeed != 0f
            && Mathf.Sign(oldSpeed) != Mathf.Sign(input);

        // Rolling never accelerates. Opposite input adds braking to roll friction.
        float deceleration = playerStateMachine.RollFriction;
        if (isReversing)
        {
            deceleration += playerStateMachine.RollDeceleration;
        }

        playerStateMachine.groundSpeed = Mathf.MoveTowards(
            oldSpeed,
            0f,
            deceleration * fixedDeltaTime);

        bool reachedZero = oldSpeed != 0f && playerStateMachine.groundSpeed == 0f;
        if (reachedZero && Mathf.Abs(oldSpeed) < playerStateMachine.RollStopThreshold)
        {
            float direction = isReversing ? Mathf.Sign(input) : -Mathf.Sign(oldSpeed);
            playerStateMachine.groundSpeed = 0.5f * direction;
        }

        Vector2 gravity = Vector2.down
            * playerStateMachine.gravity
            * playerStateMachine.RollSlopeGravityMultiplier;
        float slopeAcceleration = Vector2.Dot(gravity, surfaceTangent);

        // Rolling gains or loses speed from gravity along the current surface.
        playerStateMachine.groundSpeed += slopeAcceleration * fixedDeltaTime;
    }

    private void AlignToSurface(float deltaTime)
    {
        Transform characterTransform = playerStateMachine.characterGameObject.transform;
        Quaternion targetRotation = Quaternion.FromToRotation(
            characterTransform.up,
            playerStateMachine.collisionCheck.SurfaceNormal) * characterTransform.rotation;

        Quaternion nextRotation = Quaternion.RotateTowards(
            characterTransform.rotation,
            targetRotation,
            playerStateMachine.SurfaceRotationSpeed * deltaTime);

        Rigidbody2D rigidbody = playerStateMachine.rb;
        if (rigidbody != null)
        {
            rigidbody.MoveRotation(nextRotation.eulerAngles.z);
            if (rigidbody.transform != characterTransform)
            {
                characterTransform.rotation = nextRotation;
            }

            return;
        }

        characterTransform.rotation = nextRotation;
    }


    private void DetachFromSurface()
    {
        Vector2 normal = playerStateMachine.collisionCheck.SurfaceNormal;
        Vector2 tangent = Vector2.Perpendicular(normal);
        if (Vector2.Dot(tangent, playerStateMachine.characterGameObject.transform.right) < 0f)
        {
            tangent = -tangent;
        }

        float outwardForce = playerStateMachine.collisionCheck.CurrentSurfaceState == CollisionCheck.SurfaceState.Floor ? 0f : playerStateMachine.detachForce;
        
        Vector2 detachVelocity = tangent * playerStateMachine.groundSpeed + normal * outwardForce;
        playerStateMachine.forceReciever.SetImpact(detachVelocity);
        playerStateMachine.airborneHorizontalVelocity = Vector2.zero;

        bool leavingFloor = playerStateMachine.collisionCheck.CurrentSurfaceState == CollisionCheck.SurfaceState.Floor;

        if (!leavingFloor)
        {
            playerStateMachine.LockControlsAfterSlopeSlip();
        }

        playerStateMachine.detachTimer = leavingFloor ? 0f : playerStateMachine.detachDuration;
    }

    private void OnJump()
    {
        playerStateMachine.SwitchState(new PlayerJumpState(playerStateMachine));
    }
        public override void Exit()
    {
         playerStateMachine.inputReader.JumpPressedEvent -= OnJump;
         playerStateMachine.animatorController.SetBool("Braking", false);
         //playerStateMachine.inputReader.JumpReleaseEvent -= OnJumpRelease;
    }

}
