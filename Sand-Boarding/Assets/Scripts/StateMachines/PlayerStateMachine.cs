using UnityEngine;

public class PlayerStateMachine : StateMachine
{
    [field: SerializeField, Tooltip("Input Reader component that provides movement and jump input.")]
    public InputReader inputReader { get; private set; }
    [field: SerializeField, Tooltip("Movement speed setting for free-look mode; currently not used by the player state machine.")]
    public float FreeLookMovementSpeed { get; private set; }
    [field: SerializeField, Tooltip("Rotation damping setting for free-look mode; currently not used by the player state machine.")]
    public float RotationDamping { get; private set; }
    [field: SerializeField, Tooltip("Initial upward velocity applied when the player jumps.")]
    public float jumpForce { get; private set; }
    [field: SerializeField, Tooltip("Maximum upward velocity after the jump button is released; lowering this shortens the jump.")]
    public float jumpReleaseCap;
    [field: SerializeField, Tooltip("Maximum speed at which the character rotates to align with the ground surface.")]
    public float SurfaceRotationSpeed { get; private set; } = 720f;
    [field: SerializeField, Tooltip("Character GameObject whose position and rotation are controlled by this state machine.")]
    public GameObject characterGameObject;
    [Header("Character Sprite")]
    [SerializeField, Tooltip("Sprite Renderer flipped to face the character's direction of movement.")]
    private SpriteRenderer characterSpriteRenderer;
    [SerializeField, Tooltip("Enable if the sprite's artwork faces left by default.")]
    private bool movingSpriteFacesLeft = true;
    [SerializeField, Min(1f), Tooltip("Maximum Animator playback speed reached when ground speed reaches Top Speed.")]
    private float maxRunAnimationSpeed = 1.5f;
    [Tooltip("Animator whose movement and grounded parameters are updated by the state machine.")]
    public Animator animatorController;
    public CollisionCheck collisionCheck => GetComponentInChildren<CollisionCheck>();
    [HideInInspector] public Vector2 Velocity;
    [HideInInspector] public bool jumpReleasd;
    public ForceReciever forceReciever => GetComponentInChildren<ForceReciever>();
    public PhysicsCheck physicsCheck => GetComponentInChildren<PhysicsCheck>();
    public Rigidbody2D rb => GetComponentInChildren<Rigidbody2D>();


    [Header("Ground Movement")]
    [field: SerializeField, Min(0f), Tooltip("Target ground speed reached while holding movement input. Slope momentum can carry the player faster.")]
    public float TopSpeed { get; private set; } = 18f;
    [field: SerializeField, Min(0f), Tooltip("How quickly the player speeds up when moving with the input direction.")]
    public float Acceleration { get; private set; } = 35f;
    [field: SerializeField, Min(0f), Tooltip("How quickly the player slows down when holding the opposite direction.")]
    public float Deceleration { get; private set; } = 20f;
    [field: SerializeField, Min(0f), Tooltip("How quickly the player slows to a stop when no movement input is held.")]
    public float Friction { get; private set; } = 20f;
    [field: SerializeField, Tooltip("Downward gravity strength, also used to accelerate or slow ground movement along slopes.")]
    public float gravity { get; private set; }
    [SerializeField, Tooltip("Scales gravity's effect on ground speed along slopes. Higher values increase downhill acceleration and uphill slowdown.")]
    public float slopeGravityMultiplier = 1.5f;
    [field: SerializeField, Min(0f), Tooltip("Maximum downward speed while airborne; gravity will not accelerate the player beyond this.")]
    public float MaxFallSpeed { get; private set; } = 30f;
    [SerializeField, Tooltip("Intended strength of horizontal movement input while airborne; currently not used by the player state machine.")]
    public float airControl = 0.75f;
    [SerializeField, Tooltip("Base launch speed for a Spin Dash before its charge bonus is added.")]
    public float baseSpinDashSpeed = 150f;
    [SerializeField, Tooltip("Minimum ground speed needed to stay attached to overhangs or surfaces steeper than the walkable angle.")]
    public float minSpeedToStick = 3f;
    [SerializeField, Range(0f, 180f), Tooltip("Steepest surface angle, measured from horizontal, that the player can stand on without momentum.")]
    public float maxWalkableAngle = 75f;
    [HideInInspector] public float groundSpeed;
    [HideInInspector] public Vector2 airborneHorizontalVelocity;
    [Tooltip("Maximum absolute ground speed while running, including speed gained from slopes.")]
    public float maxMomentumSpeed = 40f;
    [SerializeField, Min(0f), Tooltip("Radius setting for nearby gameplay trigger checks; currently not used by the player state machine.")]
    private float triggerCheckRadius = 1f;
    public float TriggerCheckRadius => triggerCheckRadius;

    [SerializeField, Tooltip("Intended extra separation distance from a surface when detaching; currently unused.")]
    public float detachDistance = 0.05f;
    [SerializeField, Tooltip("Outward force applied when detaching from a wall or ceiling.")]
    public float detachForce = 2f;
    [SerializeField, Tooltip("How long the detach flag stays active after leaving a wall or ceiling.")]
    public float detachDuration = 0.1f;
    [SerializeField, Min(0f), Tooltip("How long ground sensors remain disabled after leaving a surface while detached.")]
    public float airGroundSensorDisableDuration = 2f;
    [HideInInspector] public float airGroundSensorDisableTimer;
    [Header("Slip / Fall")]
    [SerializeField, Min(0f), Tooltip("How long movement controls stay locked after slipping off a slope.")]
    public float slipControlLockDuration = 0.5f;
    private float slipControlLockTimer;
    public bool AreControlsLocked => slipControlLockTimer > 0f;
    [SerializeField, Tooltip("Minimum ground speed required to enter rolling when pressing down.")]
    public float minSpeedToRoll = 5f;
    [Header("Rolling")]
    [SerializeField, Min(0f), Tooltip("How quickly rolling slows down when no direction is held.")]
    public float RollFriction = 8f;
    [SerializeField, Min(0f), Tooltip("Additional braking applied while holding the direction opposite to the roll.")]
    public float RollDeceleration = 10f;
    [SerializeField, Min(0f), Tooltip("Scales gravity's effect on rolling speed along slopes.")]
    public float RollSlopeGravityMultiplier = 2f;
    [SerializeField, Min(0f), Tooltip("If rolling speed falls below this value as it reaches zero, give it a small nudge instead of stopping.")]
    public float RollStopThreshold = 38f;
    [SerializeField, Min(0f), Tooltip("Maximum horizontal component of velocity while rolling.")]
    public float RollXSpeedCap = 16f;

    public float detachTimer;
    public bool isBall;


    //public Transform MainCameraTransform {get; private set;}
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        //MainCameraTransform = Camera.main.transform;
        SwitchState(new PlayerMovementState(this));
    }

    protected override void FixedUpdate()
    {
        base.FixedUpdate();

        
        if (detachTimer > 0f)
        {
            detachTimer -= Time.fixedDeltaTime;
        }

        if (slipControlLockTimer > 0f)
        {
            slipControlLockTimer = Mathf.Max(0f, slipControlLockTimer - Time.fixedDeltaTime);
        }
    }

    public void LockControlsAfterSlopeSlip()
    {
        slipControlLockTimer = Mathf.Max(slipControlLockTimer, slipControlLockDuration);
    }

    public void UpdateMovementSprite(float horizontalInput)
    {
        if (characterSpriteRenderer == null || Mathf.Abs(horizontalInput) < 0.01f)
        {
            return;
        }

        characterSpriteRenderer.flipX = (horizontalInput < 0.5f) != movingSpriteFacesLeft;
    }

    public float GetFacingDirection()
    {
        if (characterSpriteRenderer == null)
        {
            return 1f;
        }

        return characterSpriteRenderer.flipX == movingSpriteFacesLeft ? 1f : -1f;
    }

    public void UpdateRunAnimationSpeed()
    {
        if (animatorController == null)
        {
            return;
        }

        float speedRatio = TopSpeed > 0f ? Mathf.Clamp01(Mathf.Abs(groundSpeed) / TopSpeed) : 0f;

        animatorController.speed = Mathf.Lerp(1f, maxRunAnimationSpeed, speedRatio);
    }

}
