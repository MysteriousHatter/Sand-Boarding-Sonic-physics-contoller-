using System;
using UnityEngine;

public class PlayerSpinDashState : PlayerBaseState
{

    private float spinChargeLevel;
    private Vector2 lookInput;
    public PlayerSpinDashState(PlayerStateMachine playerStateMachine) : base(playerStateMachine)
    {
    }

    public override void Enter()
    {
        spinChargeLevel = 0f;
        playerStateMachine.isBall = true;
        playerStateMachine.inputReader.JumpPressedEvent += SpinCharge;
        if (playerStateMachine.animatorController != null)
        {
            playerStateMachine.animatorController.SetTrigger("Spin");
        }
    }

    public override void Tick(float deltaTime)
    {
        ApplySpinDashDrag(deltaTime);
        lookInput = playerStateMachine.inputReader.MovementValueY;
        if(lookInput.y > -0.01f)
        {
            Debug.Log("Spin dash activated!");
            float launchSpeed = (playerStateMachine.baseSpinDashSpeed + Mathf.Floor(spinChargeLevel / 2f))
                * playerStateMachine.GetFacingDirection();
            

            playerStateMachine.groundSpeed = launchSpeed;

            playerStateMachine.animatorController.SetTrigger("Roll");

            playerStateMachine.SwitchState(new PlayerRollingState(playerStateMachine));
            return;
        }
    }

    public override void FixedTick(float fixedDeltaTime)
    {
        
    }
    public override void Exit()
    {
        playerStateMachine.inputReader.JumpPressedEvent -= SpinCharge;
    }

    private void ApplySpinDashDrag(float deltaTime)
    {
        // integer division ignoring remainder
        float div = Mathf.Floor(spinChargeLevel / 0.125f);

        float drag = div / 256f;

        spinChargeLevel -= drag * deltaTime;

        spinChargeLevel = Mathf.Max(spinChargeLevel, 0f);
    }
    private void SpinCharge()
    {
        spinChargeLevel = Mathf.Min(spinChargeLevel + 2f, 8f);
        Debug.Log("Spin charge level: " + spinChargeLevel);
        playerStateMachine.animatorController.SetTrigger("Charge");

    }


}
