using UnityEngine;

public class PlayerJumpState : PlayerBaseState
{
    private Vector2 surfaceNormal;

    public PlayerJumpState(PlayerStateMachine playerStateMachine) : base(playerStateMachine)
    {
    }

    public override void Enter()
    {
        playerStateMachine.isBall = true;
        playerStateMachine.inputReader.JumpReleaseEvent += OnJumpReleased;
        // PlayerJumpState.Enter()
        playerStateMachine.animatorController.SetBool("Grounded", false);
        playerStateMachine.animatorController.speed = 1f;
        if (playerStateMachine.animatorController != null)
        {
            playerStateMachine.animatorController.SetTrigger("Jump");
        }

        surfaceNormal = playerStateMachine.collisionCheck.SurfaceNormal;

        Vector2 surfaceTangent = Vector2.Perpendicular(surfaceNormal).normalized;
        if (Vector2.Dot(surfaceTangent, playerStateMachine.characterGameObject.transform.right) < 0f)
        {
            surfaceTangent = -surfaceTangent;
        }

        // Preserve the velocity built up while grounded; jump force is added separately.
        playerStateMachine.airborneHorizontalVelocity = surfaceTangent * playerStateMachine.groundSpeed;
        playerStateMachine.collisionCheck.EnableCeilingSensors();
        playerStateMachine.forceReciever.Jump(
            playerStateMachine.jumpForce + playerStateMachine.gravity * Time.fixedDeltaTime);
    }

    public override void Tick(float deltaTime)
    {
    }

    public override void FixedTick(float fixedDeltaTime)
    {
        //playerStateMachine.collisionCheck.RefreshSensors();

        Vector2 tangentMovement = playerStateMachine.airborneHorizontalVelocity;

        if (playerStateMachine.jumpReleasd)
        {
            if(playerStateMachine.forceReciever.verticalVelocity > playerStateMachine.jumpReleaseCap)
            {
                playerStateMachine.forceReciever.verticalVelocity = playerStateMachine.jumpReleaseCap;
            }

            playerStateMachine.jumpReleasd = false;
        }

        playerStateMachine.forceReciever.verticalVelocity += (-playerStateMachine.gravity) * fixedDeltaTime;

        float upwardDistanceThisFrame = playerStateMachine.forceReciever.verticalVelocity * fixedDeltaTime;

        if (upwardDistanceThisFrame > 0f  && playerStateMachine.collisionCheck.CeilingDistance <= upwardDistanceThisFrame)
        {
            playerStateMachine.forceReciever.verticalVelocity = 0f;
            playerStateMachine.collisionCheck.EnableGroundSensors();
        }

        Vector2 finalMovement = tangentMovement
            + surfaceNormal * playerStateMachine.forceReciever.verticalVelocity;

        CollisionCheck collision = playerStateMachine.collisionCheck;
        Vector2 intendedDisplacement = finalMovement * fixedDeltaTime;
        collision.RefreshPushSensors(intendedDisplacement);

        bool wallAhead =
            (intendedDisplacement.x > 0f && collision.IsTouchingWallRight) ||
            (intendedDisplacement.x < 0f && collision.IsTouchingWallLeft);

        if (wallAhead)
        {
            finalMovement.x = 0f;
            tangentMovement = Vector2.zero;
            playerStateMachine.airborneHorizontalVelocity = Vector2.zero;
        }

        MoveInPhysicsStep(finalMovement, fixedDeltaTime);

        // Rising → Falling transition
        if (playerStateMachine.forceReciever.verticalVelocity <= 0f)
        {
            Debug.Log("Switch to falling");
            playerStateMachine.SwitchState(new PlayerAirState(playerStateMachine));
            return;
        }
    }

    private void OnJumpReleased()
    {
        // Optional: store the release flag
        playerStateMachine.jumpReleasd = true;
    }

    public override void Exit()
    {
        playerStateMachine.inputReader.JumpReleaseEvent -= OnJumpReleased;
    }
}
