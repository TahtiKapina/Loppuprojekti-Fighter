using UnityEngine;
using UnityEngine.SceneManagement;

public class DevTool : MonoBehaviour
{
    private void Update()
    {
        RestartGame();
        DamageallPlayers();
    }

    public void RestartGame()
    {
        if (Input.GetKeyDown(KeyCode.Alpha6))
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }

    public void DamageallPlayers()
    {
        if (Input.GetKeyDown(KeyCode.Alpha0))
        {
            PlayerDamage[] allPlayers = FindObjectsByType<PlayerDamage>(FindObjectsSortMode.None);

            foreach (PlayerDamage player in allPlayers)
            {
                player.currentPercentage = 300f;
            }
        }
    }
}
