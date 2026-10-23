using System;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using NUnit.Framework;
using NUnit.Framework.Interfaces;
using UnityEngine;
using UnityEngine.InputSystem;

public class InputReader : MonoBehaviour, PlayerControls.IControlsActions
{

    private Vector2 movementValueX;
    private Vector2 movementValueY;
    public Vector2 MovementValueX => playerStateMachine != null && playerStateMachine.AreControlsLocked
        ? Vector2.zero
        : movementValueX;
    public Vector2 MovementValueY => playerStateMachine != null && playerStateMachine.AreControlsLocked
        ? Vector2.zero
        : movementValueY;
    public bool pressedJumpButton {get; private set;}
    public event Action JumpPressedEvent;
    public event Action JumpReleaseEvent;
    private PlayerControls playerControls;
    [SerializeField] private PlayerStateMachine playerStateMachine;

    void Start()
    {
        playerControls = new PlayerControls();
        playerControls.Controls.SetCallbacks(this);

        playerControls.Controls.Enable();
    }
    public void OnDownRotation(InputAction.CallbackContext context)
    {
        throw new NotImplementedException();
    }

    public void OnJump(InputAction.CallbackContext context)
    {
        if(context.performed && (playerStateMachine == null || !playerStateMachine.AreControlsLocked))
        {
            JumpPressedEvent?.Invoke();
        }

        if(context.canceled && (playerStateMachine == null || !playerStateMachine.AreControlsLocked))
        {
            JumpReleaseEvent?.Invoke();
        }
    }

    public void OnPause(InputAction.CallbackContext context)
    {
        throw new NotImplementedException();
    }

    public void OnSpeedUpSlowDown(InputAction.CallbackContext context)
    {
        movementValueX = context.ReadValue<Vector2>();
        Debug.Log("Current Movment value " + MovementValueX);
    }

    public void OnLookingUpLookingDown(InputAction.CallbackContext context)
    {
        movementValueY = context.ReadValue<Vector2>();
        Debug.Log("Current Movment value " + MovementValueY);
    }
}
