using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using System.Threading.Tasks;

public class LoginSceneController : MonoBehaviour
{
    [Header("UI")]
    public TMP_InputField emailInput;
    public TMP_InputField passwordInput;
    public Button loginButton;
    public TextMeshProUGUI statusText;
    public TextMeshProUGUI buttonLabel;
    public GameObject loadingSpinner;

    [Header("Scene")]
    public string nextScene = "MainMenu";

    void Start()
    {
        if (loginButton) loginButton.onClick.AddListener(OnLoginClicked);
        if (statusText) statusText.text = "";
        if (loadingSpinner) loadingSpinner.SetActive(false);

        // Show waiting message while Firebase initializes
        if (FirebaseManager.Instance != null && !FirebaseManager.Instance.IsReady)
        {
            SetStatus("Connecting to server...", Color.gray);
            FirebaseManager.OnReady += OnFirebaseReady;
        }
        else if (FirebaseManager.Instance != null)
        {
            OnFirebaseReady();
        }
    }

    void OnDestroy()
    {
        FirebaseManager.OnReady -= OnFirebaseReady;
    }

    void OnFirebaseReady()
    {
        SetStatus("", Color.white);
        Debug.Log("[Login] Firebase ready");
    }

    async void OnLoginClicked()
    {
        if (FirebaseManager.Instance == null || !FirebaseManager.Instance.IsReady)
        {
            SetStatus("Server not ready. Please wait...", Color.yellow);
            return;
        }

        string email = emailInput?.text?.Trim() ?? "";
        string password = passwordInput?.text ?? "";

        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password))
        {
            SetStatus("Enter email and password.", Color.yellow);
            return;
        }

        SetBusy(true, "Logging in...");
        var result = await AuthManager.LoginAsync(email, password);
        SetBusy(false, "");

        if (result.Success)
        {
            AuthManager.CurrentStudent = result.Student;
            SetStatus($"Welcome, {result.Student.DisplayName}!", Color.green);
            await Task.Delay(800);
            SceneManager.LoadScene(nextScene);
        }
        else
        {
            SetStatus(result.ErrorMessage, new Color(1f, 0.4f, 0.4f));
        }
    }

    void SetStatus(string msg, Color color)
    {
        if (statusText == null) return;
        statusText.text = msg;
        statusText.color = color;
    }

    void SetBusy(bool busy, string label)
    {
        if (loginButton) loginButton.interactable = !busy;
        if (buttonLabel) buttonLabel.text = busy ? label : "LOGIN";
        if (loadingSpinner) loadingSpinner.SetActive(busy);
    }
}
