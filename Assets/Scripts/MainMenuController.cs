using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenuController : MonoBehaviour
{
    [Header("Panels")]
    public GameObject mainMenuPanel;
    public GameObject settingsPanel;
    public GameObject creditsPanel;

    [Header("Controller First Selected")]
    public GameObject firstMainMenuButton;
    public GameObject firstSettingsSelectable;
    public GameObject firstCreditsSelectable;
    public GameObject returnFromSettingsButton;
    public GameObject returnFromCreditsButton;

    [Header("Settings")]
    public Slider volumeSlider;

    [Header("Game Scene")]
    public string gameSceneName = "GameScene";

    void Start()
    {   
        if (volumeSlider != null)
        {
            volumeSlider.value = AudioListener.volume;
            volumeSlider.onValueChanged.AddListener(SetVolume);
        }
        ShowMainMenu(firstMainMenuButton);
    }

    public void PlayGame()
    {
        SceneManager.LoadScene(gameSceneName);
    }

    public void OpenSettings()
    {
        mainMenuPanel.SetActive(false);
        settingsPanel.SetActive(true);
        creditsPanel.SetActive(false);

        SelectUIObject(firstSettingsSelectable);
    }

    public void OpenCredits()
    {
        mainMenuPanel.SetActive(false);
        settingsPanel.SetActive(false);
        creditsPanel.SetActive(true);

        SelectUIObject(firstCreditsSelectable);
    }

    public void BackToMainMenu()
    {
        bool wasInSettings = settingsPanel != null && settingsPanel.activeSelf;
        bool wasInCredits = creditsPanel != null && creditsPanel.activeSelf;

        if (wasInSettings && returnFromSettingsButton != null)
        {
            ShowMainMenu(returnFromSettingsButton);
        }
        else if (wasInCredits && returnFromCreditsButton != null)
        {
            ShowMainMenu(returnFromCreditsButton);
        }
        else
        {
            ShowMainMenu(firstMainMenuButton);
        }
    }

    public void SetVolume(float volume)
    {
        AudioListener.volume = volume;
    }

    public void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void ShowMainMenu(GameObject targetToSelect)
    {
        mainMenuPanel.SetActive(true);
        settingsPanel.SetActive(false);
        creditsPanel.SetActive(false);

        SelectUIObject(targetToSelect);
    }

    private void SelectUIObject(GameObject target)
    {
        if (EventSystem.current == null || target == null) return;
        StartCoroutine(SelectNextFrame(target));
    }

    private IEnumerator SelectNextFrame(GameObject target)
    {
        yield return null;
        if (EventSystem.current != null && target != null && target.activeInHierarchy)
        {
            EventSystem.current.SetSelectedGameObject(null);
            EventSystem.current.SetSelectedGameObject(target);
        }
    }   
}
