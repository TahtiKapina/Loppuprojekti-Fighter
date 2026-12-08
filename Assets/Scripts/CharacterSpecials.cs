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
        SpeedDown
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

    [Header("Visual Feedback")]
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

        if (rollPopupText != null)
            rollPopupText.gameObject.SetActive(false);
    }

    private void Update()
    {
        if (rollAction != null && rollAction.WasPressedThisFrame() && IsReady)
        {
            TriggerRoll();
        }
    }

    public void TriggerRoll()
    {
        nextRollTime = Time.time + rollCooldown;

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
        }
    }

    private void SetTemporaryMoveSpeed(float targetSpeed)
    {
        if (movementScript == null) return;

        if (savedBaseSpeed < 0f)
            savedBaseSpeed = movementScript.MoveSpeed;

        if (speedCoroutine != null)
            StopCoroutine(speedCoroutine);

        speedCoroutine = StartCoroutine(TemporarySpeedRoutine(targetSpeed));
    }

    private IEnumerator TemporarySpeedRoutine(float targetSpeed)
    {
        movementScript.MoveSpeed = targetSpeed;
        yield return new WaitForSeconds(speedBoostDuration);
        RestoreSpeed();
        speedCoroutine = null;
    }

    private void RestoreSpeed()
    {
        if (movementScript != null && savedBaseSpeed >= 0f)
        {
            movementScript.MoveSpeed = savedBaseSpeed;
        }
    }

    private void ShowPopup(string message, Color color)
    {
        if (rollPopupText == null) return;

        if (popupCoroutine != null)
            StopCoroutine(popupCoroutine);

        popupCoroutine = StartCoroutine(PopupRoutine(message, color));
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
