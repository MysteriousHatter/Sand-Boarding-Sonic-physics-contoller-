using UnityEngine;

public class LoopLayerSwitcher : MonoBehaviour
{
    public BoxCollider2D coll; // The test object’s collider
    public CollisionCheck playerCollision; // Reference to Sonic’s CollisionCheck
    [SerializeField] private PlayerStateMachine playerStateMachine;
    [SerializeField] EdgeCollider2D rightHalf;
    [SerializeField] EdgeCollider2D leftHalf;

    [SerializeField] float boundsX;

    private bool wasColliding = true;

    void FixedUpdate()
    {
        foreach (var hit in playerCollision.triggersThisFrame)
        {
            if(!playerCollision.triggersLastFrame.Contains(hit))
            {
                OnEnter(hit);
            }
            else
            {
                OnStay(hit);
            }
        }

        foreach (var hit in playerCollision.triggersLastFrame)
        {
            if(!playerCollision.triggersThisFrame.Contains(hit))
            {
                OnExit(hit);
            }
        }

        (playerCollision.triggersLastFrame, playerCollision.triggersThisFrame) = (playerCollision.triggersThisFrame, playerCollision.triggersLastFrame);
    }

    private void OnEnter(Collider2D col)
    {
        // Example: entering loop zone
        rightHalf.enabled = true;
        leftHalf.enabled = true;
    }

    private void OnStay(Collider2D col)
    {
        // Example: staying inside loop zone
        rightHalf.enabled = true;
        leftHalf.enabled = true;
    }

    private void OnExit(Collider2D col)
    {
        // Example: exiting loop zone → choose side based on speed
        bool rightSideActive = playerStateMachine.groundSpeed < 0f;

        rightHalf.enabled = rightSideActive;
        leftHalf.enabled = !rightSideActive;
    }

}
