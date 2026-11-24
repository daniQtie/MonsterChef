using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

public class menumanager : MonoBehaviour
{
    public GameObject confirmPanel;
    public TextMeshProUGUI confirmText;
    private string selectedScene;

    void Start() { confirmPanel.SetActive(false); }

    public void ShowAdobo() { Show("Let's cook Adobo?", "AdoboPrepScene"); }
    public void ShowSinigang() { Show("Let's cook Sinigang?", "SinigangPrepScene"); }
    public void ShowKaldereta() { Show("Let's cook Kaldereta?", "KalderetaPrepScene"); }   // Level 1 prep → NEXT LEVEL → KalderetaScene (K7)
    public void ShowCurry() { Show("Let's cook Chicken Curry?", "CurryPrepScene"); }   // Level 1 prep → NEXT LEVEL → CurryScene (C7)

    void Show(string text, string scene)
    {
        selectedScene = scene;
        confirmText.text = text;
        confirmPanel.SetActive(true);
    }

    public void ConfirmYes() { SceneManager.LoadScene(selectedScene); }
    public void HidePanel() { confirmPanel.SetActive(false); }
}