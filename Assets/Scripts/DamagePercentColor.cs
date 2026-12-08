using UnityEngine;
using TMPro;

public class DamagePercentColor : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI percentText;
    [SerializeField] private Color lowDamageColor = Color.white;      // 0% - 49%
    [SerializeField] private Color midDamageColor = new Color(1f, 0.85f, 0.2f); // 50% - 99%
    [SerializeField] private Color highDamageColor = new Color(1f, 0.5f, 0.1f); // 100% - 149%
    [SerializeField] private Color criticalDamageColor = new Color(1f, 0.15f, 0.15f); // 150%+
    [SerializeField] private float maxColorPercent = 180f;

    public void UpdateDamageDisplay(float damagePercent)
    {
        if (percentText == null) return;

        percentText.text = $"{Mathf.FloorToInt(damagePercent)}%";

        Color targetColor;
        if (damagePercent < 50f)
        {
            targetColor = Color.Lerp(lowDamageColor, midDamageColor, damagePercent / 50f);
        }
        else if (damagePercent < 100f)
        {
            targetColor = Color.Lerp(midDamageColor, highDamageColor, (damagePercent - 50f) / 50f);
        }
        else
        {
            float t = Mathf.Clamp01((damagePercent - 100f) / (maxColorPercent - 100f));
            targetColor = Color.Lerp(highDamageColor, criticalDamageColor, t);
        }

        percentText.color = targetColor;
    }
}
