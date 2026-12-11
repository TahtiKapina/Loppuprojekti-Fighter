using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class SceneTestMovement : MonoBehaviour
{
    [Header("Player Setup")]
    [SerializeField] private int playerID; // Player 1 = 1, Player 2 = 2

    [Header("Movement Settings")]
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float baseMoveSpeed;
    [SerializeField] private float jumpForce = 7f;
    [SerializeField] private int maxJumps = 2;

    public float MoveSpeed
    {
        get => moveSpeed;
        set
        {
            moveSpeed = Mathf.Max(0f, value);

            if (baseMoveSpeed > 0.0001f && baseDashSpeed > 0f)
            {
                dashSpeed = baseDashSpeed * (moveSpeed / baseMoveSpeed);
            }
        }
    }

    public bool JumpPressed { get; set; } = false;
    private bool isFacingRight = true;
    public bool IsFacingRight => isFacingRight;

    public float SpeedMultiplier { get; set; } = 1f;

    [Header("Ground Check")]
    [SerializeField] private Transform groundCheck;
    [SerializeField] private float groundCheckRadius = 0.2f;
    [SerializeField] private LayerMask groundLayer;

    [Header("Knockback Braking Feel")]
    [Range(0.1f, 0.98f)]
    [SerializeField] private float brakingMultiplier = 0.85f; // Lower = harder/faster brakes
    [Range(0.1f, 0.99f)]
    [SerializeField] private float brakingStartPercent = 0.5f; // Start braking halfway through hitstun

    [Header("Ledge Grab Settings")]
    [SerializeField] private Transform ledgeCheck;
    [SerializeField] private LayerMask ledgeLayer;
    [SerializeField] private float ledgeCheckRadius = 0.15f;
    [SerializeField] private float ledgeCooldownDuration = 0.5f;
    [SerializeField] private float climbUpSpeed = 10f;
    [SerializeField] private float climbDurationUp = 0.15f;
    [SerializeField] private float climbDurationForward = 0.15f;
    [SerializeField] private Vector2 ledgeSnapOffset = new Vector2(0.65f, -0.35f);

    [Header("Fixed Fall & Jump Speed")]
    [SerializeField] private float jumpRiseSpeed = 9f;
    [SerializeField] private float airJumpRiseSpeed = 9f;
    [SerializeField] private float groundJumpDuration = 0.4f; // Full hold duration
    [SerializeField] private float shortHopDuration = 0.05f;    // Tap / early release duration
    [SerializeField] private float airJumpDuration = 0.35f;
    [SerializeField] private float airShortHopDuration = 0.04f;
    [SerializeField] private float normalFallSpeed = 7.5f;
    [SerializeField] private float fallAcceleration = 70f;

    [Header("Grounded Dash Settings")]
    [SerializeField] private float dashSpeed = 7.5f;
    [SerializeField] private float baseDashSpeed;
    [SerializeField] private float dashDoubleTapWindow = 0.22f;
    [SerializeField] private float dashDirectionThreshold = 0.6f;

    // Ground double-tap run dash. (Separate from the attack lock below.)
    private bool isDashing = false;
    private int dashDirection = 0; // -1 = left, 1 = right, 0 = none
    private float lastTapTime = -1f;
    private int lastTapDirection = 0;
    private bool wasDirectionPressed = false;

    private float jumpRiseTimer = 0f;
    private bool isAirJump = false;

    private bool releasedJumpEarly = false;

    private bool isClimbingLedge = false;
    private float ledgeCooldownTimer = 0f;
    private bool isLedgeGrabbed = false;
    private bool wasLedgeGrabbed = false;
    private Vector2 grabdir;
    private Transform currentLedge;
    private float storedVaultDirection = 6f;

    [Header("Fast Fall Settings")]
    [SerializeField] private float fastFallSpeed = 20f;
    [SerializeField] private float doubleTapWindow = 0.25f;
    [SerializeField] private float downThreshold = -0.5f;

    private float lastDownTapTime = -1f;
    private bool wasDownPressed = false;
    private bool isFastFalling = false;

    private bool isCrouching = false;
    public bool IsCrouching => isCrouching;

    // ---- Attack lock (dash attack, tilts... driven by PlayerAttackAnimation) ----
    // Its own flag, so it can never get mixed up with the double-tap run dash above.
    private bool isAttackLocked = false;
    private float attackDashVelocityX = 0f;
    private float lockStartTime = 0f;
    public bool IsAttackLocked => isAttackLocked;

    // Backward-compatible status property from the previous version.
    // In the previous version, the same flag represented both run dashes and attack locks.
    public bool IsDashing => isDashing || isAttackLocked;

    [Header("Attack Lock Safety")]
    [Tooltip("Safety net: no attack lock can hold the player longer than this many seconds. Keep it above your longest attack + end lag.")]
    [SerializeField, Min(0.5f)] private float maxLockSeconds = 4f;

    private Rigidbody2D rb;
    [SerializeField] private InputActionAsset playerControlsAsset;
    private PlayerInput playerInput;
    private InputAction moveAction;
    private InputAction jumpAction;

    private float horizontalInput;
    private bool isGrounded;
    private bool isGroundedJump = false;

    private bool isHitStunned = false;
    private float hitstunTimer = 0.3f;
    private float totalHitstunDuration = 0.3f;

    [Header("Jump Settings")]
    [SerializeField, Min(0f)] private float jumpDirectionDeadzone = 0.1f;
    private bool isPreparingToJump;
    private float pendingJumpDirection;
    [SerializeField, Min(0f)] private float jumpPreparationDuration = 0.25f;
    private float jumpPreparationTimer;
    private bool waitingForAirborne = false;
    private float waitingForAirborneTimer = 0f;

    public bool IsJumpDirectionLocked => isPreparingToJump || waitingForAirborne;

    public bool IsPreparingToJump => isPreparingToJump;
    public float PendingJumpDirection => pendingJumpDirection;

    [Header("Crouch Hitbox")]
    [SerializeField] private Vector2 crouchHitboxOffset = new Vector2(0f, -0.2f);

    private Collider2D playerCollider;
    private Vector2 standingColliderOffset;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();

        baseMoveSpeed = moveSpeed;
        baseDashSpeed = dashSpeed;

        if (playerControlsAsset != null)
        {
            // Find the correct Action Map depending on whether this is Player 1 or Player 2
            var mapName = (playerID == 1) ? "Player1" : "Player2";
            var playerMap = playerControlsAsset.FindActionMap(mapName);

            if (playerMap != null)
            {
                playerMap.Enable(); // Turn on this player's map
                moveAction = playerMap.FindAction("Move");
                jumpAction = playerMap.FindAction("Jump");

                if (moveAction == null) Debug.LogError("Could not find 'Move' action in map: " + mapName);
                if (jumpAction == null) Debug.LogError("Could not find 'Jump' action in map: " + mapName);

                if (Gamepad.all.Count >= playerID)
                {
                    // Player 1 gets Gamepad.all[0], Player 2 gets Gamepad.all[1]
                    InputDevice targetDevice = Gamepad.all[playerID - 1];

                    if (playerID == 1 && Keyboard.current != null)
                    {
                        playerMap.devices = new InputDevice[] { targetDevice, Keyboard.current };
                    }
                    else
                    {
                        // Player 2 gets their specific gamepad
                        playerMap.devices = new InputDevice[] { targetDevice };
                    }
                }
                else
                {
                    // if player 1 has no gamepad, allow keyboard; 
                    if (playerID == 1 && Keyboard.current != null)
                    {
                        playerMap.devices = new InputDevice[] { Keyboard.current };
                    }
                    else if (playerID == 2 && Keyboard.current != null)
                    {
                        // Player 2 falls back to keyboard if only 1 controller is plugged in (or 0)
                        playerMap.devices = new InputDevice[] { Keyboard.current };
                        Debug.Log("Player 2 falling back to Keyboard controls.");
                    }
                    else
                    {
                        // Player 2 has no second controller, so keep them disabled
                        playerMap.devices = new InputDevice[0];
                        playerMap.Disable();
                        Debug.LogWarning($"Not enough gamepads connected for Player {playerID}. Controls disabled.");
                    }
                }
            }
            else
            {
                Debug.LogError("Could not find Action Map: " + mapName);
            }
        }
        else
        {
            Debug.LogError("Player Controls Asset is not assigned on " + gameObject.name);
        }

        playerCollider = GetComponent<Collider2D>();
        if (playerCollider != null)
            standingColliderOffset = playerCollider.offset;
    }

    private void Update()
    {
        if (isHitStunned)
        {
            isCrouching = false;
            hitstunTimer -= Time.deltaTime;

            float brakingThreshold = totalHitstunDuration * brakingStartPercent;

            if (hitstunTimer <= brakingThreshold)
            {
                rb.linearVelocity += new Vector2(MathF.Sign(rb.linearVelocity.x) * -1 * brakingMultiplier * Time.deltaTime, 0);
            }

            if (hitstunTimer <= 0f)
            {
                isHitStunned = false;
            }
            return;
        }

        // Attack lock (dash attack, tilts...): no input, jumping, crouching or turning until it ends.
        if (isAttackLocked)
        {
            if (Time.time - lockStartTime > maxLockSeconds)
            {
                Debug.LogWarning($"[AttackLock] Held for over {maxLockSeconds:F1}s, so it was force-released. " +
                                 "Something kept the player locked (an attack animation that never ends?).", this);
                EndAttackLock();
            }
            else
            {
                UpdateGroundState();
                return;
            }
        }

        // Read movement input values from the New Input System
        GetPlayerInput();

        if (jumpAction != null && jumpAction.WasReleasedThisFrame())
        {
            if (isGroundedJump && jumpRiseTimer > shortHopDuration)
            {
                jumpRiseTimer = shortHopDuration;
            }
            isGroundedJump = false;
        }

        if (isGrounded)
        {
            isFastFalling = false;
        }

        float verticalInput = moveAction != null ? moveAction.ReadValue<Vector2>().y : 0f;
        bool isDownPressed = verticalInput < downThreshold;

        if (isDownPressed && !wasDownPressed)
        {
            if (!isGrounded && rb.linearVelocity.y <= 0f)
            {
                if (Time.time - lastDownTapTime <= doubleTapWindow)
                {
                    isFastFalling = true;
                    lastDownTapTime = -1f;
                }
                else
                {
                    lastDownTapTime = Time.time;
                }
            }
            else
            {
                lastDownTapTime = Time.time;
            }
        }

        if (!isDownPressed && isFastFalling)
        {
            isFastFalling = false;

            if (rb.linearVelocity.y < -8f)
            {
                rb.linearVelocity = new Vector2(rb.linearVelocity.x, -8f);
            }
        }

        wasDownPressed = isDownPressed;

        if (ledgeCooldownTimer > 0f)
        {
            ledgeCooldownTimer -= Time.deltaTime;
        }

        if (isLedgeGrabbed || isClimbingLedge)
        {
            if (isLedgeGrabbed)
            {
                rb.linearVelocity = Vector2.zero;

                bool jumpPressed = jumpAction != null && jumpAction.WasPressedThisFrame();

                if (jumpPressed)
                {
                    JumpPressed = true;
                    StartCoroutine(PerformLedgeClimb());
                }
                else if (moveAction != null &&
                         moveAction.ReadValue<Vector2>().y < -0.5f)
                {
                    ReleaseLedge();
                }

                return;
            }
        }



        if (!isGrounded && ledgeCheck != null && ledgeCooldownTimer <= 0f)
        {
            Collider2D ledgeHit = Physics2D.OverlapCircle(ledgeCheck.position, ledgeCheckRadius, ledgeLayer);
            if (ledgeHit != null)
            {
                Vector2 closestPoint = ledgeHit.ClosestPoint(rb.position); //Get the closest point on the ledge collider to the player
                Vector2 Toclosest = closestPoint - rb.position; //Calculate the direction to the ledge
                float dot = Vector2.Dot(Toclosest.normalized, Vector2.up); //Check if the ledge is above the player
                if (dot < 0.5f)
                {
                    GrabLedge(ledgeHit.transform);
                    grabdir = new Vector2(Toclosest.x, 0).normalized; // Store the horizontal direction to the ledge for later use
                }
            }

            maxJumps = isGrounded ? 2 : maxJumps;
        }



        // Ground Check
        UpdateGroundState();

        // Crouch: holding down while grounded and not mid-jump
        isCrouching = isGrounded
                      && isDownPressed
                      && !isLedgeGrabbed
                      && !isAttackLocked;

        // Ground-only double-tap dash
        int currentTapDirection = 0;
        if (horizontalInput > dashDirectionThreshold)
            currentTapDirection = 1;
        else if (horizontalInput < -dashDirectionThreshold)
            currentTapDirection = -1;
        bool isDirectionPressed = currentTapDirection != 0;

        if (isDirectionPressed && !wasDirectionPressed)
        {
            if (isGrounded && currentTapDirection == lastTapDirection && Time.time - lastTapTime <= dashDoubleTapWindow)
            {
                isDashing = true;
                dashDirection = currentTapDirection;
                lastTapTime = -1f;
                lastTapDirection = 0;
            }
            else
            {
                lastTapTime = Time.time;
                lastTapDirection = currentTapDirection;
            }
        }

        // Stop immediately when letting go of the dashed direction
        if (isDashing && currentTapDirection != dashDirection)
        {
            isDashing = false;
            dashDirection = 0;
        }

        wasDirectionPressed = isDirectionPressed;

        // Jump Input
        if (jumpAction != null && jumpAction.WasPressedThisFrame())
        {
            if (isGrounded)
            {
                Jump();
            }
            else if (!isGrounded && maxJumps > 0)
            {
                Jump();
                maxJumps--;
            }
        }

        if (jumpAction != null && jumpAction.WasReleasedThisFrame())
        {
            releasedJumpEarly = true;

            if (isGroundedJump && jumpRiseTimer > shortHopDuration)
            {
                jumpRiseTimer = shortHopDuration;
            }
            else if (isAirJump && jumpRiseTimer > airShortHopDuration)
            {
                jumpRiseTimer = airShortHopDuration;
            }

            isGroundedJump = false;
            isAirJump = false;
        }

        if (waitingForAirborne && rb.linearVelocity.y > 0f)
            waitingForAirborne = false;

        // Safety: if the jump has launched but the player never actually rose, don't stay frozen in "takeoff".
        if (waitingForAirborne && !isPreparingToJump)
        {
            waitingForAirborneTimer += Time.deltaTime;

            if (waitingForAirborneTimer > 0.3f)
                waitingForAirborne = false;
        }
        else
        {
            waitingForAirborneTimer = 0f;
        }

        if (isPreparingToJump)
        {
            jumpPreparationTimer -= Time.deltaTime;

            if (jumpPreparationTimer <= 0f)
                LaunchJump();
        }

        if (ledgeCheck == null)
        {
            Debug.LogWarning("Ledge Check Transform is not assigned on " + gameObject.name);
        }

        wasLedgeGrabbed = isLedgeGrabbed;
    }

    private void UpdateGroundState()
    {
        if (groundCheck != null)
        {
            isGrounded = Physics2D.OverlapCircle(groundCheck.position, groundCheckRadius, groundLayer);
            maxJumps = isGrounded ? 2 : maxJumps; // Reset jumps when grounded
        }
    }

    /// <summary>Locks the player into a dash attack. direction: -1 = left, 1 = right.</summary>
    public bool BeginAttackDash(int direction)
    {
        if (isHitStunned || isLedgeGrabbed || isClimbingLedge)
            return false;

        isAttackLocked = true;
        lockStartTime = Time.time;
        attackDashVelocityX = 0f;
        isFacingRight = direction > 0;

        // Cancel anything that would fight the attack.
        isDashing = false;
        dashDirection = 0;
        horizontalInput = 0f;
        isCrouching = false;
        isFastFalling = false;
        isPreparingToJump = false;
        waitingForAirborne = false;
        isGroundedJump = false;
        isAirJump = false;
        jumpRiseTimer = 0f;
        return true;
    }

    /// <summary>
    /// Locks the player in place (no moving, jumping, crouching or turning) without changing
    /// which way they face. Used by attacks like up tilt. Release with EndAttackLock().
    /// </summary>
    public bool BeginAttackLock()
    {
        if (isHitStunned || isLedgeGrabbed || isClimbingLedge)
            return false;

        isAttackLocked = true;
        lockStartTime = Time.time;
        attackDashVelocityX = 0f;

        // isCrouching is left as it was, so a crouching attack (down tilt) stays crouched
        // and the Animator doesn't drop out of Crouch while it plays.
        isDashing = false;
        dashDirection = 0;
        horizontalInput = 0f;
        isFastFalling = false;
        isPreparingToJump = false;
        waitingForAirborne = false;
        isGroundedJump = false;
        isAirJump = false;
        jumpRiseTimer = 0f;
        return true;
    }

    /// <summary>Sets the horizontal glide speed during a dash attack (units/sec, signed).</summary>
    public void SetAttackDashVelocity(float velocityX)
    {
        attackDashVelocityX = velocityX;
    }

    /// <summary>Gives control back to the player.</summary>
    public void EndAttackLock()
    {
        isAttackLocked = false;
        attackDashVelocityX = 0f;
    }

    // -------------------------------------------------------------------------
    // Backward-compatible methods from the previous version.
    // These allow scripts that still call BeginDash / SetDashVelocity / EndDash
    // to work with the newer, separate attack-lock system.
    // -------------------------------------------------------------------------

    /// <summary>Legacy alias for BeginAttackDash.</summary>
    public bool BeginDash(int direction)
    {
        return BeginAttackDash(direction);
    }

    /// <summary>Legacy alias for SetAttackDashVelocity.</summary>
    public void SetDashVelocity(float velocityX)
    {
        SetAttackDashVelocity(velocityX);
    }

    /// <summary>Legacy alias for ending an attack dash and clearing the run-dash state.</summary>
    public void EndDash()
    {
        EndAttackLock();
        isDashing = false;
        dashDirection = 0;
    }

    private void GrabLedge(Transform ledgeTransform)
    {
        CancelPendingJump();

        isFastFalling = false;
        isDashing = false;
        isAttackLocked = false;
        isCrouching = false;
        dashDirection = 0;

        if (isLedgeGrabbed) return;

        isLedgeGrabbed = true;
        currentLedge = ledgeTransform;

        rb.simulated = true;
        rb.gravityScale = 0f;
        rb.linearVelocity = Vector2.zero;

        horizontalInput = 0f;

        Collider2D col = GetComponent<Collider2D>();
        if (col != null) col.isTrigger = true;

        bool isLeftOfLedge = transform.position.x < ledgeTransform.position.x;
        isFacingRight = isLeftOfLedge;

        storedVaultDirection = isFacingRight ? 5f : -5f;

        float horizontalOffset = isLeftOfLedge ? -Mathf.Abs(ledgeSnapOffset.x) : Mathf.Abs(ledgeSnapOffset.x);
        Vector3 targetSnapPos = ledgeTransform.position + new Vector3(horizontalOffset, ledgeSnapOffset.y, 0f);
        transform.position = targetSnapPos;

        Debug.Log("Grabbed ledge!");
    }

    private void ReleaseLedge()
    {
        CancelPendingJump();

        isLedgeGrabbed = false;
        wasLedgeGrabbed = false;
        rb.simulated = true;
        rb.gravityScale = 1f;

        Collider2D playerCollider = GetComponent<Collider2D>();
        Collider2D ledgeCollider = currentLedge != null
            ? currentLedge.GetComponent<Collider2D>()
            : null;

        if (playerCollider != null)
        {
            if (ledgeCollider != null)
                Physics2D.IgnoreCollision(playerCollider, ledgeCollider, true);

            playerCollider.isTrigger = false;
        }

        ledgeCooldownTimer = ledgeCooldownDuration;
        rb.linearVelocity = new Vector2(0f, -2f);

        if (playerCollider != null && ledgeCollider != null)
            StartCoroutine(RestoreLedgeCollisionWhenClear(playerCollider, ledgeCollider));
    }

    private IEnumerator RestoreLedgeCollisionWhenClear(
        Collider2D playerCollider,
        Collider2D ledgeCollider)
    {
        while (playerCollider != null &&
               ledgeCollider != null &&
               playerCollider.bounds.Intersects(ledgeCollider.bounds))
        {
            yield return new WaitForFixedUpdate();
        }

        if (playerCollider != null && ledgeCollider != null)
            Physics2D.IgnoreCollision(playerCollider, ledgeCollider, false);

        currentLedge = null;
    }

    private IEnumerator PerformLedgeClimb()
    {
        isLedgeGrabbed = false;
        isClimbingLedge = true;
        rb.simulated = true;
        rb.gravityScale = 1f;

        Collider2D col = GetComponent<Collider2D>();
        if (col != null) col.isTrigger = false;

        // --- Go Straight Up ---
        float timer = 0f;
        while (timer < climbDurationUp)
        {
            timer += Time.deltaTime;
            // Lock X velocity to 0
            rb.linearVelocity = new Vector2(0f, climbUpSpeed);
            yield return null;
        }

        // --- Move Forward onto the Platform ---
        timer = 0f;
        float forwardDir = isFacingRight ? 5f : -5f;
        while (timer < climbDurationForward)
        {
            timer += Time.deltaTime;
            // Push forward onto the platform with a slight upward drift
            rb.linearVelocity = new Vector2(storedVaultDirection, 0f);
            yield return null;
        }

        // Finish up
        isClimbingLedge = false;
        ledgeCooldownTimer = ledgeCooldownDuration;
        Debug.Log("Finished climbing ledge!");
    }

    private void GetPlayerInput()
    {
        if (isLedgeGrabbed)
        {
            horizontalInput = 0f;
            return;
        }

        if (moveAction != null)
        {
            Vector2 moveVector = moveAction.ReadValue<Vector2>();
            horizontalInput = moveVector.x;

            if (horizontalInput < -0.1f)
            {
                isFacingRight = false;
            }
            else if (horizontalInput > 0.1f)
            {
                isFacingRight = true;
            }
        }
    }

    private void Jump()
    {
        isFastFalling = false;
        releasedJumpEarly = false;

        if (isDashing && dashDirection != 0)
        {
            pendingJumpDirection = dashDirection;
        }
        else
        {
            pendingJumpDirection = Mathf.Abs(horizontalInput) > jumpDirectionDeadzone
                ? Mathf.Sign(horizontalInput)
                : 0f;
        }

        bool isGroundJump = isGrounded;
        isGroundedJump = isGroundJump;
        isAirJump = !isGroundJump;

        waitingForAirborne = isGroundJump;
        isPreparingToJump = true;
        jumpPreparationTimer = isGroundJump ? jumpPreparationDuration : 0f;
        JumpPressed = true;

        if (!isGroundJump)
            LaunchJump();
    }

    public void JumpFromAnimation(int unused)
    {
        LaunchJump();
    }

    private void LaunchJump()
    {
        if (!isPreparingToJump)
            return;

        float activeHorizontalSpeed = isDashing ? dashSpeed : moveSpeed;
        float horizontalVel = pendingJumpDirection * activeHorizontalSpeed;

        if (isGroundedJump)
        {
            jumpRiseTimer = releasedJumpEarly ? shortHopDuration : groundJumpDuration;
            rb.linearVelocity = new Vector2(horizontalVel, jumpRiseSpeed);
        }
        else
        {
            jumpRiseTimer = releasedJumpEarly ? airShortHopDuration : airJumpDuration;
            rb.linearVelocity = new Vector2(horizontalVel, airJumpRiseSpeed);
        }

        releasedJumpEarly = false;
        isPreparingToJump = false;
    }

    private void FixedUpdate()
    {
        if (isHitStunned || isClimbingLedge || isLedgeGrabbed)
            return;

        if (isAttackLocked)
        {
            float lockedY = isGrounded
                ? Mathf.Min(rb.linearVelocity.y, 0f)
                : Mathf.MoveTowards(rb.linearVelocity.y, -normalFallSpeed, fallAcceleration * Time.fixedDeltaTime);

            rb.linearVelocity = new Vector2(attackDashVelocityX, lockedY);
            return;
        }

        if (isPreparingToJump)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }

        if (waitingForAirborne)
        {
            float takeoffSpeed = isDashing ? dashSpeed : moveSpeed;
            float takeoffVelocity = Mathf.Abs(horizontalInput) > jumpDirectionDeadzone
                ? pendingJumpDirection * takeoffSpeed
                : 0f;

            rb.linearVelocity = new Vector2(takeoffVelocity, rb.linearVelocity.y);
            return;
        }

        float activeSpeed = isDashing ? dashSpeed : moveSpeed;
        float targetSpeed = Mathf.Abs(horizontalInput) > jumpDirectionDeadzone
            ? horizontalInput * activeSpeed
            : 0f;

        float targetYVelocity;

        if (jumpRiseTimer > 0f)
        {
            jumpRiseTimer -= Time.fixedDeltaTime;
            targetYVelocity = isGroundedJump ? jumpRiseSpeed : airJumpRiseSpeed;
        }
        else if (!isGrounded)
        {
            float desiredFallSpeed = isFastFalling ? -fastFallSpeed : -normalFallSpeed;

            // If still moving upward (e.g. from upward knockback), let gravity/deceleration pull down smoothly,
            // or ramp downward speed up toward desiredFallSpeed without snapping instantly.
            targetYVelocity = Mathf.MoveTowards(rb.linearVelocity.y, desiredFallSpeed, fallAcceleration * Time.fixedDeltaTime);
        }
        else
        {
            targetYVelocity = Mathf.Min(rb.linearVelocity.y, 0f);
        }

        rb.linearVelocity = new Vector2(targetSpeed, targetYVelocity);
        rb.linearDamping = 0.05f;
    }
    public void ApplyHitstun(float duration)
    {
        EndAttackLock(); // getting hit cancels an attack lock
        isDashing = false;
        dashDirection = 0;

        // ...and any jump that was being prepared, so these flags can't outlive the hit
        isPreparingToJump = false;
        waitingForAirborne = false;
        isGroundedJump = false;
        isAirJump = false;
        jumpRiseTimer = 0f;

        if (isLedgeGrabbed)
        {
            ReleaseLedge();
        }

        else if (isClimbingLedge)
        {
            // interrupt climbing if hit mid-climb
            StopAllCoroutines();
            isClimbingLedge = false;
            rb.simulated = true;
            rb.gravityScale = 1f;
            Collider2D col = GetComponent<Collider2D>();
            if (col != null) col.isTrigger = false;
        }

        isHitStunned = true;
        totalHitstunDuration = duration;
        hitstunTimer = duration;
    }

    private void OnDrawGizmosSelected()
    {
        // Visual indicator in Scene view for Ground Check
        if (groundCheck != null)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(groundCheck.position, groundCheckRadius);
        }
        // Visual indicator in Scene view for Ledge Check
        if (ledgeCheck != null)
        {
            Gizmos.color = Color.blue;
            Gizmos.DrawWireSphere(ledgeCheck.position, ledgeCheckRadius);
        }
    }

    public bool IsGrounded => isGrounded;
    public bool IsLedgeGrabbed => isLedgeGrabbed;

    /// <summary>One-line snapshot of every flag that can stop the player from acting (for debugging).</summary>
    public string DebugStateReport()
    {
        return $"grounded={isGrounded}, hitStunned={isHitStunned} (timer {hitstunTimer:F2}), " +
               $"attackLock={isAttackLocked}, runDash={isDashing}, " +
               $"prepJump={isPreparingToJump}, waitAirborne={waitingForAirborne}, ledgeGrabbed={isLedgeGrabbed}, " +
               $"climbingLedge={isClimbingLedge}, crouching={isCrouching}, " +
               $"rbSimulated={(rb != null ? rb.simulated.ToString() : "null")}, " +
               $"velocity={(rb != null ? rb.linearVelocity.ToString() : "null")}";
    }

    private void CancelPendingJump()
    {
        jumpRiseTimer = 0f;
        isAirJump = false;
        releasedJumpEarly = false;
        isGroundedJump = false;
        isPreparingToJump = false;
        jumpPreparationTimer = 0f;
        waitingForAirborne = false;
        waitingForAirborneTimer = 0f;
        pendingJumpDirection = 0f;
        JumpPressed = false;
    }

    private void SetCrouching(bool crouching)
    {
        isCrouching = crouching;

        if (playerCollider != null)
        {
            playerCollider.offset = standingColliderOffset +
                (crouching ? crouchHitboxOffset : Vector2.zero);
        }
    }
}