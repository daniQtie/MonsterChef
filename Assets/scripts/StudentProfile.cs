using UnityEngine;
using TMPro;
using UnityEngine.UI;

/// <summary>
/// Manages student name + section input on MainMenu.
/// Uses Android native keyboard or InputField.
/// </summary>
public class StudentProfile : MonoBehaviour
{
    [Header("Input Fields")]
    public TMP_InputField nameInput;
    public TMP_InputField sectionInput;

    [Header("Display")]
    public TextMeshProUGUI welcomeText;
    public TextMeshProUGUI dataPathText;

    public static string StudentName
    {
        get => PlayerPrefs.GetString("StudentName", "Anonymous");
        set { PlayerPrefs.SetString("StudentName", value); PlayerPrefs.Save(); }
    }

    public static string StudentSection
    {
        get => PlayerPrefs.GetString("StudentSection", "N/A");
        set { PlayerPrefs.SetString("StudentSection", value); PlayerPrefs.Save(); }
    }

    void Start()
    {
        if (nameInput != null)    nameInput.text = StudentName;
        if (sectionInput != null) sectionInput.text = StudentSection;

        UpdateWelcome();

        if (dataPathText != null)
            dataPathText.text = $"Data: {DataLogger.GetFilePath()}";
    }

    public void SaveProfile()
    {
        if (nameInput != null && !string.IsNullOrWhiteSpace(nameInput.text))
            StudentName = nameInput.text.Trim();
        if (sectionInput != null && !string.IsNullOrWhiteSpace(sectionInput.text))
            StudentSection = sectionInput.text.Trim();

        UpdateWelcome();
    }

    void UpdateWelcome()
    {
        if (welcomeText != null)
            welcomeText.text = $"Welcome, {StudentName} ({StudentSection})";
    }
}
