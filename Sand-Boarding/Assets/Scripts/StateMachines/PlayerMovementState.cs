using System;
using UnityEngine;

public class PlayerMovementState : PlayerBaseState
{

    private float lastgroundSpeed;
    private bool runToRollTransition = false;
    private Vector2 lookInput;
    public PlayerMovementState(PlayerStateMachine playerStateMachine) : base(playerStateMachine)
    {
    }

    public override void Enter()
    {
        playerStateMachine.isBall = false;
        playerStateMachine.inputReader.JumpPressedEvent += OnJumpOrSpin;
        playerStateMachine.animatorController.SetBool("Grounded", true);
        playerStateMachine.animatorController.SetBool("Braking", false);
        //playerStateMachine.inputReader.JumpReleaseEvent += OnJumpRelease

        playerStateMachine.collisionCheck.EnableGroundSensors();
        playerStateMachine.forceReciever.verticalVelocity = 0f;

        
    }

    public override void Exit()
    {
         playerStateMachine.inputReader.JumpPressedEvent -= OnJumpOrSpin;
         playerStateMachine.animatorController.SetBool("Braking", false);
         //playerStateMachine.inputReader.JumpReleaseEvent -= OnJumpRelease;
    }

    public override void FixedTick(float fixedDeltaTime)
    {
            CollisionCheck collision = playerStateMachine.collisionCheck;
            collision.UpdateHitbox(playerStateMachine.characterGameObject.transform.position);


            // Current-position check.
            collision.RefreshSensors(Vector2.zero);

            // if(playerStateMachine.groundSpeed == 0f)
            // {
            //     playerStateMachine.SwitchState(new PlayerSpinDashState(playerStateMachine));
            //     return;
            // }

            if (!collision.isGrounded)
            {
                Debug.Log("Switch to falling, this is the last ground speed: " + lastgroundSpeed);
                DetachFromSurface();
                playerStateMachine.SwitchState(new PlayerAirState(playerStateMachine));
                return;
            }

            lookInput = playerStateMachine.inputReader.MovementValueY;
            runToRollTransition = Mathf.Abs(playerStateMachine.groundSpeed) >= playerStateMachine.minSpeedToRoll && lookInput.y < -0.01f;
            if(runToRollTransition)
            {
                Debug.Log("Switch to rolling");
                playerStateMachine.SwitchState(new PlayerRollingState(playerStateMachine));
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

            bool isBraking = input.x != 0f && playerStateMachine.groundSpeed != 0f && Mathf.Sign(playerStateMachine.groundSpeed) != Mathf.Sign(input.x)
                && Mathf.Abs(playerStateMachine.groundSpeed) >= playerStateMachine.TopSpeed;

            playerStateMachine.animatorController.SetBool("Braking", isBraking);

            UpdateGroundSpeed(input.x, tangent, fixedDeltaTime);
            UpdateLookAnimation();
            playerStateMachine.UpdateRunAnimationSpeed();


            if(playerStateMachine.animatorController != null)
            {
                playerStateMachine.animatorController.SetBool("IsMoving", Mathf.Abs(playerStateMachine.groundSpeed) > 0.01f);
            }

            // Face the direction of actual momentum, not the direction currently pressed.
            playerStateMachine.UpdateMovementSprite(playerStateMachine.groundSpeed);

            if (playerStateMachine.animatorController != null)
            {
                playerStateMachine.animatorController.SetFloat("Speed", Mathf.Abs(playerStateMachine.groundSpeed));
            }


            Vector2 intendedDisplacement = tangent * playerStateMachine.groundSpeed * fixedDeltaTime;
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
                    MoveInPhysicsStep(tangent * playerStateMachine.groundSpeed, fixedDeltaTime);

                    DetachFromSurface();

                    playerStateMachine.SwitchState(new PlayerAirState(playerStateMachine));

                    return;
                }
            }

            SensorContact ground = collision.PrimaryGroundSensor;

            float snapAmount =
                ground.signedDistance - collision.SurfaceOffset;

            Vector2 snapCorrection =
                ground.castDirection * snapAmount;

            Vector2 finalDisplacement =
                intendedDisplacement + snapCorrection;

            MoveInPhysicsStep(finalDisplacement / fixedDeltaTime, fixedDeltaTime);

            AlignToSurface(fixedDeltaTime);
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

        playerStateMachine.detachTimer = leavingFloor ? 0f : playerStateMachine.detachDuration;
    }

    public override void Tick(float deltaTime)
    {
    }

    private void UpdateLookAnimation()
    {
        Vector2 lookInput = playerStateMachine.inputReader.MovementValueY;
        bool isStationary = Mathf.Abs(playerStateMachine.groundSpeed) <= 0.01f;
        bool lookingUp = isStationary && lookInput.y > 0.01f;
        bool lookingDown = isStationary && lookInput.y < -0.01f;

        playerStateMachine.animatorController.SetBool("LookingUp", lookingUp);
        Debug.Log("player ground speed: " + playerStateMachine.groundSpeed + ", lookingUp: " + lookingUp);
        playerStateMachine.animatorController.SetBool("LookingDown", lookingDown);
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
        float inputDirection = Mathf.Sign(input);

        if (input != 0f)
        {
            bool isReversing = playerStateMachine.groundSpeed != 0f && Mathf.Sign(playerStateMachine.groundSpeed) != inputDirection;

            if (isReversing)
            {
                // Apply deceleration toward zero
                float oldSpeed = playerStateMachine.groundSpeed;

                playerStateMachine.groundSpeed = Mathf.MoveTowards(
                    playerStateMachine.groundSpeed,
                    0f,
                    playerStateMachine.Deceleration * fixedDeltaTime
                );

                // ⭐ Sonic Retro rule: if we crossed zero, snap to ±0.5
                if (Mathf.Sign(oldSpeed) != Mathf.Sign(playerStateMachine.groundSpeed))
                {
                    playerStateMachine.groundSpeed = 0.5f * inputDirection;
                }
            }
            else
            {
                // Do not pull downhill momentum back toward TopSpeed when input
                // is held in the same direction.
                float targetSpeed = inputDirection * Mathf.Max(
                    Mathf.Abs(playerStateMachine.groundSpeed),
                    Mathf.Abs(input) * playerStateMachine.TopSpeed);

                playerStateMachine.groundSpeed = Mathf.MoveTowards(
                    playerStateMachine.groundSpeed,
                    targetSpeed,
                    playerStateMachine.Acceleration * fixedDeltaTime
                );
            }
        }
        else
        {
            // No input → friction toward zero
            playerStateMachine.groundSpeed = Mathf.MoveTowards(
                playerStateMachine.groundSpeed,
                0f,
                playerStateMachine.Friction * fixedDeltaTime
            );
        }


        // Apply slope acceleration AFTER accel/friction so it isn't immediately
        // overwritten by MoveTowards - this is what lets gravity actually speed
        // you up going downhill and slow you down going uphill.
        Vector2 gravity = Vector2.down * playerStateMachine.gravity * playerStateMachine.slopeGravityMultiplier;
        float slopeAcceleration = Vector2.Dot(gravity, surfaceTangent);
        bool shouldRemainStopped = Mathf.Abs(input) < 0.01f && Mathf.Abs(playerStateMachine.groundSpeed) < 1f && Mathf.Abs(slopeAcceleration) <= playerStateMachine.Friction;

        if (shouldRemainStopped)
        {
            playerStateMachine.groundSpeed = 0f;
        }
        else
        {
            playerStateMachine.groundSpeed += slopeAcceleration * fixedDeltaTime;
        }

        playerStateMachine.groundSpeed = Mathf.Clamp(
            playerStateMachine.groundSpeed,
            -playerStateMachine.maxMomentumSpeed,
            playerStateMachine.maxMomentumSpeed);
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

    

    private void OnJumpOrSpin()
    {
        if(playerStateMachine.groundSpeed == 0f && lookInput.y < -0.01f)
        {
            playerStateMachine.SwitchState(new PlayerSpinDashState(playerStateMachine));
            return;
        }
        else
        {

            playerStateMachine.SwitchState(new PlayerJumpState(playerStateMachine));
            return;
        }
    }


}
