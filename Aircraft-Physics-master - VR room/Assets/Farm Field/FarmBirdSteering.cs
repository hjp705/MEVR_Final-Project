using BirdPose;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class FarmBirdSteering : MonoBehaviour
{
    private readonly RaycastHit[] terrainHits = new RaycastHit[24];
    private BirdController controller;

    private void Awake()
    {
        if (NetworkConnection.IsQuestClient) return;

        var receiver = gameObject.AddComponent<PoseReceiver>();
        var tracker = gameObject.AddComponent<PoseTracker>();
        var gestures = gameObject.AddComponent<FlightGestureController>();
        tracker.receiver = receiver;

        // Tracker and gesture are created in this order so OnEnable subscribes to the tracker.
        controller = gameObject.AddComponent<BirdController>();
        controller.cruiseSpeed = 20f;
        controller.dashSpeedMultiplier = 1.6f;
        var overlay = gameObject.AddComponent<PoseDebugOverlay>();
        overlay.previewSize = new Vector2(220f, 140f);
        overlay.receiver = receiver;
        overlay.tracker = tracker;
        overlay.gesture = gestures;

#if UNITY_EDITOR_WIN
        if (receiver.IsListening)
            gameObject.AddComponent<FarmBirdPoseInput>();
#endif
    }

    public void StopFlight()
    {
        if (controller) controller.StopFlight();
    }

    public void Fly(float deltaTime)
    {
        if (!controller) return;

        Vector3 start = transform.position;
        controller.StepFlight(deltaTime);
        Vector3 move = transform.position - start;
        float distance = move.magnitude;
        if (distance <= 0.0001f) return;

        var direction = move / distance;
        int hits = Physics.SphereCastNonAlloc(start, 0.9f, direction,
            terrainHits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        int nearest = -1;
        for (int i = 0; i < hits; i++)
            if ((nearest < 0 || terrainHits[i].distance < terrainHits[nearest].distance) &&
                terrainHits[i].collider.GetComponent<FarmRidgeSurface>())
                nearest = i;

        if (nearest < 0) return;

        var hit = terrainHits[nearest];
        transform.position = start + direction * Mathf.Max(0f, hit.distance - 0.15f);
        var outward = Vector3.ProjectOnPlane(hit.normal, Vector3.up);
        var away = outward.sqrMagnitude > 0.01f ? outward : -(Quaternion.Euler(0f, transform.eulerAngles.y, 0f) * Vector3.forward);
        controller.SetHeading(Mathf.Atan2(away.x, away.z) * Mathf.Rad2Deg);
    }
}
