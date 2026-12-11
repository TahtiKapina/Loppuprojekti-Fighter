using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
public class PlayerDamage : MonoBehaviour
{
    private Animator animator;

    [Header("Player Setup")]
    [SerializeField] private int playerID; // Player 1 = 1, Player 2 = 2

    [Header("Player Stats")]
    [SerializeField] public int stocks = 3;
    [SerializeField] public float currentPercentage = 0f;
    [SerializeField] private Vector3 respawnPoint;

    [Header("Attack Settings")]
    [SerializeField] private float attackDamage = 10f;
    [SerializeField] private float attackRange = 1.5f;
    [SerializeField] private float attackDelay = 0.5f; // Delay between attacks
    [SerializeField] private float lastAttackTime = 0f; // Time of the last attack
    [SerializeField] private LayerMask playerLayer; // Checks for players
    [SerializeField] private Transform attackPoint; // Empty GameObject
    public float IncomingDamageMultiplier { get; set; } = 1f;
    public float OutgoingDamageMultiplier { get; set; } = 1f;

    [Header("Knockback Settings")]
    [SerializeField] private float baseKnockback = 10f;
    [SerializeField] private float percentageMultiplier = 0.05f;
    public float IncomingKnockbackMultiplier { get; set; } = 1f;
    public float OutgoingKnockbackMultiplier { get; set; } = 1f;

    [Header("Immunity Settings")]
    [SerializeField] private float hitstopDuration = 0.07f;
    [SerializeField] private float hitstunDuration = 0.2f;
    [SerializeField] private float immunityDuration = 3f;
    [SerializeField] private float flashInterval = 0.15f;

    [Header("KO Effect")]
    [SerializeField] private ParticleSystem koParticlesPrefab;
    [SerializeField] private Transform stageCenter;

    private bool isImmune = false;
    private SpriteRenderer spriteRenderer;

    [Header("Attack Offsets")]
    [SerializeField] private Vector3 sideOffset = new Vector3(1f, 0f, 0f);
    [SerializeField] private Vector3 upOffset = new Vector3(0f, 1.5f, 0f);
    [SerializeField] private Vector3 downOffset = new Vector3(0f, -1f, 0f);
    [SerializeField] private Vector3 neutralOffset = new Vector3(0.5f, 0f, 0f);

    [Header("Down Tilt (ground only)")]
    [Tooltip("Damage of each of the three sweeps (right, left, right).")]
    [SerializeField] private float downTiltDamage = 6f;
    [Tooltip("Radius of each sweep's hitbox.")]
    [SerializeField] private float downTiltRange = 1f;
    [Tooltip("How far to each side of the player the sweep hitbox sits (X), and its height (Y). Y = 0 is at the attack point's parent.")]
    [SerializeField] private Vector2 downTiltOffset = new Vector2(1f, 0f);
    [Tooltip("Seconds from pressing attack to the first sweep (match the animation's wind-up).")]
    [SerializeField, Min(0f)] private float downTiltFirstHitDelay = 0.05f;
    [Tooltip("Seconds between sweeps (right -> left -> right).")]
    [SerializeField, Min(0f)] private float downTiltHitInterval = 0.12f;

    private bool downTiltActive;
    private Coroutine downTiltRoutine;

    [Header("Jab (ground, no direction held)")]
    [Tooltip("Damage of the jab. It hits both sides of the player at the same moment.")]
    [SerializeField] private float jabDamage = 5f;
    [Tooltip("Radius of each of the two jab hitboxes.")]
    [SerializeField] private float jabRange = 0.8f;
    [Tooltip("How far to each side of the player the two hitboxes sit (X), and their height (Y).")]
    [SerializeField] private Vector2 jabOffset = new Vector2(0.8f, 0f);
    [Tooltip("Seconds from pressing attack until the hitboxes appear (match the animation's wind-up).")]
    [SerializeField, Min(0f)] private float jabHitDelay = 0.05f;

    private Coroutine jabRoutine;

    [Header("Side Tilt (ground, quick direction + attack)")]
    [Tooltip("Damage of the side tilt.")]
    [SerializeField] private float sideTiltDamage = 8f;
    [Tooltip("Radius of the side tilt hitbox.")]
    [SerializeField] private float sideTiltRange = 0.9f;
    [Tooltip("How far in front of the player the hitbox sits (X, always in the tilt's direction) and its height (Y).")]
    [SerializeField] private Vector2 sideTiltOffset = new Vector2(1f, 0f);
    [Tooltip("Seconds from the tilt starting until the hitbox appears (match the animation's wind-up).")]
    [SerializeField, Min(0f)] private float sideTiltHitDelay = 0.08f;

    [Header("Up Tilt Angled (ground, up + direction)")]
    [Tooltip("Damage of the angled up tilt.")]
    [SerializeField] private float upTiltAngledDamage = 8f;
    [Tooltip("Radius of the angled up tilt hitbox.")]
    [SerializeField] private float upTiltAngledRange = 0.9f;
    [Tooltip("Where the hitbox sits: X = in the direction held, Y = above the player.")]
    [SerializeField] private Vector2 upTiltAngledOffset = new Vector2(0.8f, 1.1f);
    [Tooltip("How much the hit launches upward (0 = sideways, 1 = 45 degrees).")]
    [SerializeField, Min(0f)] private float upTiltAngledUpwardBias = 1f;
    [Tooltip("Seconds from the tilt starting until the hitbox appears.")]
    [SerializeField, Min(0f)] private float upTiltAngledHitDelay = 0.08f;

    [Header("Up Air")]
    [SerializeField] private float upAirDamage = 8f;
    [SerializeField] private float upAirRange = 0.9f;
    [SerializeField] private Vector2 upAirOffset = new Vector2(0f, 1f);
    [SerializeField] private float upAirUpwardBias = 0.7f;
    [SerializeField, Min(0f)] private float upAirHitDelay = 0.08f;

    [Header("Down Air")]
    [SerializeField] private float downAirDamage = 8f;
    [SerializeField] private float downAirRange = 0.9f;
    [SerializeField] private Vector2 downAirOffset = new Vector2(0f, -1f);
    [SerializeField] private float downAirUpwardBias = -0.5f;
    [SerializeField, Min(0f)] private float downAirHitDelay = 0.08f;

    [Header("Forward Air")]
    [SerializeField] private float forwardAirDamage = 8f;
    [SerializeField] private float forwardAirRange = 0.9f;
    [SerializeField] private Vector2 forwardAirOffset = new Vector2(1f, 0f);
    [SerializeField] private float forwardAirUpwardBias = 0.3f;
    [SerializeField, Min(0f)] private float forwardAirHitDelay = 0.08f;

    [Header("Back Air")]
    [SerializeField] private float backAirDamage = 10f;
    [SerializeField] private float backAirRange = 0.9f;
    [SerializeField] private Vector2 backAirOffset = new Vector2(1f, 0f);
    [SerializeField] private float backAirUpwardBias = 0.3f;
    [SerializeField, Min(0f)] private float backAirHitDelay = 0.08f;

    private Coroutine sideTiltRoutine;
    private PlayerAttackAnimation attackScript;
    private Coroutine airAttackRoutine;

    private Rigidbody2D rb;
    private SceneTestMovement movementScript;
    [SerializeField] private InputActionAsset playerControlsAsset;
    private InputAction moveAction;
    private InputAction attackAction;

    [Header("Hit Effect")]
    [SerializeField] private GameObject explosionEffectPrefab;
    [SerializeField, Min(0.1f)] private float explosionEffectLifetime = 2f;
    [SerializeField] private string explosionTrigger = "Explode";

    private void OnEnable()
    {
        attackScript = GetComponent<PlayerAttackAnimation>();

        if (attackScript != null)
            attackScript.AttackStarted += OnAttackStarted;
    }

    private void OnDisable()
    {
        if (attackScript != null)
            attackScript.AttackStarted -= OnAttackStarted;
    }

    // PlayerAttackAnimation decides tilt vs dash attack from the input timing and tells us here.
    private void OnAttackStarted(PlayerAttackAnimation.AttackType type)
    {
        switch (type)
        {
            case PlayerAttackAnimation.AttackType.LTilt:
                sideTiltRoutine = StartCoroutine(SideTiltRoutine(-1f));
                break;

            case PlayerAttackAnimation.AttackType.RTilt:
                sideTiltRoutine = StartCoroutine(SideTiltRoutine(1f));
                break;

            case PlayerAttackAnimation.AttackType.UTiltL:
                sideTiltRoutine = StartCoroutine(AngledUpTiltRoutine(-1f));
                break;

            case PlayerAttackAnimation.AttackType.UTiltR:
                sideTiltRoutine = StartCoroutine(AngledUpTiltRoutine(1f));
                break;

            case PlayerAttackAnimation.AttackType.LDash:
            case PlayerAttackAnimation.AttackType.RDash:
                // Dash attack keeps the generic hit for now. The attack script already plays its animation.
                PerformAttack();
                break;

            case PlayerAttackAnimation.AttackType.UAir:
                airAttackRoutine = StartCoroutine(AirAttackRoutine(
                    upAirDamage, upAirRange, upAirOffset, upAirHitDelay, upAirUpwardBias, -1f));
                break;

            case PlayerAttackAnimation.AttackType.UAirR:
                airAttackRoutine = StartCoroutine(AirAttackRoutine(
                    upAirDamage, upAirRange, upAirOffset, upAirHitDelay, upAirUpwardBias, 1f));
                break;

            case PlayerAttackAnimation.AttackType.UAirNeutral:
                airAttackRoutine = StartCoroutine(AirAttackRoutine(
                    upAirDamage, upAirRange, upAirOffset, upAirHitDelay, upAirUpwardBias, 0f));
                break;

            case PlayerAttackAnimation.AttackType.DAir:
                airAttackRoutine = StartCoroutine(AirAttackRoutine(
                    downAirDamage, downAirRange, downAirOffset, downAirHitDelay, 0f, -1f, true));
                break;

            case PlayerAttackAnimation.AttackType.DAirR:
                airAttackRoutine = StartCoroutine(AirAttackRoutine(
                    downAirDamage, downAirRange, downAirOffset, downAirHitDelay, 0f, 1f, true));
                break;

            case PlayerAttackAnimation.AttackType.DAirNeutral:
                airAttackRoutine = StartCoroutine(AirAttackRoutine(
                    downAirDamage, downAirRange, downAirOffset, downAirHitDelay, 0f, 0f, true));
                break;

            case PlayerAttackAnimation.AttackType.BAirL:
                airAttackRoutine = StartCoroutine(AirAttackRoutine(
                    backAirDamage, backAirRange, backAirOffset, backAirHitDelay, backAirUpwardBias, 1f));
                break;

            case PlayerAttackAnimation.AttackType.BAirR:
                airAttackRoutine = StartCoroutine(AirAttackRoutine(
                    backAirDamage, backAirRange, backAirOffset, backAirHitDelay, backAirUpwardBias, -1f));
                break;

            case PlayerAttackAnimation.AttackType.FAirL:
                airAttackRoutine = StartCoroutine(AirAttackRoutine(
                    forwardAirDamage, forwardAirRange, forwardAirOffset,
                    forwardAirHitDelay, forwardAirUpwardBias, -1f));
                break;

            case PlayerAttackAnimation.AttackType.FAirR:
                airAttackRoutine = StartCoroutine(AirAttackRoutine(
                    forwardAirDamage, forwardAirRange, forwardAirOffset,
                    forwardAirHitDelay, forwardAirUpwardBias, 1f));
                break;
        }
    }

    private void Awake()
    {
        animator = GetComponentInChildren<Animator>();

        rb = GetComponent<Rigidbody2D>();
        movementScript = GetComponent<SceneTestMovement>();
        respawnPoint = transform.position; // Save initial position as default respawn

        spriteRenderer = GetComponentInChildren<SpriteRenderer>();


        if (playerControlsAsset != null)
        {
            var mapName = (playerID == 1) ? "Player1" : "Player2";
            var playerMap = playerControlsAsset.FindActionMap(mapName);

            if (playerMap != null)
            {
                playerMap.Enable();

                attackAction = playerMap.FindAction("Attack");
                moveAction = playerMap.FindAction("Move");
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

    }

    private void Update()
    {
        UpdateAttackPointPosition();

        if (movementScript != null && movementScript.IsGrounded == false) // or check hitstun flags if exposed
        {
            // Add checks here to block attacks during ledge grab or hitstun
        }

        if (attackAction != null && attackAction.triggered && Time.time >= lastAttackTime + attackDelay
            && !downTiltActive
            && !(movementScript != null && movementScript.IsAttackLocked)) // no new hits while locked into an attack
        {
            if (ShouldDownTilt())
            {
                // PlayerAttackAnimation plays the down tilt animation itself.
                downTiltRoutine = StartCoroutine(DownTiltRoutine());
            }
            else if (ShouldJab())
            {
                // The jab is the one attack the Animator plays from the trigger.
                SetAttackTrigger();

                jabRoutine = StartCoroutine(JabRoutine());
            }
            else if (ShouldDeferToAttackScript())
            {
                // Ground + a left/right direction: PlayerAttackAnimation decides tilt or dash
                // attack and calls OnAttackStarted, which does the hit.
            }
            else
            {
                PerformAttack();
            }

            lastAttackTime = Time.time;
        }

    }

    private void UpdateAttackPointPosition()
    {
        if (attackPoint == null) return;
        if (downTiltActive) return; // the down tilt places the hitbox itself

        Vector3 targetOffset = neutralOffset;

        if (moveAction != null)
        {
            Vector2 moveInput = moveAction.ReadValue<Vector2>();
            float horizontal = moveInput.x;
            float vertical = moveInput.y;

            // Determine offset based on where the stick is pointing right now
            if (vertical > 0.5f)
            {
                targetOffset = upOffset;
            }
            else if (vertical < -0.5f)
            {
                targetOffset = downOffset;
            }
            else if (Mathf.Abs(horizontal) > 0.3f)
            {
                targetOffset = sideOffset;
                // Face the offset in the direction of the horizontal input
                targetOffset.x = Mathf.Sign(horizontal) * Mathf.Abs(sideOffset.x);
            }
            else
            {
                // Neutral: Default to facing direction based on character scale
                float facingDir = Mathf.Sign(transform.localScale.x != 0 ? transform.localScale.x : 1f);
                targetOffset = neutralOffset;
                targetOffset.x = Mathf.Abs(neutralOffset.x) * facingDir;
            }
        }

        // Apply the position smoothly or instantly to the child object
        attackPoint.localPosition = targetOffset;
    }

    // Down tilt only exists on the ground: holding down while standing on it.
    // In the air, down + attack keeps using the normal downOffset hitbox (down air).
    private bool ShouldDownTilt()
    {
        if (movementScript == null || moveAction == null || rb == null)
            return false;

        bool grounded = movementScript.IsGrounded && rb.linearVelocity.y <= 0.1f;
        return grounded && moveAction.ReadValue<Vector2>().y < -0.5f;
    }

    // Standing on the ground holding left or right (not up / down).
    private bool ShouldDeferToAttackScript()
    {
        if (attackScript == null || !attackScript.isActiveAndEnabled)
            return false;

        if (movementScript == null || moveAction == null || rb == null)
            return false;

        bool grounded = movementScript.IsGrounded && rb.linearVelocity.y <= 0.1f;

        // The attack animation script selects and reports aerial attacks.
        if (!grounded)
            return true;

        Vector2 input = moveAction.ReadValue<Vector2>();
        return Mathf.Abs(input.x) > 0.3f;
    }

    // Angled up tilt: one hitbox up and to the side, launching up and away.
    private IEnumerator AngledUpTiltRoutine(float side)
    {
        if (upTiltAngledHitDelay > 0f)
            yield return new WaitForSeconds(upTiltAngledHitDelay);

        Vector2 hitPos = (Vector2)transform.position
                         + new Vector2(side * Mathf.Abs(upTiltAngledOffset.x), upTiltAngledOffset.y);

        Debug.Log($"Player {playerID} angled up tilt ({(side < 0 ? "left" : "right")})");
        DealHitsAt(hitPos, upTiltAngledRange, upTiltAngledDamage, side, null, upTiltAngledUpwardBias);

        sideTiltRoutine = null;
    }

    // Side tilt: one hitbox in front of the player, in the direction of the tilt.
    private IEnumerator SideTiltRoutine(float side)
    {
        if (sideTiltHitDelay > 0f)
            yield return new WaitForSeconds(sideTiltHitDelay);

        Vector2 hitPos = (Vector2)transform.position
                         + new Vector2(side * Mathf.Abs(sideTiltOffset.x), sideTiltOffset.y);

        Debug.Log($"Player {playerID} side tilt ({(side < 0 ? "left" : "right")})");
        DealHitsAt(hitPos, sideTiltRange, sideTiltDamage, side);

        sideTiltRoutine = null;
    }

    private Coroutine clearTriggerRoutine;

    // Sets the Animator's Attacking trigger, and takes it back after a moment if nothing used it.
    // A trigger nobody consumes stays set until something does, which used to cause a phantom
    // jab on landing, or an attack replaying by itself after the first one ended.
    private void SetAttackTrigger()
    {
        if (animator == null)
            return;

        animator.SetTrigger("Attacking");

        if (clearTriggerRoutine != null)
            StopCoroutine(clearTriggerRoutine);

        clearTriggerRoutine = StartCoroutine(ClearAttackTriggerAfterDelay());
    }

    private IEnumerator ClearAttackTriggerAfterDelay()
    {
        yield return new WaitForSeconds(0.15f);

        if (animator != null)
            animator.ResetTrigger("Attacking");

        clearTriggerRoutine = null;
    }

    // Jab: standing on the ground with no direction held.
    private bool ShouldJab()
    {
        if (movementScript == null || moveAction == null || rb == null)
            return false;

        bool grounded = movementScript.IsGrounded && rb.linearVelocity.y <= 0.1f;
        Vector2 input = moveAction.ReadValue<Vector2>();

        // Same thresholds PlayerAttackAnimation uses for "a direction is held".
        return grounded && Mathf.Abs(input.x) <= 0.3f && Mathf.Abs(input.y) <= 0.5f;
    }

    // Two hitboxes at once, one on each side of the player.
    private IEnumerator JabRoutine()
    {
        if (jabHitDelay > 0f)
            yield return new WaitForSeconds(jabHitDelay);

        Vector2 origin = transform.position;
        Vector2 rightPos = origin + new Vector2(Mathf.Abs(jabOffset.x), jabOffset.y);
        Vector2 leftPos = origin + new Vector2(-Mathf.Abs(jabOffset.x), jabOffset.y);

        // A target standing inside both boxes is only hit once.
        HashSet<PlayerDamage> alreadyHit = new HashSet<PlayerDamage>();

        Debug.Log($"Player {playerID} jab (both sides)");
        DealHitsAt(rightPos, jabRange, jabDamage, 1f, alreadyHit);
        DealHitsAt(leftPos, jabRange, jabDamage, -1f, alreadyHit);

        jabRoutine = null;
    }

    // Sweeps the hitbox right, then left, then right again.
    private IEnumerator DownTiltRoutine()
    {
        downTiltActive = true;
        float[] sweepSides = { 1f, -1f, 1f };

        if (downTiltFirstHitDelay > 0f)
            yield return new WaitForSeconds(downTiltFirstHitDelay);

        for (int i = 0; i < sweepSides.Length; i++)
        {
            float side = sweepSides[i];
            Vector3 offset = new Vector3(side * Mathf.Abs(downTiltOffset.x), downTiltOffset.y, 0f);

            Vector2 hitPos;
            if (attackPoint != null)
            {
                attackPoint.localPosition = offset;
                hitPos = attackPoint.position;
            }
            else
            {
                hitPos = (Vector2)transform.position + (Vector2)offset;
            }

            Debug.Log($"Player {playerID} down tilt sweep {i + 1} ({(side < 0 ? "left" : "right")})");
            DealHitsAt(hitPos, downTiltRange, downTiltDamage, side);

            if (i < sweepSides.Length - 1)
                yield return new WaitForSeconds(downTiltHitInterval);
        }

        downTiltActive = false;
        downTiltRoutine = null;
    }

    private void CancelAttackRoutines()
    {
        if (sideTiltRoutine != null)
            StopCoroutine(sideTiltRoutine);

        sideTiltRoutine = null;

        if (jabRoutine != null)
            StopCoroutine(jabRoutine);

        jabRoutine = null;

        if (downTiltRoutine != null)
            StopCoroutine(downTiltRoutine);

        downTiltRoutine = null;
        downTiltActive = false;
    }

    // Damages every other player inside the circle, launching them sideways away from this player.
    private void DealHitsAt(
        Vector2 position,
        float radius,
        float damage,
        float fallbackSide,
        HashSet<PlayerDamage> alreadyHit = null,
        float upwardBias = 0.3f,
        bool spikeDown = false)
    {
        Collider2D[] hitPlayers = Physics2D.OverlapCircleAll(position, radius, playerLayer);

        foreach (Collider2D hit in hitPlayers)
        {
            if (hit.gameObject == gameObject) continue;

            PlayerDamage enemyDamage = hit.GetComponent<PlayerDamage>();
            if (enemyDamage == null) continue;
            if (alreadyHit != null && !alreadyHit.Add(enemyDamage)) continue;

            float dx = hit.transform.position.x - transform.position.x;
            float dirX = Mathf.Abs(dx) > 0.01f ? Mathf.Sign(dx) : fallbackSide;
            Vector2 attackDirection = spikeDown
                ? Vector2.down
                : new Vector2(dirX, upwardBias);

            enemyDamage.TakeDamage(damage * OutgoingDamageMultiplier, attackDirection, OutgoingKnockbackMultiplier);
            Debug.Log($"{gameObject.name} hit {hit.gameObject.name}!");
        }
    }

    private void PerformAttack()
    {
        Debug.Log($"Player {playerID} performed an attack!");

        // Set the attackPoint's local position based on the calculated offset
        Vector2 checkPos = attackPoint != null ? (Vector2)attackPoint.position : (Vector2)transform.position;
        Collider2D[] hitPlayers = Physics2D.OverlapCircleAll(checkPos, attackRange, playerLayer);

        foreach (Collider2D hit in hitPlayers)
        {
            // You don't get hit
            if (hit.gameObject == gameObject) continue;

            // Check for PlayerDamage script
            PlayerDamage enemyDamage = hit.GetComponent<PlayerDamage>();
            if (enemyDamage != null)
            {
                // Calculate knockback based on attakers position
                Vector2 attackOrigin = attackPoint != null ? (Vector2)attackPoint.position : (Vector2)transform.position;
                Vector2 attackDirection = (hit.transform.position - transform.position).normalized;

                // upward bias
                attackDirection.y += 0.2f;

                // Deal damage and trigger knockback
                enemyDamage.TakeDamage(attackDamage * OutgoingDamageMultiplier, attackDirection, OutgoingKnockbackMultiplier);
                Debug.Log($"{gameObject.name} hit {hit.gameObject.name}!");
            }
        }
    }

    public void TakeDamage(float damageAmount, Vector2 attackDirection, float knockbackMultiplier = 1f)
    {
        Debug.Log("attack recieved. immune:" + isImmune);
        if (isImmune)
        {
            Debug.Log("Attack blocked");
            return;
        }

        SpawnHitEffect();

        CancelAttackRoutines();
        // Add damage %
        float finalDamage = damageAmount * IncomingDamageMultiplier;
        currentPercentage += finalDamage;

        float calculatedForce = (baseKnockback + (currentPercentage * percentageMultiplier)) * IncomingKnockbackMultiplier * knockbackMultiplier;

        rb.linearVelocity = Vector2.zero;

        StartCoroutine(HitstopAndLaunch(attackDirection, calculatedForce));
    }

    private IEnumerator HitstopAndLaunch(Vector2 direction, float force)
    {
        // 1. Freeze movement script and physics simulation completely for a split second
        movementScript.ApplyHitstun(hitstopDuration + hitstunDuration); // Keep input locked
        rb.simulated = false;

        // Wait in real-time for the hitstop freeze effect
        yield return new WaitForSecondsRealtime(hitstopDuration);

        // 2. Unfreeze physics
        rb.simulated = true;
        rb.linearVelocity = Vector2.zero;

        // 3. Apply the knockback
        rb.AddForce(direction.normalized * force, ForceMode2D.Impulse);

        // 4. Allow hitstun flight timer to finish counting down
        yield return new WaitForSecondsRealtime(hitstunDuration);
    }

    public void LoseStock()
    {
        Vector3 koPosition = transform.position;
        stocks--;
        Debug.Log($"Stock lost! Stocks remaining: {stocks}");

        SpawnKOParticles(koPosition);

        if (stocks > 0)
        {
            Respawn();
            // TODO: Perks for the player losing the stock
        }
        else
        {
            Debug.Log("Game Over!");
            gameObject.SetActive(false); // Hide player
        }
    }

    private void Respawn()
    {
        currentPercentage = 0f; // Reset damage
        rb.linearVelocity = Vector2.zero; // Clear momentum
        transform.position = respawnPoint; // Move back to spawn position

        Debug.Log("Respawn called - starting immunity frames");

        StartCoroutine(ImmunityFrames());
    }

    private void SpawnKOParticles(Vector3 koPosition)
    {
        if (koParticlesPrefab == null) return;

        Vector3 targetCenter = stageCenter != null ? stageCenter.position : Vector3.zero;
        Vector3 inwardDir = (targetCenter - koPosition).normalized;
        if (inwardDir.sqrMagnitude < 0.001f)
            inwardDir = Vector3.up;

        Quaternion rotation = Quaternion.LookRotation(inwardDir, Vector3.back);

        ParticleSystem instance = Instantiate(koParticlesPrefab, koPosition, rotation);
        var main = instance.main;
        main.loop = false;
        instance.Play();

        float lifetime = main.duration + main.startLifetime.constantMax;
        Destroy(instance.gameObject, lifetime + 0.1f);
    }

    private void OnDrawGizmosSelected()
    {
        Vector2 drawPos = attackPoint != null ? (Vector2)attackPoint.position : (Vector2)transform.position;
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(drawPos, attackRange);

        // Angled up tilt hitboxes (orange): up and to each side.
        Gizmos.color = new Color(1f, 0.5f, 0f);
        Vector3 upTiltCenter = transform.position;
        Gizmos.DrawWireSphere(upTiltCenter + new Vector3(Mathf.Abs(upTiltAngledOffset.x), upTiltAngledOffset.y, 0f), upTiltAngledRange);
        Gizmos.DrawWireSphere(upTiltCenter + new Vector3(-Mathf.Abs(upTiltAngledOffset.x), upTiltAngledOffset.y, 0f), upTiltAngledRange);

        // Side tilt hitboxes (magenta): in front of the player, both directions shown.
        Gizmos.color = Color.magenta;
        Vector3 tiltCenter = transform.position;
        Gizmos.DrawWireSphere(tiltCenter + new Vector3(Mathf.Abs(sideTiltOffset.x), sideTiltOffset.y, 0f), sideTiltRange);
        Gizmos.DrawWireSphere(tiltCenter + new Vector3(-Mathf.Abs(sideTiltOffset.x), sideTiltOffset.y, 0f), sideTiltRange);

        // Jab hitboxes (cyan): one on each side of the player.
        Gizmos.color = Color.cyan;
        Vector3 center = transform.position;
        Gizmos.DrawWireSphere(center + new Vector3(Mathf.Abs(jabOffset.x), jabOffset.y, 0f), jabRange);
        Gizmos.DrawWireSphere(center + new Vector3(-Mathf.Abs(jabOffset.x), jabOffset.y, 0f), jabRange);

        // Down Air hitboxes (blue): directly below the player, in a cross shape.
        Gizmos.color = Color.blue;
        Vector3 downAirCenter = transform.position;
        Gizmos.DrawWireSphere(
            downAirCenter + new Vector3(Mathf.Abs(downAirOffset.x), downAirOffset.y, 0f),
            downAirRange);
        Gizmos.DrawWireSphere(
            downAirCenter + new Vector3(-Mathf.Abs(downAirOffset.x), downAirOffset.y, 0f),
            downAirRange);
        Gizmos.DrawWireSphere(
            downAirCenter + new Vector3(0f, downAirOffset.y, 0f),
            downAirRange);
    }

    // Helper getters for UI display
    public float GetPercentage() => currentPercentage;
    public int GetStocks() => stocks;
    private IEnumerator ImmunityFrames()
    {
        isImmune = true;

        Debug.Log("IMMUNITY ACTIVATED!");

        float timer = 0f;

        while (timer < immunityDuration)
        {
            if (spriteRenderer != null)
            {
                spriteRenderer.enabled = !spriteRenderer.enabled;
            }

            yield return new WaitForSeconds(flashInterval);

            timer += flashInterval;
        }

        if (spriteRenderer != null)
        {
            spriteRenderer.enabled = true;
        }

        isImmune = false;

        Debug.Log("IMMUNITY ENDED!");
    }

    private void SpawnHitEffect()
    {
        if (explosionEffectPrefab == null)
        {
            Debug.LogWarning($"Explosion Effect Prefab is not assigned on {gameObject.name}.", this);
            return;
        }

        GameObject effect = Instantiate(
            explosionEffectPrefab,
            transform.position,
            Quaternion.identity);

        Animator effectAnimator = effect.GetComponent<Animator>();
        if (effectAnimator != null && !string.IsNullOrEmpty(explosionTrigger))
            effectAnimator.SetTrigger(explosionTrigger);

        Destroy(effect, explosionEffectLifetime);
    }

    private IEnumerator AirAttackRoutine(
        float damage,
        float range,
        Vector2 offset,
        float hitDelay,
        float upwardBias,
        float side,
        bool spikeDown = false)
    {
        if (hitDelay > 0f)
            yield return new WaitForSeconds(hitDelay);

        Vector2 hitPos = (Vector2)transform.position
                         + new Vector2(Mathf.Abs(offset.x) * side, offset.y);

        DealHitsAt(hitPos, range, damage, side, null, upwardBias, spikeDown);
        airAttackRoutine = null;
    }
}