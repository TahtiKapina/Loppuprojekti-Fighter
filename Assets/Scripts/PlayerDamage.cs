using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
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

    [Header("Knockback Settings")]
    [SerializeField] private float baseKnockback = 10f;
    [SerializeField] private float percentageMultiplier = 0.05f;
    [Header("Immunity Settings")]
    [SerializeField] private float hitstopDuration = 0.07f;
    [SerializeField] private float hitstopPerPercent = 0.0005f; // +0.05s at 100%
    [SerializeField] private float maxHitstopDuration = 0.14f;
    [SerializeField] private float hitstunDuration = 0.2f;
    [SerializeField] private float immunityDuration = 3f;
    [SerializeField] private float flashInterval = 0.15f;

    [Header("Particle Effects")]
    [SerializeField] private ParticleSystem hitParticlesPrefab;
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

    private Coroutine sideTiltRoutine;
    private PlayerAttackAnimation attackScript;

    private Rigidbody2D rb;
    private SceneTestMovement movementScript;
    [SerializeField] private InputActionAsset playerControlsAsset;
    private InputAction moveAction;
    private InputAction attackAction;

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

            case PlayerAttackAnimation.AttackType.LDash:
            case PlayerAttackAnimation.AttackType.RDash:
                // Dash attack keeps the generic hit for now. The attack script already plays its animation.
                PerformAttack(false);
                break;
        }
    }

    private void Awake()
    {
        animator = GetComponent<Animator>();

        rb = GetComponent<Rigidbody2D>();
        movementScript = GetComponent<SceneTestMovement>();
        respawnPoint = transform.position; // Save initial position as default respawn

        spriteRenderer = GetComponent<SpriteRenderer>();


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
            && !(movementScript != null && movementScript.IsDashing)) // no new hits while locked into an attack
        {
            if (ShouldDownTilt())
            {
                // Same trigger PerformAttack fires, so the Animator still plays the attack animation.
                if (animator != null)
                    animator.SetTrigger("Attacking");

                downTiltRoutine = StartCoroutine(DownTiltRoutine());
            }
            else if (ShouldJab())
            {
                // Same trigger PerformAttack fires, so the Animator still plays the jab animation.
                if (animator != null)
                    animator.SetTrigger("Attacking");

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
        Vector2 input = moveAction.ReadValue<Vector2>();

        return grounded && Mathf.Abs(input.x) > 0.3f && Mathf.Abs(input.y) <= 0.5f;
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
    private void DealHitsAt(Vector2 position, float radius, float damage, float fallbackSide, HashSet<PlayerDamage> alreadyHit = null)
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

            enemyDamage.TakeDamage(damage, new Vector2(dirX, 0.3f));
            Debug.Log($"{gameObject.name} hit {hit.gameObject.name}!");
        }
    }

    private void PerformAttack(bool playAnimation = true)
    {
        Debug.Log($"Player {playerID} performed an attack!");

        // Set the attackPoint's local position based on the calculated offset
        Vector2 checkPos = attackPoint != null ? (Vector2)attackPoint.position : (Vector2)transform.position;
        if (playAnimation && animator != null)
            animator.SetTrigger("Attacking");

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
                enemyDamage.TakeDamage(attackDamage, attackDirection);
                Debug.Log($"{gameObject.name} hit {hit.gameObject.name}!");
            }
        }
    }

    public void TakeDamage(float damageAmount, Vector2 attackDirection)
    {
        Debug.Log("attack recieved. immune:" + isImmune);
        if (isImmune)
        {
            Debug.Log("Attack blocked");
            return;
        }

        CancelAttackRoutines();
        // Add damage %
        currentPercentage += damageAmount;

        float calculatedForce = baseKnockback + (currentPercentage * percentageMultiplier);
        float scaledHitstop = Mathf.Min(maxHitstopDuration,hitstopDuration + (currentPercentage * hitstopPerPercent));

        SpawnHitParticles(transform.position, attackDirection);

        rb.linearVelocity = Vector2.zero;

        StartCoroutine(HitstopAndLaunch(attackDirection, calculatedForce, scaledHitstop));
    }

    private void SpawnHitParticles(Vector3 hitPosition, Vector2 hitDirection)
    {
        if (hitParticlesPrefab == null) return;

        float angle = hitDirection.sqrMagnitude > 0.001f
            ? Mathf.Atan2(hitDirection.y, hitDirection.x) * Mathf.Rad2Deg
            : 0f;

        ParticleSystem instance = Instantiate(hitParticlesPrefab, hitPosition, Quaternion.Euler(0f, 0f, angle));
        var main = instance.main;
        main.loop = false;
        instance.Play();

        float lifetime = main.duration + main.startLifetime.constantMax;
        Destroy(instance.gameObject, lifetime + 0.1f);
    }

    private IEnumerator HitstopAndLaunch(Vector2 direction, float force, float freezeDuration)
    {
        // 1. Freeze movement script and physics simulation completely for a split second
        movementScript.ApplyHitstun(freezeDuration + hitstunDuration); // Keep input locked
        rb.simulated = false;

        // Wait in real-time for the hitstop freeze effect
        yield return new WaitForSecondsRealtime(freezeDuration);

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
        stocks--;
        Debug.Log($"Stock lost! Stocks remaining: {stocks}");
        
        SpawnKOParticles(transform.position);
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

    private void SpawnKOParticles(Vector3 koPosition)
    {
        if (koParticlesPrefab == null) return;

        Vector3 targetCenter = stageCenter != null ? stageCenter.position : Vector3.zero;
        Vector3 inwardDir = (targetCenter - koPosition).normalized;
        if (inwardDir.sqrMagnitude < 0.001f)
            inwardDir = Vector3.up;

        // Points the Cone's +Z emission axis inward toward the stage
        Quaternion rotation = Quaternion.LookRotation(inwardDir, Vector3.back);

        ParticleSystem instance = Instantiate(koParticlesPrefab, koPosition, rotation);
        var main = instance.main;
        main.loop = false;
        instance.Play();

        float lifetime = main.duration + main.startLifetime.constantMax;
        Destroy(instance.gameObject, lifetime + 0.1f);
    }

    private void Respawn()
    {
        currentPercentage = 0f; // Reset damage
        rb.linearVelocity = Vector2.zero; // Clear momentum
        transform.position = respawnPoint; // Move back to spawn position

        Debug.Log("Respawn called - starting immunity frames");

        StartCoroutine(ImmunityFrames());
    }

    private void OnDrawGizmosSelected()
    {
        Vector2 drawPos = attackPoint != null ? (Vector2)attackPoint.position : (Vector2)transform.position;
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(drawPos, attackRange);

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
}