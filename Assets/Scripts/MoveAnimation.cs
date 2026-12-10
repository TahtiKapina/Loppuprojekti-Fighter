using UnityEngine;
using UnityEngine.InputSystem;

public class MoveAnimation : MonoBehaviour
{
    [Header("Input")]
    [SerializeField] private InputActionAsset playerControlsAsset;
    [SerializeField] private int playerID = 1;

    [Header("Animation")]
    [SerializeField] private Animator animator;
    [SerializeField] private string facingLeftBool = "FacingLeft";
    [SerializeField] private string facingRightBool = "FacingRight";
    [SerializeField] private string movingBool = "Moving";
    [SerializeField] private string jumpingBool = "Jumping";
    [SerializeField] private string fallingBool = "InAir";
    [SerializeField] private string landingTrigger = "Landing";
    [SerializeField] private string moveBlendParameter = "MoveGround";
    [SerializeField] private string crouchingBool = "Crouching";
    [SerializeField] private string lookingUpBool = "LookingUp";
    [SerializeField, Min(0f)] private float movementDeadzone = 0.1f;
    [Tooltip("How far up the stick / how firmly W must be held to look up.")]
    [SerializeField, Range(0.1f, 1f)] private float lookUpThreshold = 0.5f;

    [SerializeField, Min(0.01f)] private float maxFallSpeedForBlend = 14f;
    [SerializeField, Min(0.01f)] private float maxRiseSpeedForBlend = 14f;

    [Header("Ledge Animation")]
    [SerializeField] private string ledgeHangFacingLeftState = "LedgeHangFacingLeft";
    [SerializeField] private string ledgeHangFacingRightState = "LedgeHangFacingRight";
    [SerializeField] private string ledgeExitState = "LedgeClimb";
    [SerializeField, Min(0f)] private float ledgeCrossFadeTime = 0.05f;
    [SerializeField] private string ledgeFallState = "InAir";

    [Header("Ledge Visual Offset")]
    [SerializeField] private Transform ledgeVisual;
    [SerializeField] private Vector2 ledgeVisualOffset = new Vector2(0.1f, -0.1f);

    private InputAction moveAction;
    private SceneTestMovement playerMovement;
    private Rigidbody2D playerRigidbody;

    private bool hasGroundState;
    private bool wasGrounded;

    private bool wasLedgeGrabbed;
    private bool wasVisualLedgeGrabbed;

    private string activeLedgeHangState;

    private Vector3 visualPositionBeforeLedge;
    private float visualLedgeSide;

    private void Awake()
    {
        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        playerMovement = GetComponent<SceneTestMovement>();
        playerRigidbody = GetComponent<Rigidbody2D>();

        if (playerMovement == null)
            Debug.LogError("SceneTestMovement was not found on this player.", this);

        if (playerRigidbody == null)
            Debug.LogError("Rigidbody2D was not found on this player.", this);

        if (playerControlsAsset == null)
        {
            Debug.LogError("Player Controls Asset is not assigned.", this);
            return;
        }

        string mapName = playerID == 1 ? "Player1" : "Player2";
        InputActionMap playerMap = playerControlsAsset.FindActionMap(mapName);

        if (playerMap == null)
        {
            Debug.LogError($"Could not find action map '{mapName}'.", this);
            return;
        }

        moveAction = playerMap.FindAction("Move");

        if (moveAction == null)
        {
            Debug.LogError($"Could not find 'Move' in action map '{mapName}'.", this);
            return;
        }

        playerMap.Enable();

        FindLedgeVisualForPlayer();
    }

    private void Update()
    {
        if (animator == null || playerMovement == null || playerRigidbody == null)
            return;

        float verticalVelocity = playerRigidbody.linearVelocity.y;

        // Treat upward motion as airborne even if the ground check still overlaps.
        bool isGrounded = playerMovement.IsGrounded && verticalVelocity <= 0.1f;

        Vector2 movement = moveAction != null
            ? moveAction.ReadValue<Vector2>()
            : Vector2.zero;

        bool isLedgeGrabbed = playerMovement.IsLedgeGrabbed;
        bool jumpedOffLedge = wasLedgeGrabbed && playerMovement.JumpPressed;

        if (playerMovement.IsAttackLocked)
            movement = Vector2.zero;

        if (isLedgeGrabbed)
            movement.x = 0f;

        bool directionLocked = playerMovement.IsJumpDirectionLocked;
        float horizontalInput = isLedgeGrabbed
            ? 0f
            : directionLocked
                ? playerMovement.PendingJumpDirection
                : Mathf.Clamp(movement.x, -1f, 1f);

        if (Mathf.Abs(horizontalInput) < movementDeadzone)
            horizontalInput = 0f;

        bool facingLeft = horizontalInput < 0f;
        bool facingRight = horizontalInput > 0f;
        bool jumping = !isGrounded && verticalVelocity > 0f;
        bool falling = !isLedgeGrabbed && !isGrounded && verticalVelocity <= 0f;

        // Look up: standing on the ground, holding up, not walking, not mid-dash.
        bool lookingUp = isGrounded
                         && movement.y > lookUpThreshold
                         && Mathf.Abs(movement.x) < movementDeadzone
                         && !playerMovement.IsCrouching
                         && !playerMovement.IsAttackLocked;

        if (playerMovement.JumpPressed)
        {
            if (isGrounded)
                animator.SetTrigger("JumpTrigger");
            else
                animator.SetTrigger("JumpInAirTrigger");

            playerMovement.JumpPressed = false;
        }

        animator.SetBool("IsGrounded", isGrounded);
        animator.SetBool(facingLeftBool, facingLeft);
        animator.SetBool(facingRightBool, facingRight);
        animator.SetBool(movingBool, facingLeft || facingRight);
        animator.SetBool(jumpingBool, jumping);
        animator.SetBool(fallingBool, falling);
        animator.SetBool(crouchingBool, playerMovement.IsCrouching);
        animator.SetBool(lookingUpBool, lookingUp);

        // Blend tree values: 0 = left, 0.5 = in place, 1 = right.
        animator.SetFloat(moveBlendParameter, (horizontalInput + 1f) * 0.5f);
        animator.SetFloat("Y_Velocity", playerRigidbody.linearVelocity.y);

        float verticalSpeed = playerRigidbody.linearVelocity.y;
        float jumpBlend = Mathf.InverseLerp(
            -maxFallSpeedForBlend,
            maxRiseSpeedForBlend,
            verticalSpeed);

        animator.SetFloat("VerticalSpeed", jumpBlend);

        if (hasGroundState && !wasGrounded && isGrounded)
            animator.SetTrigger(landingTrigger);

        wasGrounded = isGrounded;
        hasGroundState = true;

        if (playerMovement.IsLedgeGrabbed)
        {
            if (!wasLedgeGrabbed)
            {
                string baseStateName = playerMovement.IsFacingRight
                    ? ledgeHangFacingRightState
                    : ledgeHangFacingLeftState;

                string playerStateName = $"{baseStateName}_P{playerID}";
                activeLedgeHangState = animator.HasState(
                    0,
                    Animator.StringToHash(playerStateName))
                        ? playerStateName
                        : baseStateName;

                if (string.IsNullOrWhiteSpace(activeLedgeHangState) ||
                    !animator.HasState(0, Animator.StringToHash(activeLedgeHangState)))
                {
                    Debug.LogWarning(
                        $"Ledge Animator state '{activeLedgeHangState}' was not found on '{animator.name}'.",
                        this);
                }

                wasLedgeGrabbed = true;
            }

            PlayLedgeState(activeLedgeHangState);

            if (!wasVisualLedgeGrabbed)
            {
                visualPositionBeforeLedge = ledgeVisual.position;
                visualLedgeSide = playerMovement.IsFacingRight ? 1f : -1f;
                wasVisualLedgeGrabbed = true;
            }

            Vector3 targetPosition = visualPositionBeforeLedge + (Vector3)ledgeVisualOffset * visualLedgeSide;
            ledgeVisual.position = Vector3.Lerp(ledgeVisual.position, targetPosition, Time.deltaTime * 10f);
            return;
        }

        if (wasLedgeGrabbed)
        {
            wasLedgeGrabbed = false;
            activeLedgeHangState = null;

            if (!jumpedOffLedge)
                PlayLedgeFallState();
        }

        if (wasVisualLedgeGrabbed)
        {
            wasVisualLedgeGrabbed = false;
            ledgeVisual.localPosition = Vector3.zero;
        }
    }

    private void LateUpdate()
    {
        if (ledgeVisual == null || playerMovement == null)
            return;

        bool isLedgeGrabbed = playerMovement.IsLedgeGrabbed;

        if (isLedgeGrabbed && !wasVisualLedgeGrabbed)
        {
            visualPositionBeforeLedge = ledgeVisual.localPosition;
            visualLedgeSide = playerMovement.IsFacingRight ? 1f : -1f;
            wasVisualLedgeGrabbed = true;
        }

        if (isLedgeGrabbed)
        {
            Vector3 offset = new Vector3(
                visualLedgeSide * ledgeVisualOffset.x,
                ledgeVisualOffset.y,
                0f);

            ledgeVisual.localPosition = visualPositionBeforeLedge + offset;
        }
        else if (wasVisualLedgeGrabbed)
        {
            ledgeVisual.localPosition = visualPositionBeforeLedge;
            wasVisualLedgeGrabbed = false;
        }
    }

    private void OnDisable()
    {
        if (animator == null)
            return;

        animator.SetBool(facingLeftBool, false);
        animator.SetBool(facingRightBool, false);
        animator.SetBool(movingBool, false);
        animator.SetBool(jumpingBool, false);
        animator.SetBool(fallingBool, false);
        animator.SetBool(lookingUpBool, false);
        animator.ResetTrigger(landingTrigger);
    }

    private void PlayLedgeState(string stateName)
    {
        if (string.IsNullOrWhiteSpace(stateName))
            return;

        int stateHash = Animator.StringToHash(stateName);
        if (!animator.HasState(0, stateHash))
            return;

        AnimatorStateInfo currentState = animator.GetCurrentAnimatorStateInfo(0);
        float normalizedTime = currentState.IsName(stateName)
            ? currentState.normalizedTime
            : 0f;

        animator.Play(stateHash, 0, normalizedTime);
    }

    private void PlayLedgeFallState()
    {
        string playerStateName = $"{ledgeFallState}_P{playerID}";
        int playerStateHash = Animator.StringToHash(playerStateName);

        string stateName = animator.HasState(0, playerStateHash)
            ? playerStateName
            : ledgeFallState;

        int stateHash = Animator.StringToHash(stateName);

        if (string.IsNullOrWhiteSpace(stateName) || !animator.HasState(0, stateHash))
        {
            Debug.LogWarning($"Falling Animator state '{stateName}' was not found.", this);
            return;
        }

        animator.Play(stateHash, 0, 0f);
    }

    private void FindLedgeVisualForPlayer()
    {
        string expectedName = $"LedgeVisual_P{playerID}";

        foreach (Transform child in GetComponentsInChildren<Transform>(true))
        {
            if (child != transform && child.name == expectedName)
            {
                ledgeVisual = child;
                return;
            }
        }

        Debug.LogWarning($"Could not find '{expectedName}' under '{name}'.", this);
    }
}