using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;

public class GazeButton : MonoBehaviour
{
    public float gazeTime = 2f;
    public UnityEvent onGaze;
    public Image fillImage;
    public Image buttonImage;
    public Color normalColor = Color.white;
    public Color hoverColor = Color.yellow;

    private float timer;
    private bool gazing;

    public void OnGazeEnter()
    {
        gazing = true;
        if (buttonImage) buttonImage.color = hoverColor;
        transform.localScale = Vector3.one * 1.1f;
    }

    public void OnGazeExit()
    {
        gazing = false;
        timer = 0f;
        if (fillImage) fillImage.fillAmount = 0;
        if (buttonImage) buttonImage.color = normalColor;
        transform.localScale = Vector3.one;
    }

    void Update()
    {
        if (LensCalibration.IsOpen) { timer = 0f; if (fillImage) fillImage.fillAmount = 0; return; }   // LENS SETUP open
        if (gazing)
        {
            timer += Time.deltaTime;
            if (fillImage) fillImage.fillAmount = timer / gazeTime;

            if (timer >= gazeTime ||
                Input.GetKeyDown(KeyCode.JoystickButton0) ||
                Input.GetMouseButtonDown(0))
            {
                onGaze.Invoke();
                gazing = false;
                timer = 0;
                if (buttonImage) buttonImage.color = normalColor;
                transform.localScale = Vector3.one;
            }
        }
    }
}