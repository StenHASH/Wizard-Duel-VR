using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// The Cardboard reticle sends pointer messages to the collider on this object.
public sealed class DuelStartMenu : MonoBehaviour
{
    [SerializeField] private Image buttonFace;
    [SerializeField] private Image buttonBorder;
    [SerializeField] private Text buttonText;
    [SerializeField] private string duelScene = "Wizard Duel";
    private bool gazed;
    private bool starting;
    private static readonly Color Idle = new Color(0.16f, 0.20f, 0.32f, 1f);
    private static readonly Color Focus = new Color(0.45f, 0.31f, 0.17f, 1f);

    private void Start() { SetHighlight(false); }
    public void OnPointerEnter() { gazed = true; SetHighlight(true); }
    public void OnPointerExit() { gazed = false; SetHighlight(false); }

    // Google Cardboard invokes this only on a trigger press while gazing at us.
    public void OnPointerClick()
    {
        if (!gazed || starting) return;
        starting = true;
        StartCoroutine(BeginWhenReleased());
    }

    private void Update()
    {
        // Same Select bindings as PlayerController, also useful for editor testing.
        if (gazed && (Input.GetKeyDown(KeyCode.JoystickButton0) || Input.GetKeyDown(KeyCode.Mouse0)))
            OnPointerClick();
    }

    private IEnumerator BeginWhenReleased()
    {
        // Do not let the select-down frame or a held touch reach the duel scene.
        yield return null;
        while (Input.GetKey(KeyCode.JoystickButton0) || Input.GetKey(KeyCode.Mouse0) || HasActiveTouch())
            yield return null;
        yield return null;
        SceneManager.LoadScene(duelScene, LoadSceneMode.Single);
    }

    private static bool HasActiveTouch()
    {
        for (int i = 0; i < Input.touchCount; i++)
        {
            var phase = Input.GetTouch(i).phase;
            if (phase != TouchPhase.Ended && phase != TouchPhase.Canceled) return true;
        }
        return false;
    }

    private void SetHighlight(bool on)
    {
        if (buttonFace != null) buttonFace.color = on ? Focus : Idle;
        if (buttonBorder != null) buttonBorder.color = on ? new Color(1f, 0.82f, 0.42f) : new Color(0.72f, 0.60f, 0.40f);
        if (buttonText != null) buttonText.color = on ? Color.white : new Color(0.93f, 0.89f, 0.77f);
    }
}
