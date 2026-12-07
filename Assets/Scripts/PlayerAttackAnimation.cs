using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Chooses an attack from the *timing* and direction of the player's inputs,
/// then plays the matching Animator state directly (no triggers / conditions needed).
///
/// Ground:  direction + attack pressed together  -> Tilt
///          direction already held, then attack  -> Dash attack
///          up / down + attack                   -> UTilt / DTilt
/// Air:     up / down + attack                   -> UAir / DAir
///          direction you are facing + attack    -> FAir
///          direction opposite you + attack      -> BAir (you haven't turned yet)
/// </summary>
public class PlayerAttackAnimation : MonoBehaviour
{
    // Enum names match your Animator state names minus the prefix (Mr_slots_LTilt -> LTilt).
    public enum AttackType
    {
        None,
        // Ground
        LTilt, RTilt, UTilt, DTilt, LDash, RDash,
        // Air (the L / R suffix = which way the character is FACING when the attack starts)
        UAir, UAirR, DAir, DAirR, FAirL, FAirR, BAirL, BAirR
    }

    [Header("Input")]
    [SerializeField] private InputActionAsset playerControlsAsset;
    [SerializeField] private int playerID = 1;

    [Header("Timing")]
    [Tooltip("Direction held for LESS than this when attack is pressed = tilt. Held longer = dash attack.")]
    [SerializeField, Min(0f)] private float tiltWindow = 0.15f;
    [Tooltip("If attack is pressed with no direction, wait this long for a direction to arrive (covers 'almost at the same time').")]
    [SerializeField, Min(0f)] private float lateDirectionWindow = 0.08f;

    [Header("Stick Thresholds")]
    [SerializeField] private float verticalThreshold = 0.5f;
    [SerializeField] private float horizontalThreshold = 0.3f;

    [Header("Animator")]
    [SerializeField] private Animator animator;
    [SerializeField] private string statePrefix = "Mr_slots_";
    [SerializeField, Min(0f)] private float crossFadeTime = 0.05f;
    [SerializeField] private string attackTag = "Attack"; // tag your attack states with this to stop spamming

    [Header("Debug")]
    [SerializeField] private bool debugLogs = true;

    public AttackType CurrentAttack { get; private set; } = AttackType.None;
    public event Action<AttackType> AttackStarted;

    private InputAction moveAction;
    private InputAction attackAction;
    private SceneTestMovement movement;
    private Rigidbody2D body;

    // Horizontal direction tracking
    private int heldDir;          // -1, 0, 1
    private float heldDirTime;    // seconds the current direction has been held
    private bool facingRightLastFrame = true;

    // Attack waiting for a late direction
    private bool attackPending;
    private float pendingTimer;
    private bool pendingGrounded;
    private bool pendingFacingRight;

    private void Awake()
    {
        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        movement = GetComponent<SceneTestMovement>();
        body = GetComponent<Rigidbody2D>();

        if (playerControlsAsset == null)
        {
            Debug.LogError("Player Controls Asset is not assigned.", this);
            return;
        }

        string mapName = playerID == 1 ? "Player1" : "Player2";
        InputActionMap map = playerControlsAsset.FindActionMap(mapName);

        if (map == null)
        {
            Debug.LogError($"Could not find action map '{mapName}'.", this);
            return;
        }

        moveAction = map.FindAction("Move");
        attackAction = map.FindAction("Attack");
        map.Enable();

        if (movement != null)
            facingRightLastFrame = movement.IsFacingRight;
    }

    private void Update()
    {
        if (animator == null || movement == null || body == null ||
            moveAction == null || attackAction == null)
            return;

        Vector2 move = moveAction.ReadValue<Vector2>();
        TrackHorizontalDirection(move.x);

        if (debugLogs && attackAction.WasPressedThisFrame())
            Debug.Log($"[Attack] Button pressed. pending={attackPending}, alreadyAttacking={IsAlreadyAttacking()}, " +
                      $"grounded={IsGrounded()}, dir={heldDir}, heldTime={heldDirTime:F2}", this);

        if (attackAction.WasPressedThisFrame() && !attackPending && !IsAlreadyAttacking())
        {
            attackPending = true;
            pendingTimer = 0f;
            pendingGrounded = IsGrounded();
            // Facing from the PREVIOUS frame, so pressing "left + attack" while facing right
            // still counts as a back air even if the movement script already turned you around.
            pendingFacingRight = facingRightLastFrame;
        }

        if (attackPending)
        {
            pendingTimer += Time.deltaTime;
            AttackType type = Resolve(move, pendingGrounded, pendingFacingRight);

            if (type != AttackType.None)
            {
                StartAttack(type);
                attackPending = false;
            }
            else if (pendingTimer >= lateDirectionWindow)
            {
                // Neutral attack. Nothing to play yet (no neutral/jab state wired up).
                if (debugLogs) Debug.Log("[Attack] No direction held, so no attack was chosen.", this);
                attackPending = false;
            }
        }

        facingRightLastFrame = movement.IsFacingRight;
    }

    private void TrackHorizontalDirection(float x)
    {
        int dir = Mathf.Abs(x) > horizontalThreshold ? (int)Mathf.Sign(x) : 0;

        if (dir != heldDir)
        {
            heldDir = dir;
            heldDirTime = 0f;
        }
        else if (dir != 0)
        {
            heldDirTime += Time.deltaTime;
        }
    }

    private AttackType Resolve(Vector2 move, bool grounded, bool facingRight)
    {
        bool up = move.y > verticalThreshold;
        bool down = move.y < -verticalThreshold;

        if (grounded)
        {
            if (up) return AttackType.UTilt;
            if (down) return AttackType.DTilt;
            if (heldDir == 0) return AttackType.None;

            // Direction pressed right now = tilt. Already running in that direction = dash attack.
            bool dash = heldDirTime >= tiltWindow;

            if (heldDir < 0) return dash ? AttackType.LDash : AttackType.LTilt;
            return dash ? AttackType.RDash : AttackType.RTilt;
        }

        if (up) return facingRight ? AttackType.UAirR : AttackType.UAir;
        if (down) return facingRight ? AttackType.DAirR : AttackType.DAir;
        if (heldDir == 0) return AttackType.None;

        bool forward = (heldDir > 0) == facingRight;

        if (facingRight) return forward ? AttackType.FAirR : AttackType.BAirR;
        return forward ? AttackType.FAirL : AttackType.BAirL;
    }

    private void StartAttack(AttackType type)
    {
        CurrentAttack = type;
        if (debugLogs) Debug.Log($"[Attack] Playing state '{statePrefix}{type}'", this);
        animator.CrossFadeInFixedTime(statePrefix + type, crossFadeTime, 0);
        AttackStarted?.Invoke(type);
    }

    private bool IsGrounded()
    {
        // Same rule MoveAnimation uses: rising = airborne even if the ground check still overlaps.
        return movement.IsGrounded && body.linearVelocity.y <= 0.1f;
    }

    private bool IsAlreadyAttacking()
    {
        if (string.IsNullOrEmpty(attackTag))
            return false;

        return animator.GetCurrentAnimatorStateInfo(0).IsTag(attackTag);
    }
}