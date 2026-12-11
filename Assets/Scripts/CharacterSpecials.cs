using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;


public class CharacterSpecials : MonoBehaviour
{
    public enum RollOutcome
    {
        Heal,
        SelfDamage,
        SpeedBoost,
        SpeedDown,
        GlassCannon,
        Armored
    }

    [Header("Setup")]
    [SerializeField] private int playerID = 1;
    [SerializeField] private InputActionAsset playerControlsAsset;
    [SerializeField] private string rollActionName = "Roll"; // Or "Roll"

    [Header("Roll Settings")]
    [SerializeField] private float rollCooldown = 6f;
    [SerializeField] private float healAmount = 20f;
    [SerializeField] private float selfDamageAmount = 15f;
    [SerializeField] private float speedBoostDuration = 3f;
    [SerializeField] private float boostedMoveSpeed = 10f;
    [SerializeField] private float slowedMoveSpeed = 3f;

    [Header("Glass Cannon & Armored Settings")]
    [SerializeField] private float modifierDuration = 5f;
    [SerializeField] private float glassCannonDamageDealtMultiplier = 1.5f;
    [SerializeField] private float glassCannonKnockbackDealtMultiplier = 1.35f;
    [SerializeField] private float glassCannonDamageTakenMultiplier = 1.5f;
    [SerializeField] private float glassCannonKnockbackTakenMultiplier = 1.35f;
    [SerializeField] private float armoredDamageTakenMultiplier = 0.65f;
    [SerializeField] private float armoredKnockbackTakenMultiplier = 0.7f;

    [SerializeField] private ParticleSystem glassCannonParticles;
    [SerializeField] private ParticleSystem armoredParticles;

    private Coroutine modifierCoroutine;

    [Header("Visual Feedback")]
    [SerializeField] private RollSpinnerUI rollSpinnerUI;
    [SerializeField] private TextMeshProUGUI rollPopupText; // World-space TMP above player
    [SerializeField] private float popupDuration = 1.2f;
    [SerializeField] private ParticleSystem healParticles;
    [SerializeField] private ParticleSystem damageParticles;
    [SerializeField] private ParticleSystem speedBoostParticles;
    [SerializeField] private ParticleSystem speedDownParticles;

    private PlayerDamage playerDamage;
    private SceneTestMovement movementScript;
    private InputAction rollAction;
    private float nextRollTime = 0f;
    private float savedBaseSpeed = -1f;
    private Coroutine popupCoroutine;
    private Coroutine speedCoroutine;
    public float CooldownRemaining => Mathf.Max(0f, nextRollTime - Time.time);
    public bool IsReady => Time.time >= nextRollTime;

    public void Awake()
    {
        playerDamage = GetComponent<PlayerDamage>();
        movementScript = GetComponent<SceneTestMovement>();

        if (movementScript != null)
            savedBaseSpeed = movementScript.MoveSpeed;

        if (playerControlsAsset != null)
        {
            string mapName = (playerID == 1) ? "Player1" : "Player2";
            var playerMap = playerControlsAsset.FindActionMap(mapName);
            if (playerMap != null)
            {
                playerMap.Enable();
                rollAction = playerMap.FindAction(rollActionName);

                if (rollAction == null)
                    Debug.LogError($"Could not find '{rollActionName}' action in map: {mapName}");
            }
            else
            {
                Debug.LogError($"Could not find Action Map: {mapName}");
            }
        }

        if (rollPopupText != null)
            rollPopupText.gameObject.SetActive(false);
    }

    private void OnDisable()
    {
        RestoreSpeed();
        ResetDamageAndKnockbackModifiers();
        StopLoopingEffectParticles();

        if (rollPopupText != null)
            rollPopupText.gameObject.SetActive(false);
    }

    private void Update()
    {
        bool alreadySpinning = rollSpinnerUI != null && rollSpinnerUI.IsSpinning;
        if (rollAction != null && rollAction.WasPressedThisFrame() && IsReady && !alreadySpinning)
        {
            TriggerRoll();
        }
    }

    public void TriggerRoll()
    {
        nextRollTime = Time.time + rollCooldown;

        if (rollSpinnerUI != null)
        {
            rollSpinnerUI.StartSpin(this);
            return;
        }

        // Weighted or equal roll: 30% Heal, 20% Self-Damage, 30% Speed/Bonus, 20% Speed Down
        float roll = Random.value;
        if (roll < 0.30f)
        {
            ApplyOutcome(RollOutcome.Heal);
        }
        else if (roll < 0.50f)
        {
            ApplyOutcome(RollOutcome.SelfDamage);
        }
        else if (roll < 0.80f)
        {
            ApplyOutcome(RollOutcome.SpeedBoost);
        }
        else
        {
            ApplyOutcome(RollOutcome.SpeedDown);
        }
    }

    private void ApplyOutcome(RollOutcome outcome)
    {
        switch (outcome)
        {
            case RollOutcome.Heal:
                if (playerDamage != null)
                {
                    playerDamage.currentPercentage = Mathf.Max(0f, playerDamage.currentPercentage - healAmount);
                }
                if (healParticles != null) healParticles.Play();
                else Debug.LogWarning("Heal particles not assigned!");

                ShowPopup($"+HEAL (-{healAmount:F0}%)", Color.green);
                Debug.Log($"Player {playerID} rolled HEAL! (-{healAmount:F0}%)");
                break;

            case RollOutcome.SelfDamage:
                if (playerDamage != null)
                {
                    playerDamage.currentPercentage += selfDamageAmount;
                }
                if (damageParticles != null) damageParticles.Play();
                else Debug.LogWarning("Damage particles not assigned!");

                ShowPopup($"BACKFIRE! (+{selfDamageAmount:F0}%)", new Color(1f, 0.25f, 0.25f));
                Debug.Log($"Player {playerID} rolled SELF-DAMAGE! (+{selfDamageAmount:F0}%)");
                break;

            case RollOutcome.SpeedBoost:
                SetTemporaryMoveSpeed(boostedMoveSpeed);
                if (speedBoostParticles != null) speedBoostParticles.Play();

                ShowPopup("SPEED UP!", Color.cyan);
                Debug.Log($"Player {playerID} rolled SPEED BOOST!");
                break;

            case RollOutcome.SpeedDown:
                SetTemporaryMoveSpeed(slowedMoveSpeed);
                if (speedDownParticles != null) speedDownParticles.Play();

                ShowPopup("SLOWED!", new Color(1f, 0.65f, 0.1f));
                Debug.Log($"Player {playerID} rolled SPEED DOWN!");
                break;
            case RollOutcome.GlassCannon:
                SetDamageAndKnockbackModifiers(
                    glassCannonDamageTakenMultiplier,
                    glassCannonKnockbackTakenMultiplier,
                    glassCannonDamageDealtMultiplier,
                    glassCannonKnockbackDealtMultiplier);
                if (glassCannonParticles != null) glassCannonParticles.Play();

                ShowPopup("GLASS CANNON!", new Color(1f, 0.35f, 0.8f));
                Debug.Log($"Player {playerID} rolled GLASS CANNON!");
                break;

            case RollOutcome.Armored:
                SetDamageAndKnockbackModifiers(
                    armoredDamageTakenMultiplier,
                    armoredKnockbackTakenMultiplier,
                    1f,
                    1f);
                if (armoredParticles != null) armoredParticles.Play();

                ShowPopup("ARMORED!", new Color(0.75f, 0.85f, 1f));
                Debug.Log($"Player {playerID} rolled ARMORED!");
                break;
        }
    }

    private void SetTemporaryMoveSpeed(float targetSpeed)
    {
        if (movementScript == null) return;

        if (savedBaseSpeed < 0f)
            savedBaseSpeed = movementScript.MoveSpeed;

        if (speedCoroutine != null)
            StopCoroutine(speedCoroutine);

        if (speedBoostParticles != null)
            speedBoostParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (speedDownParticles != null)
            speedDownParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        speedCoroutine = StartCoroutine(TemporarySpeedRoutine(targetSpeed));
    }

    private IEnumerator TemporarySpeedRoutine(float targetSpeed)
    {
        movementScript.MoveSpeed = targetSpeed;
        yield return new WaitForSeconds(speedBoostDuration);
        RestoreSpeed();

        if (speedBoostParticles != null)
            speedBoostParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (speedDownParticles != null)
            speedDownParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        speedCoroutine = null;
    }

    private void RestoreSpeed()
    {
        if (movementScript != null && savedBaseSpeed >= 0f)
        {
            movementScript.MoveSpeed = savedBaseSpeed;
        }
    }

    private void SetDamageAndKnockbackModifiers(float damageTakenMult,
        float knockbackTakenMult,
        float damageDealtMult,
        float knockbackDealtMult)
    {
        if (playerDamage == null) return;

        if (modifierCoroutine != null)
            StopCoroutine(modifierCoroutine);

        if (glassCannonParticles != null)
            glassCannonParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (armoredParticles != null)
            armoredParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        modifierCoroutine = StartCoroutine(
            ModifierRoutine(damageTakenMult, knockbackTakenMult, damageDealtMult, knockbackDealtMult));
    }

    private IEnumerator ModifierRoutine(float damageTakenMult,
        float knockbackTakenMult,
        float damageDealtMult,
        float knockbackDealtMult)
    {
        playerDamage.IncomingDamageMultiplier = damageTakenMult;
        playerDamage.IncomingKnockbackMultiplier = knockbackTakenMult;
        playerDamage.OutgoingDamageMultiplier = damageDealtMult;
        playerDamage.OutgoingKnockbackMultiplier = knockbackDealtMult;

        yield return new WaitForSeconds(modifierDuration);

        ResetDamageAndKnockbackModifiers();

        if (glassCannonParticles != null)
            glassCannonParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (armoredParticles != null)
            armoredParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        modifierCoroutine = null;
    }

    private void ResetDamageAndKnockbackModifiers()
    {
        if (playerDamage != null)
        {
            playerDamage.IncomingDamageMultiplier = 1f;
            playerDamage.IncomingKnockbackMultiplier = 1f;
            playerDamage.OutgoingDamageMultiplier = 1f;
            playerDamage.OutgoingKnockbackMultiplier = 1f;
        }
    }

    private void ShowPopup(string message, Color color)
    {
        if (rollPopupText == null) return;

        if (popupCoroutine != null)
            StopCoroutine(popupCoroutine);

        popupCoroutine = StartCoroutine(PopupRoutine(message, color));
    }

    private void StopLoopingEffectParticles()
    {
        if (speedBoostParticles != null)
            speedBoostParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        if (speedDownParticles != null)
            speedDownParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        if (glassCannonParticles != null)
            glassCannonParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        if (armoredParticles != null)
            armoredParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    private IEnumerator PopupRoutine(string message, Color color)
    {
        rollPopupText.gameObject.SetActive(true);
        rollPopupText.text = message;
        rollPopupText.color = color;

        yield return new WaitForSeconds(popupDuration);

        rollPopupText.gameObject.SetActive(false);
        popupCoroutine = null;
    }
}
