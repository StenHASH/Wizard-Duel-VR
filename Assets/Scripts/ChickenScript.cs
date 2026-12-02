using System.Diagnostics.CodeAnalysis;
using UnityEngine;

[RequireComponent (typeof(Rigidbody), typeof(Pickable))]
public class ChickenScript : MonoBehaviour
{
    [Header("Wandering")]
    [Min(0f)] public float wanderRadius = 10f;
    [Min(0f)] public float moveSpeed = 1.5f;
    [Min(0f)] public float turnSpeed = 360f;        // degrees per second
    public float yawOffset = 0f;                    // if the model's front isnt its +Z axis
    public bool recenterAfterThrow = true;          // wander around wherever it lands

    [Header("Pause between moves (seconds)")]
    [Min(0f)] public float minPause = 2f;
    [Min(0f)] public float maxPause = 5f;

    [Header("Layers")]
    public LayerMask obstacleLayers;                // Player, Enemy, landscape obstacles
    public LayerMask groundLayers = 1;              // Ground

    [Header("Recovery after a throw")]
    public float rightingTime = 0.5f;               // time to get back up

    private enum Mode { Pausing, Moving, Righting, Away }

    private Rigidbody body;
    private Pickable pickable;
    private Collider[] colliders;
    private Mode mode;

    private Vector3 center;
    private Vector3 destination;
    private float pauseRemaining;
    private float footOffset;                       // pivot height above ground

    // Righting
    private Vector3 rightStartPos, rightEndPos;
    private Quaternion rightStartRot, rightEndRot;
    private float rightT;

    private void Reset()
    {
        obstacleLayers = LayerMask.GetMask("PlayerBody", "EnemyBody", "Obstacles");
        groundLayers = LayerMask.GetMask("Default");
    }

    private void OnValidate()
    {
        if (maxPause < minPause) maxPause = minPause;
    }

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        pickable = GetComponent<Pickable>();
        colliders = GetComponentsInChildren<Collider>();
    }

    private void Start()
    {
        // Record chicken's foot height after scatter
        footOffset = body.position.y - GetBounds().min.y;

        body.isKinematic = true;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        center = body.position;

        StartPause();
    }

    private void FixedUpdate()
    {
        // When held, flying or tumbling, pickable script is in control so chickenscript stops
        if (pickable.CurrentState != Pickable.State.Idle)
        {
            mode = Mode.Away;
            return;
        }

        // Just become pickable again, then stand back up
        if (mode == Mode.Away) BeginRighting();

        switch (mode)
        {
            case Mode.Righting: UpdateRighting();   break;
            case Mode.Pausing:  UpdatePausing();    break;
            case Mode.Moving:   UpdateMoving();     break;
        }
    }

    // -------- Wandering Behavior --------
    private void UpdatePausing()
    {
        pauseRemaining -= Time.fixedDeltaTime;
        if (pauseRemaining > 0f) return;

        if (TryPickDestination()) mode = Mode.Moving;
        else StartPause();
    }

    private void UpdateMoving()
    {
        Vector3 toDest = destination - body.position;
        toDest.y = 0f;
        float remaining = toDest.magnitude;
        float step = Mathf.Min(moveSpeed * Time.fixedDeltaTime, remaining);

        if (step <= 0f) 
        { 
            StartPause();
            return;
        }

        Vector3 dir = toDest / remaining;

        // Something got in the way since the destination was picked
        if (IsBlocked(dir, step))
        {
            StartPause();
            return;
        }

        body.MovePosition(body.position + dir * step);
        FaceDirection(dir);

        if (remaining - step < 0.01f) StartPause();
    }

    private bool TryPickDestination()
    {
        // Only accept spots whose whole path is clear
        for (int i = 0; i < 10; i++)
        {
            Vector2 offset = Random.insideUnitCircle * wanderRadius;
            Vector3 candidate = center + new Vector3(offset.x, 0f, offset.y);
            candidate.y = body.position.y;

            Vector3 toCandidate = candidate - body.position;
            toCandidate.y = 0f;
            float dist = toCandidate.magnitude;
            if (dist < 1f) continue;

            if (IsBlocked(toCandidate / dist, dist)) continue;

            destination = candidate;
            return true;
        }
        return false;           // No clear paths found, rest and retry
    }

    private bool IsBlocked(Vector3 direction, float distance)
    {
        RaycastHit[] hits = body.SweepTestAll(direction, distance, QueryTriggerInteraction.Ignore);
        foreach (RaycastHit hit in hits)
        {
            if ((obstacleLayers.value & (1 << hit.collider.gameObject.layer)) != 0)
                return true;
        }
        return false;
    }

    private void StartPause()
    {
        pauseRemaining = Random.Range(minPause, maxPause);
        mode = Mode.Pausing;
    }

    private void FaceDirection(Vector3 dir)
    {
        if (dir.sqrMagnitude < 0.0001f) return;
        Quaternion target = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(0f, yawOffset, 0f);
        body.MoveRotation(Quaternion.RotateTowards(body.rotation, target, turnSpeed * Time.fixedDeltaTime));
    }

    // -------- Standing back up after throw --------
    private void BeginRighting()
    {
        // Pickable leaves the Rigidbody dynamic
        // Freeze it before going kinematic
        if (!body.isKinematic)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.isKinematic = true;
        }

        // Keep its facing direction but upright
        Vector3 flatForward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        Quaternion upright = flatForward.sqrMagnitude > 0.01f
            ? Quaternion.LookRotation(flatForward.normalized, Vector3.up)
            : Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);             // When chicken was faced straight up or down

        // Find the ground beneath it
        Vector3 endPos = body.position;
        if (TryGetGroundY(out float groundY))
            endPos.y = groundY + footOffset + 0.02f;

        rightStartPos = body.position;
        rightStartRot = body.rotation;
        rightEndPos = endPos;
        rightEndRot = upright;
        rightT = 0f;

        if (recenterAfterThrow) center = endPos;
        mode = Mode.Righting;
    }

    private void UpdateRighting()
    {
        rightT += Time.fixedDeltaTime / Mathf.Max(0.01f, rightingTime);
        float e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(rightT));

        body.MovePosition(Vector3.Lerp(rightStartPos, rightEndPos, e));
        body.MoveRotation(Quaternion.Slerp(rightStartRot, rightEndRot, e));

        if (rightT >= 1f) StartPause();
    }

    private bool TryGetGroundY(out float groundY)
    {
        Bounds b = GetBounds();
        Vector3 origin = new Vector3(body.position.x, b.max.y + 1f, body.position.z);

        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 100f,
            groundLayers, QueryTriggerInteraction.Ignore);

        float best = float.MaxValue;
        groundY = 0f;
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider.transform.IsChildOf(transform)) continue;   // skip the chicken itself
            if (hit.distance < best)
            {
                best = hit.distance;
                groundY = hit.point.y;
            }
        }
        return best != float.MaxValue;
    }

    private Bounds GetBounds()
    {
        Bounds b = colliders[0].bounds;
        for (int i = 1; i < colliders.Length; i++) b.Encapsulate(colliders[i].bounds);
        return b;
    }
}