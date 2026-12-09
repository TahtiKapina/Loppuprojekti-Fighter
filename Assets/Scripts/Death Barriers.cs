using UnityEngine;
using UnityEngine.SceneManagement;

public class DeathBarriers : MonoBehaviour
{
    public GameObject restartButton;
    public GameObject mainMenuButton;
    public string mainMenuSceneName = "MainMenu";

    private bool gameOverTriggered = false;

    private void Start()
    {
        restartButton.SetActive(false);
        mainMenuButton.SetActive(false);
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        PlayerDamage player = collision.GetComponent<PlayerDamage>();

        if (player != null)
        {
            player.LoseStock();

            Debug.Log("Player has lost a life!");

            // Check if player has lost all 3 lives
            if (!gameOverTriggered && player.stocks <= 0)
            {
                gameOverTriggered = true;

                Debug.Log("GAME OVER!");

                restartButton.SetActive(true);
                mainMenuButton.SetActive(true);
            }
        }
    }

    public void RestartGame()
    {
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);

        Time.timeScale = 1f;
    }

    public void GoToMainMenu()
    {
        SceneManager.LoadScene(mainMenuSceneName);
    }
}