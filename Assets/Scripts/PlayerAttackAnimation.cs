using System;
using System.Collections;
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

    [Header("Dash Attack")]
    [Tooltip("Top glide speed of the dash attack (units/sec). Player move speed is the baseline to compare with.")]
    [SerializeField, Min(0f)] private float dashSpeed = 9f;
    [Tooltip("Glide speed multiplier over the animation. X = animation progress (0 to 1), Y = fraction of Dash Speed. Default: fast start, slides to a stop.")]
    [SerializeField] private AnimationCurve dashSpeedCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
    [Tooltip("Time the player stays locked and helpless AFTER the dash animation ends (end lag). Getting hit cancels it.")]
    [SerializeField, Min(0f)] private float dashEndLag = 1f;
    [Tooltip("Safety net: the player is always released after this many seconds, even if the animation never finishes or its state name is wrong.")]
    [SerializeField, Min(0.1f)] private float maxDashTime = 1.5f;

    [Header("Movement Lock")]
    [Tooltip("Any Animator state with this Tag locks the player in place while it plays (e.g. up tilt). Works no matter what started the state.")]
    [SerializeField] private string lockTag = "LockMovement";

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

    // Tag-based movement lock
    private bool tagLocked;
    private bool tagLockCancelled;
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

        UpdateTagLock();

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

    /// <summary>
    /// Locks the player while the Animator is in a state tagged with lockTag.
    /// Stays locked through the blend out of that state, and is released once the next
    /// state has fully taken over, or if the player is hit.
    /// </summary>
    private void UpdateTagLock()
    {
        if (string.IsNullOrEmpty(lockTag))
            return;

        AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(0);
        bool inTransition = animator.IsInTransition(0);
        bool nextTagged = inTransition && animator.GetNextAnimatorStateInfo(0).IsTag(lockTag);
        bool shouldLock = nextTagged || current.IsTag(lockTag);

        if (!shouldLock)
        {
            if (tagLocked)
            {
                movement.EndDash();
                if (debugLogs) Debug.Log("[TagLock] Unlocked. Player has control again.", this);
            }

            tagLocked = false;
            tagLockCancelled = false;
            return;
        }

        if (tagLockCancelled)
            return; // got hit during this state, so stay free until it ends

        if (!tagLocked)
        {
            if (movement.IsDashing)
                return; // a script-driven attack (dash) already has control

            if (movement.BeginAttackLock())
            {
                tagLocked = true;
                if (debugLogs) Debug.Log("[TagLock] Locked by Animator state tag.", this);
            }
            return;
        }

        if (!movement.IsDashing)
        {
            // ApplyHitstun ended the lock.
            tagLocked = false;
            tagLockCancelled = true;
        }
    }

    private void StartAttack(AttackType type)
    {
        CurrentAttack = type;
        if (debugLogs) Debug.Log($"[Attack] Playing state '{statePrefix}{type}'", this);

        string stateName = statePrefix + type;

        if (!animator.HasState(0, Animator.StringToHash(stateName)))
        {
            Debug.LogWarning($"[Attack] The Animator may have no state named '{stateName}'. " +
                             "Click the state in the Animator and make its name match this EXACTLY " +
                             "(watch for capital I vs lowercase l, and spaces).", this);
        }

        animator.CrossFadeInFixedTime(stateName, crossFadeTime, 0);
        AttackStarted?.Invoke(type);

        // Attacks that lock the player in place until their animation ends.
        // To lock another attack later, add a line here (direction 0 + speed 0 = stand still).
        if (type == AttackType.LDash)
            StartCoroutine(LockedAttackRoutine(type, -1, dashSpeed, dashEndLag));
        else if (type == AttackType.RDash)
            StartCoroutine(LockedAttackRoutine(type, 1, dashSpeed, dashEndLag));
    }

    /// <summary>
    /// Locks the player's controls until the attack animation has finished playing.
    /// direction: -1 / 1 glides that way at 'speed' (shaped by the dash curve), 0 = stand still.
    /// endLag: extra seconds of lock after the animation ends.
    /// </summary>
    private IEnumerator LockedAttackRoutine(AttackType type, int dir, float speed, float endLag)
    {
        string stateName = statePrefix + type;

        bool locked = dir != 0 ? movement.BeginDash(dir) : movement.BeginAttackLock();

        if (!locked)
        {
            if (debugLogs) Debug.Log("[AttackLock] Refused (hitstun or ledge).", this);
            yield break;
        }

        if (debugLogs) Debug.Log($"[AttackLock] Started {stateName}. End lag = {endLag:F2}s.", this);

        float elapsed = 0f;
        bool enteredState = false;

        while (movement.IsDashing) // becomes false if the player gets hit (ApplyHitstun)
        {
            elapsed += Time.deltaTime;

            AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(0);
            bool inCurrent = current.IsName(stateName);
            bool inNext = animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).IsName(stateName);

            if (inCurrent || inNext)
                enteredState = true;

            float progress = 0f;

            if (inCurrent)
            {
                progress = Mathf.Clamp01(current.normalizedTime);

                // Animation finished.
                if (current.normalizedTime >= 1f)
                    break;
            }
            else if (enteredState && !inNext)
            {
                // Animator left the dash state early (exit transition etc.).
                break;
            }

            if (elapsed >= maxDashTime)
            {
                if (debugLogs && !enteredState)
                {
                    // Report what the Animator is actually playing, to find out what got in the way.
                    var clips = animator.GetCurrentAnimatorClipInfo(0);
                    string playing = clips.Length > 0 ? clips[0].clip.name : "(no clip)";

                    Debug.LogWarning($"[Attack] Never reached state '{stateName}' after {maxDashTime:F1}s. " +
                                     $"The Animator is currently playing clip '{playing}' " +
                                     $"(in transition: {animator.IsInTransition(0)}). " +
                                     "Check the state name, and that nothing else is interrupting it.", this);
                }
                break;
            }

            float curve = dashSpeedCurve != null && dashSpeedCurve.length > 0
                ? dashSpeedCurve.Evaluate(progress)
                : 1f;

            movement.SetDashVelocity(dir * speed * curve);
            yield return null;
        }

        // End lag: glide is over, but the player stays locked so they can be punished.
        // Skipped if the player was hit (IsDashing already false).
        if (movement.IsDashing)
        {
            if (debugLogs) Debug.Log($"[AttackLock] Animation finished after {elapsed:F2}s. Starting end lag ({endLag:F2}s).", this);
            movement.SetDashVelocity(0f);

            float lagTimer = 0f;
            while (movement.IsDashing && lagTimer < endLag)
            {
                lagTimer += Time.deltaTime;
                yield return null;
            }
        }

        if (debugLogs) Debug.Log(movement.IsDashing
            ? "[AttackLock] Finished. Player has control again."
            : "[AttackLock] Cancelled early (player was hit), so no end lag.", this);

        movement.EndDash();
    }

    private void OnDisable()
    {
        attackPending = false;
        tagLocked = false;
        tagLockCancelled = false;

        if (movement != null)
            movement.EndDash();
    }

    private bool IsGrounded()
    {
        // Same rule MoveAnimation uses: rising = airborne even if the ground check still overlaps.
        return movement.IsGrounded && body.linearVelocity.y <= 0.1f;
    }

    private bool IsAlreadyAttacking()
    {
        if (movement.IsDashing)
            return true;

        AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);

        return (!string.IsNullOrEmpty(attackTag) && info.IsTag(attackTag))
            || (!string.IsNullOrEmpty(lockTag) && info.IsTag(lockTag));
    }
}