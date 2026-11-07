using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

public class ProfileSceneController : MonoBehaviour
{
    public TMP_InputField nameInput;
    public TMP_InputField sectionInput;
    public TextMeshProUGUI welcomeText;

    public string targetSceneName = "MainMenu";

    void Start()
    {
        // Pre-fill if previously saved
        if (nameInput != null)    nameInput.text = StudentProfile.StudentName == "Anonymous" ? "" : StudentProfile.StudentName;
        if (sectionInput != null) sectionInput.text = StudentProfile.StudentSection == "N/A" ? "" : StudentProfile.StudentSection;

        UpdateWelcome();
    }

    public void SaveAndContinue()
    {
        string n = nameInput != null ? nameInput.text.Trim() : "";
        string s = sectionInput != null ? sectionInput.text.Trim() : "";

        if (string.IsNullOrEmpty(n))
        {
            if (welcomeText) { welcomeText.text = "Please enter your name."; welcomeText.color = Color.red; }
            return;
        }

        StudentProfile.StudentName = n;
        StudentProfile.StudentSection = string.IsNullOrEmpty(s) ? "N/A" : s;

        UpdateWelcome();
        Invoke(nameof(LoadMenu), 0.5f);
    }

    public void SkipAndContinue()
    {
        StudentProfile.StudentName = "Anonymous";
        StudentProfile.StudentSection = "N/A";
        LoadMenu();
    }

    void LoadMenu()
    {
        SceneManager.LoadScene(targetSceneName);
    }

    void UpdateWelcome()
    {
        if (welcomeText == null) return;
        welcomeText.text = $"Welcome, {StudentProfile.StudentName}!";
        welcomeText.color = new Color(0.5f, 1f, 0.5f);
    }
}
