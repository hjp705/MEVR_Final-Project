using UnityEngine;

[DisallowMultipleComponent]
public sealed class FarmBirdSteering : MonoBehaviour
{
    private const float TurnRate = 48f;
    private const float ClimbRate = 4f;
    private const float ExternalInputTimeout = 0.35f;
    private Vector2 externalInput;
    private float externalInputTime = float.NegativeInfinity;
    private float bank;
    private float pitch;
    private readonly RaycastHit[] terrainHits = new RaycastHit[24];

    // Call from Unity's main thread. Positive X turns right; positive Y climbs.
    public void SetExternalSteering(Vector2 steering)
    {
        if (!float.IsFinite(steering.x) || !float.IsFinite(steering.y)) return;
        externalInput = new Vector2(Mathf.Clamp(steering.x, -1f, 1f), Mathf.Clamp(steering.y, -1f, 1f));
        externalInputTime = Time.unscaledTime;
    }

    public void Fly(float deltaTime, float airSpeed)
    {
        Vector2 steering = Time.unscaledTime - externalInputTime <= ExternalInputTimeout
            ? externalInput
            : new Vector2((Input.GetKey(KeyCode.L) ? 1 : 0) - (Input.GetKey(KeyCode.J) ? 1 : 0),
                          (Input.GetKey(KeyCode.I) ? 1 : 0) - (Input.GetKey(KeyCode.K) ? 1 : 0));
        float heading = transform.eulerAngles.y + steering.x * TurnRate * deltaTime;
        Quaternion horizontal = Quaternion.Euler(0f, heading, 0f);
        Vector3 position = transform.position + horizontal * Vector3.forward * (airSpeed * deltaTime);
        position.y = Mathf.Clamp(position.y + steering.y * ClimbRate * deltaTime, 1.3f, 100f);
        var move = position - transform.position;
        float distance = move.magnitude;
        if (distance > 0.0001f)
        {
            var direction = move / distance;
            int hits = Physics.SphereCastNonAlloc(transform.position, 0.9f, direction,
                terrainHits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            int nearest = -1;
            for (int i = 0; i < hits; i++)
                if ((nearest < 0 || terrainHits[i].distance < terrainHits[nearest].distance) &&
                    terrainHits[i].collider.GetComponent<FarmRidgeSurface>())
                    nearest = i;

            if (nearest >= 0)
            {
                var hit = terrainHits[nearest];
                position = transform.position + direction * Mathf.Max(0f, hit.distance - 0.15f);
                var outward = Vector3.ProjectOnPlane(hit.normal, Vector3.up);
                // A nearly horizontal crest still blocks the climb; turn back in that case.
                var away = outward.sqrMagnitude > 0.01f ? outward.normalized : -(horizontal * Vector3.forward);
                horizontal = Quaternion.LookRotation(away);
            }
        }
        bank = Mathf.MoveTowards(bank, -steering.x * 26f, deltaTime * 95f);
        pitch = Mathf.MoveTowards(pitch, -steering.y * 15f, deltaTime * 65f);
        transform.SetPositionAndRotation(position, horizontal * Quaternion.Euler(pitch, 0f, bank));
    }
}
