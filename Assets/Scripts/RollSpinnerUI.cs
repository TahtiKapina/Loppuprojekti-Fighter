using System;
using System.Collections;
using TMPro;
using UnityEngine;

public class RollSpinnerUI : MonoBehaviour
{
    [Serializable]
    public struct SpinnerEntry
    {
        public CharacterSpecials.RollOutcome outcome;
        public string label;
        public Color color;
        [Range(0f, 1f)] public float weight;
    }

    [Header("UI & Timing")]
    [SerializeField] private TextMeshProUGUI spinnerText;
    [SerializeField] private float spinDuration = 0.85f;
    [SerializeField] private float startInterval = 0.045f;
    [SerializeField] private float endInterval = 0.14f;
    [SerializeField] private float resultHoldDuration = 0.75f;

    [Header("Roll Options")]
    [SerializeField] private SpinnerEntry[] entries = new SpinnerEntry[]
    {
        new SpinnerEntry { outcome = CharacterSpecials.RollOutcome.Heal, label = "HEAL!", color = Color.green, weight = 0.30f },
        new SpinnerEntry { outcome = CharacterSpecials.RollOutcome.SelfDamage, label = "BACKFIRE!", color = new Color(1f, 0.25f, 0.25f), weight = 0.20f },
        new SpinnerEntry { outcome = CharacterSpecials.RollOutcome.SpeedBoost, label = "SPEED UP!", color = Color.cyan, weight = 0.30f },
        new SpinnerEntry { outcome = CharacterSpecials.RollOutcome.SpeedDown, label = "SLOWED!", color = new Color(1f, 0.65f, 0.1f), weight = 0.20f },
        new SpinnerEntry { outcome = CharacterSpecials.RollOutcome.GlassCannon, label = "GLASS CANNON!", color = new Color(1f, 0.35f, 0.8f), weight = 0.15f },
        new SpinnerEntry { outcome = CharacterSpecials.RollOutcome.Armored, label = "ARMORED!", color = new Color(0.75f, 0.85f, 1f), weight = 0.15f }
    };

    private bool startingSpin;

    private Coroutine spinRoutine;
    public bool IsSpinning => spinRoutine != null;

    private void Awake()
    {
        if (spinnerText == null)
            spinnerText = GetComponent<TextMeshProUGUI>();

        if (!startingSpin)
            gameObject.SetActive(false);
    }

    private void OnDisable()
    {
        if (spinRoutine != null)
        {
            StopCoroutine(spinRoutine);
            spinRoutine = null;
        }
    }

    public void StartSpin(CharacterSpecials targetSpecials)
    {
        if (entries == null || entries.Length == 0 || targetSpecials == null)
            return;

        if (spinRoutine != null)
            StopCoroutine(spinRoutine);

        startingSpin = true;               
        gameObject.SetActive(true);
        startingSpin = false;

        spinRoutine = StartCoroutine(SpinRoutine(targetSpecials));
    }

    private IEnumerator SpinRoutine(CharacterSpecials targetSpecials)
    {
        SpinnerEntry chosen = PickWeightedEntry();

        float elapsed = 0f;
        int index = 0;

        while (elapsed < spinDuration)
        {
            SpinnerEntry current = entries[index % entries.Length];
            if (spinnerText != null)
            {
                spinnerText.text = current.label;
                spinnerText.color = current.color;
            }

            index++;
            float progress = Mathf.Clamp01(elapsed / spinDuration);
            float interval = Mathf.Lerp(startInterval, endInterval, progress);

            yield return new WaitForSeconds(interval);
            elapsed += interval;
        }

        // Land on the chosen outcome and tell CharacterSpecials to apply it
        if (spinnerText != null)
        {
            spinnerText.text = chosen.label;
            spinnerText.color = chosen.color;
        }

        targetSpecials.GetType() 
            .GetMethod("ApplyOutcome", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
            ?.Invoke(targetSpecials, new object[] { chosen.outcome });

        yield return new WaitForSeconds(resultHoldDuration);

        spinRoutine = null;
        gameObject.SetActive(false);
    }

    private SpinnerEntry PickWeightedEntry()
    {
        float totalWeight = 0f;
        for (int i = 0; i < entries.Length; i++)
        {
            if (entries[i].weight > 0f)
                totalWeight += entries[i].weight;
        }

        if (totalWeight <= 0f)
            return entries[UnityEngine.Random.Range(0, entries.Length)];

        float pick = UnityEngine.Random.value * totalWeight;
        float cumulative = 0f;

        for (int i = 0; i < entries.Length; i++)
        {
            if (entries[i].weight <= 0f) continue;
            cumulative += entries[i].weight;
            if (pick <= cumulative)
                return entries[i];
        }

        return entries[entries.Length - 1];
    }
}