using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// A world-space menu that uses the same Cardboard pointer messages and Select
// bindings as DuelStartMenu. Gameplay stays paused, not the camera or reticle.
public sealed class DuelGameOverMenu : MonoBehaviour
{
    private Image buttonFace;
    private Image buttonBorder;
    private Text buttonText;
    private bool gazed;
    private bool armed;
    private bool restarting;
    private float previousTimeScale;
    private static readonly Color Gold = new Color(.78f, .65f, .43f);
    private static readonly Color Idle = new Color(.16f, .20f, .32f);
    private static readonly Color Focus = new Color(.45f, .31f, .17f);

    public static void Show(Camera camera, Canvas backdrop = null)
    {
        if (camera == null)
        {
            Debug.LogError("Cannot show Game Over: the duel camera is missing.");
            return;
        }
        var root = new GameObject("Game Over - world menu", typeof(RectTransform), typeof(Canvas));
        var menu = root.AddComponent<DuelGameOverMenu>();
        menu.Build(camera, backdrop);
    }

    private void Build(Camera camera, Canvas backdrop)
    {
        previousTimeScale = Time.timeScale;
        Time.timeScale = 0f;

        // Clear the gaze path and hide the combat HUD without disabling tracking.
        // Reloading the scene restores every original component and collider.
        foreach (var canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            if (canvas.gameObject != gameObject && canvas != backdrop) canvas.enabled = false;
        foreach (var collider in FindObjectsByType<Collider>(FindObjectsSortMode.None))
            collider.enabled = false;
        foreach (var book in FindObjectsByType<SpellbookUI>(FindObjectsSortMode.None))
            book.enabled = false;
        foreach (var bubble in FindObjectsByType<BubbleCursor>(FindObjectsSortMode.None))
        {
            bubble.SetActive(false);
            bubble.enabled = false;
        }

        var reticle = camera.GetComponentInChildren<CardboardReticlePointer>();
        int interactiveLayer = LayerMask.NameToLayer("Interactive");
        if (reticle != null && interactiveLayer >= 0)
            reticle.ReticleInteractionLayerMask |= 1 << interactiveLayer;

        var rect = (RectTransform)transform;
        // Match the start menu's angular size, while remaining in front of the arena.
        rect.position = camera.transform.position + camera.transform.forward * .8f;
        rect.rotation = camera.transform.rotation;
        rect.localScale = Vector3.one * .00048f;
        rect.sizeDelta = new Vector2(1360, 800);
        var canvasRoot = GetComponent<Canvas>();
        canvasRoot.renderMode = RenderMode.WorldSpace;
        canvasRoot.worldCamera = camera;
        if (backdrop != null)
        {
            // Draw the menu over the player's black fade in both eyes.
            canvasRoot.overrideSorting = true;
            canvasRoot.sortingOrder = backdrop.sortingOrder + 1;
        }
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        Panel("Outer frame", rect, Vector2.zero, new Vector2(1320, 760), Gold);
        Panel("Midnight panel", rect, Vector2.zero, new Vector2(1308, 748), new Color(.035f, .047f, .10f));
        Panel("Inner frame", rect, Vector2.zero, new Vector2(1250, 690), new Color(.30f, .28f, .28f));
        Panel("Inner panel", rect, Vector2.zero, new Vector2(1246, 686), new Color(.055f, .065f, .125f));
        Label("Crest", rect, "✦  ✧  ✦", new Vector2(0, 294), new Vector2(900, 70), 43, Gold, font);
        Label("Eyebrow", rect, "A  T E S T  O F  M A G I C", new Vector2(0, 230), new Vector2(1100, 60), 30, Gold, font, FontStyle.Bold);
        Label("Title", rect, "GAME OVER", new Vector2(0, 151), new Vector2(1160, 120), 91, new Color(.96f, .92f, .80f), font, FontStyle.Bold);
        Panel("Divider", rect, new Vector2(0, 78), new Vector2(390, 3), Gold);
        buttonBorder = Panel("Play Again", rect, Vector2.zero, new Vector2(520, 126), Gold);
        if (interactiveLayer >= 0) buttonBorder.gameObject.layer = interactiveLayer;
        var target = buttonBorder.gameObject.AddComponent<BoxCollider>();
        target.size = new Vector3(520, 126, 20);
        var pointer = buttonBorder.gameObject.AddComponent<DuelGameOverButton>();
        pointer.menu = this;
        buttonFace = Panel("Button face", buttonBorder.transform, Vector2.zero, new Vector2(510, 116), Idle);
        buttonText = Label("Button label", buttonBorder.transform, "PLAY AGAIN", Vector2.zero, new Vector2(500, 100), 44, Color.white, font, FontStyle.Bold);
        Label("Instructions", rect, "LOOK AT PLAY AGAIN  ·  PRESS SELECT", new Vector2(0, -120), new Vector2(1100, 60), 28, new Color(.75f, .75f, .76f), font);
        Label("Footer", rect, "✧     YOUR DUEL AWAITS     ✧", new Vector2(0, -240), new Vector2(1050, 60), 25, Gold, font);
        if (backdrop != null)
        {
            // Keep the menu readable above the fade even if scenery is nearby.
            var fadeImage = backdrop.GetComponent<Image>();
            if (fadeImage != null)
                foreach (var graphic in GetComponentsInChildren<Graphic>(true))
                    graphic.material = fadeImage.material;
        }
        SetHighlight(false);
        Physics.SyncTransforms();
        StartCoroutine(ArmWhenReleased());
    }

    private static RectTransform UI(string name, Transform parent, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = 5;
        var rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
        rect.anchoredPosition = pos;
        rect.sizeDelta = size;
        return rect;
    }

    private static Image Panel(string name, Transform parent, Vector2 pos, Vector2 size, Color color)
    {
        var image = UI(name, parent, pos, size).gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static Text Label(string name, Transform parent, string value, Vector2 pos, Vector2 size, int sizeFont, Color color, Font font, FontStyle style = FontStyle.Normal)
    {
        var text = UI(name, parent, pos, size).gameObject.AddComponent<Text>();
        text.font = font; text.text = value; text.fontSize = sizeFont; text.fontStyle = style;
        text.alignment = TextAnchor.MiddleCenter; text.color = color; text.raycastTarget = false;
        return text;
    }

    public void PointerEnter() { gazed = true; SetHighlight(true); }
    public void PointerExit() { gazed = false; SetHighlight(false); }
    public void PointerClick()
    {
        if (!gazed || !armed || restarting) return;
        restarting = true;
        StartCoroutine(RestartWhenReleased());
    }

    private void Update()
    {
        if (gazed && (Input.GetKeyDown(KeyCode.JoystickButton0) || Input.GetKeyDown(KeyCode.Mouse0)))
            PointerClick();
    }

    private IEnumerator ArmWhenReleased()
    {
        yield return null;
        while (SelectHeld()) yield return null;
        armed = true;
    }

    private IEnumerator RestartWhenReleased()
    {
        yield return null;
        while (SelectHeld()) yield return null;
        yield return null;
        Time.timeScale = previousTimeScale;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex, LoadSceneMode.Single);
    }

    private static bool SelectHeld()
    {
        if (Input.GetKey(KeyCode.JoystickButton0) || Input.GetKey(KeyCode.Mouse0)) return true;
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
        if (buttonBorder != null) buttonBorder.color = on ? new Color(1f, .82f, .42f) : new Color(.72f, .60f, .40f);
        if (buttonText != null) buttonText.color = on ? Color.white : new Color(.93f, .89f, .77f);
    }

    private void OnDestroy() { Time.timeScale = previousTimeScale; }
}

// The Cardboard reticle sends its messages to the collider's GameObject.
public sealed class DuelGameOverButton : MonoBehaviour
{
    [System.NonSerialized] public DuelGameOverMenu menu;
    public void OnPointerEnter() { menu.PointerEnter(); }
    public void OnPointerExit() { menu.PointerExit(); }
    public void OnPointerClick() { menu.PointerClick(); }
}
