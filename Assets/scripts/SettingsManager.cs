using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

public class SettingsManager : MonoBehaviour
{
    [Header("UI Refs")]
    public GameObject settingsPanel;       // the popup
    public TextMeshProUGUI soundLabel;     // shows "Sound: ON" / "OFF"

    bool soundOn = true;

    void Start()
    {
        soundOn = PlayerPrefs.GetInt("SoundOn", 1) == 1;
        AudioListener.volume = soundOn ? 1f : 0f;
        UpdateSoundLabel();
        if (settingsPanel) settingsPanel.SetActive(false);
    }

    public void OpenSettings()
    {
        if (settingsPanel) settingsPanel.SetActive(true);
    }

    public void CloseSettings()
    {
        if (settingsPanel) settingsPanel.SetActive(false);
    }

    public void ToggleSound()
    {
        soundOn = !soundOn;
        AudioListener.volume = soundOn ? 1f : 0f;
        PlayerPrefs.SetInt("SoundOn", soundOn ? 1 : 0);
        PlayerPrefs.Save();
        UpdateSoundLabel();
    }

    public void RestartScene()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    public void BackToMenu()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene("MainMenu");
    }

    public void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void UpdateSoundLabel()
    {
        if (soundLabel != null)
            soundLabel.text = soundOn ? "Sound: ON" : "Sound: OFF";
    }
}
