using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public class UIManager : MonoBehaviour
{
    [Header("General UI References")]
    [SerializeField] private GameObject WinnerText;

    [Header("Player 1 UI References")]
    [SerializeField] private PlayerDamage player1Stats;
    [SerializeField] private TextMeshProUGUI p1PercentageText;
    [SerializeField] private GameObject[] p1StockIcons;

    [Header("Player 2 UI References")]
    [SerializeField] private PlayerDamage player2Stats;
    [SerializeField] private TextMeshProUGUI p2PercentageText;
    [SerializeField] private GameObject[] p2StockIcons;

    [Header("Pause Menu Reference")]
    [SerializeField] private GameObject Pausemenu;

    [Header("Damage Color Settings")]
    [SerializeField] private Color lowDamageColor = Color.white;                    // 0% - 49%
    [SerializeField] private Color midDamageColor = new Color(1f, 0.85f, 0.2f);   // 50% - 99%
    [SerializeField] private Color highDamageColor = new Color(1f, 0.5f, 0.1f);   // 100% - 149%
    [SerializeField] private Color criticalDamageColor = new Color(1f, 0.15f, 0.15f); // 150%+
    [SerializeField] private float maxColorPercent = 180f;

    void Update()
    {
        UpdatePlayerUI(player1Stats, p1PercentageText, p1StockIcons);
        UpdatePlayerUI(player2Stats, p2PercentageText, p2StockIcons);
        Winner();
        PauseMenu();
    }

    private void UpdatePlayerUI(PlayerDamage stats, TextMeshProUGUI percentageText, GameObject[] stockIcons)
    {
        if (stats == null) return;

        float currentPercent = stats.GetPercentage();

        if (percentageText != null)
        {
            percentageText.text = $"{currentPercent:F0}%";
            percentageText.color = GetDamageColor(currentPercent);
        }

        int currentStocks = stats.GetStocks();
        for(int i = 0; i < stockIcons.Length; i++)
        {
            if (stockIcons[i] != null)
            {
                stockIcons[i].SetActive(i < currentStocks);
            }
        }
    }

    private Color GetDamageColor(float damagePercent)
    {
        if (damagePercent < 50f)
        {
            return Color.Lerp(lowDamageColor, midDamageColor, damagePercent / 50f);
        }
        else if (damagePercent < 100f)
        {
            return Color.Lerp(midDamageColor, highDamageColor, (damagePercent - 50f) / 50f);
        }
        else
        {
            float t = Mathf.Clamp01((damagePercent - 100f) / (maxColorPercent - 100f));
            return Color.Lerp(highDamageColor, criticalDamageColor, t);
        }
    }

    private void Winner()
    {
        if (player1Stats.GetStocks() <= 0 && WinnerText.activeSelf == false)
        {
            WinnerText.SetActive(true);
            WinnerText.GetComponent<TextMeshProUGUI>().text = "Player 2 Wins!";
            Debug.Log("Player 2 Wins!");
        }
        else if (player2Stats.GetStocks() <= 0 && WinnerText.activeSelf == false)
        {
            WinnerText.SetActive(true);
            WinnerText.GetComponent<TextMeshProUGUI>().text = "Player 1 Wins!";
            Debug.Log("Player 1 Wins!");
        }
    }

    private void PauseMenu()
    {
        if((Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.JoystickButton7)) && !Pausemenu.activeSelf)
        {
            Pausemenu.SetActive(true);

            Time.timeScale = 0f;
        }

        else if ((Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.JoystickButton7)) && Pausemenu.activeSelf)
        {
            Pausemenu.SetActive(false);

            Time.timeScale = 1f;
        }
    }

    public void Continue()
    {
        Pausemenu.SetActive(false);
        Time.timeScale = 1f;
    }

    public void RestartGame()
    {
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        Time.timeScale = 1f;
    }

    public void MainMenu()
    {
        SceneManager.LoadScene("main menu");
    }
}
