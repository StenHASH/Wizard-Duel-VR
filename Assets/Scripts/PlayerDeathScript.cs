using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class PlayerDeathScript : MonoBehaviour
{
    [Header("Player Controls")]
    [SerializeField] private HP health;
    [SerializeField] private PlayerController controller;
    [SerializeField] private PickableSpell pickableSpell;
    [SerializeField] private ChargeSpellScript chargeSpell;

    [Header("Enemy Controls")]
    [SerializeField] private EnemyCastScript cast;
    [SerializeField] private EnemyWizardAim aim;
    [SerializeField] private EnemyMovement movement;
    private Material fadeMaterial;

    private void OnEnable()
    {
        if (health != null) health.Died += HandleDeath;
    }

    private void OnDisable()
    {
        if (health != null) health.Died -= HandleDeath;
    }

    private void OnDestroy()
    {
        if (fadeMaterial != null) Destroy(fadeMaterial);
    }

    private void HandleDeath()
    {
        if (chargeSpell != null) chargeSpell.CancelCharge();
        if (pickableSpell != null) pickableSpell.Drop();
        if (controller != null) controller.Stop();
        Debug.Log("Player wizard stopped");

        if (cast != null) cast.Stop();
        if (aim != null) aim.Stop();
        if (movement != null) movement.Stop();
        Debug.Log("Enemy wizard stopped");

        // Prevent a still-flying spell from deciding the duel a second time.
        foreach (var hp in FindObjectsByType<HP>(FindObjectsSortMode.None)) hp.LockDamage();

        var camera = controller != null && controller.cameraTransform != null
            ? controller.cameraTransform.GetComponent<Camera>() : Camera.main;
        if (camera == null)
        {
            Debug.LogError("Cannot show the player defeat sequence: the duel camera is missing.");
            return;
        }

        // Keep the original first-person camera and tracked pose driver active.
        // Disable rig collisions while easing it back so it cannot push props.
        var rigBody = GetComponent<Rigidbody>();
        if (rigBody != null)
        {
            rigBody.isKinematic = true;
            rigBody.detectCollisions = false;
        }
        foreach (var canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None)) canvas.enabled = false;
        if (controller != null && controller.spellBook != null) controller.spellBook.enabled = false;

        // Looking up from inside the model would otherwise show the inside of
        // the wizard's hat. The scene reload restores its renderers on replay.
        var hat = controller != null && controller.body != null ? controller.body.transform.Find("Hat") : null;
        if (hat != null)
            foreach (var renderer in hat.GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;

        StartCoroutine(FadeThenShowMenu(camera));
    }

    private IEnumerator FadeThenShowMenu(Camera camera)
    {
        // A world-space, camera-relative image covers both stereo eyes, has no
        // physics collider, and remains behind the closer Game Over menu.
        var go = new GameObject("Player defeat fade", typeof(RectTransform), typeof(Canvas), typeof(CanvasRenderer), typeof(Image));
        go.layer = 5;
        var rect = (RectTransform)go.transform;
        rect.SetParent(camera.transform, false);
        rect.localPosition = new Vector3(0f, 0f, 1.3f);
        rect.localRotation = Quaternion.identity;
        rect.localScale = Vector3.one;
        rect.sizeDelta = new Vector2(10f, 10f);
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = camera;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 0;
        var image = go.GetComponent<Image>();
        var shader = Resources.Load<Shader>("WizardDuelFade");
        if (shader != null)
        {
            fadeMaterial = new Material(shader);
            image.material = fadeMaterial;
        }
        else Debug.LogError("The headset fade shader is missing.");
        image.raycastTarget = false;
        image.color = new Color(0f, 0f, 0f, 0f);

        // The camera retains its tracked local pose beneath a separate pivot;
        // the pivot adds a gentle pitch without fighting the headset or EditorLook.
        var pivot = new GameObject("Player defeat tilt pivot").transform;
        pivot.SetParent(camera.transform.parent, false);
        camera.transform.SetParent(pivot, false);

        Vector3 startPosition = transform.position;
        Vector3 forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < .01f) forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < .01f) forward = Vector3.forward;
        Vector3 fallOffset = -forward * .18f + Vector3.down * .10f;
        const float fallDuration = 1.2f;
        const float tiltDuration = 1.4f;
        const float tiltDegrees = 12f;
        const float visibleFall = .45f;
        const float fadeDuration = 1.25f;
        const float totalFall = 2f;
        float elapsed = 0f;
        while (elapsed < totalFall)
        {
            elapsed += Time.deltaTime;
            float fall = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / fallDuration));
            transform.position = startPosition + fallOffset * fall;
            float tilt = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / tiltDuration));
            Vector3 gaze = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up);
            if (gaze.sqrMagnitude < .0001f) gaze = forward;
            Vector3 horizontalRight = Vector3.Cross(Vector3.up, gaze.normalized);
            Vector3 pivotAxis = pivot.parent != null
                ? pivot.parent.InverseTransformDirection(horizontalRight) : horizontalRight;
            pivot.localRotation = Quaternion.AngleAxis(-tiltDegrees * tilt, pivotAxis);
            float t = Mathf.Clamp01((elapsed - visibleFall) / fadeDuration);
            float alpha = t * t * (3f - 2f * t);
            image.color = new Color(0f, 0f, 0f, alpha);
            yield return null;
        }
        image.color = Color.black;
        DuelGameOverMenu.Show(camera, canvas);
    }
}
