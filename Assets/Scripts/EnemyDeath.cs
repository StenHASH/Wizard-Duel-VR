using System.Collections;
using UnityEngine;

public class EnemyDeath : MonoBehaviour
{
    [Header("Enemy Controls")]
    [SerializeField] private HP health;
    [SerializeField] private EnemyCastScript cast;
    [SerializeField] private EnemyWizardAim aim;
    [SerializeField] private EnemyMovement movement;

    [Header("Player Controls")]
    [SerializeField] private PlayerController controller;
    [SerializeField] private PickableSpell pickableSpell;
    [SerializeField] private ChargeSpellScript chargeSpell;

    private void OnEnable()
    {
        if (health != null) health.Died += HandleDeath;
    }

    private void OnDisable()
    {
        if (health != null) health.Died -= HandleDeath;
    }

    private void HandleDeath()
    {
        if (cast != null) cast.Stop();
        if (aim != null) aim.Stop();
        if (movement != null) movement.Stop();
        Debug.Log("Enemy wizard stopped");

        if (chargeSpell != null) chargeSpell.CancelCharge();
        if (pickableSpell != null) pickableSpell.Drop();
        if (controller != null) controller.Stop();
        Debug.Log("Player wizard stopped");

        // If the player lost first in the same impact, keep that existing result.
        if (FindFirstObjectByType<DuelGameOverMenu>() != null) return;

        // Projectiles already in flight must not cause another death while the
        // defeated enemy falls. New scene instances start unlocked on replay.
        foreach (var hp in FindObjectsByType<HP>(FindObjectsSortMode.None))
            hp.LockDamage();

        Collapse();
        StartCoroutine(ShowMenuAfterFall());
    }

    private void Collapse()
    {
        // This wizard is built from primitives, not a skinned skeleton. Let its
        // existing body and hat fall as a single physical rigidbody instead.
        var body = GetComponent<Rigidbody>();
        if (body == null) return;
        var hat = gameObject.AddComponent<CapsuleCollider>();
        hat.center = new Vector3(0f, .78f, 0f);
        hat.radius = .22f;
        hat.height = .85f;
        body.isKinematic = false;
        body.constraints = RigidbodyConstraints.None;
        body.useGravity = true;
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        body.linearDamping = 1f;
        body.angularDamping = 1.5f;
        body.AddTorque(transform.forward * 2.5f, ForceMode.Impulse);
    }

    private IEnumerator ShowMenuAfterFall()
    {
        // Keep physics running during the fall; the menu pauses it afterwards.
        yield return new WaitForSeconds(2f);
        DuelGameOverMenu.Show(controller != null && controller.cameraTransform != null
            ? controller.cameraTransform.GetComponent<Camera>() : Camera.main);
    }
}
