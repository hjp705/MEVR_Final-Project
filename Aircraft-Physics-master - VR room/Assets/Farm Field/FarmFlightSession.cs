using UnityEngine;

[DefaultExecutionOrder(100)]
public sealed class FarmFlightSession : MonoBehaviour
{
    public enum Phase : byte { Waiting, Flying, Crashed, Recovering, BirdWon, BirdWonLanded, AircraftWon }

    public const float RoundDurationSeconds = 180f;
    private const float CrashRecoverySeconds = 5f;
    public float RecoverySecondsLeft => State == Phase.Crashed
        ? Mathf.Max(0f, recoverAt - Time.time) : 0f;

    private float recoverAt;
    public float RemainingSeconds { get; private set; } = RoundDurationSeconds;

    public Phase State { get; private set; }
    public bool PilotReady { get; private set; }
    public bool BirdReady { get; private set; }
    public int SpawnRevision { get; private set; }
    public int ViewRevision { get; private set; }
    public string ArduinoButtonStatus { get; private set; } = "Arduino: waiting for data";
    public bool ThrottleCentered { get; private set; }

    private AirplaneController pilot;
    private Rigidbody body;
    private BirdFlapPreview bird;
    private Vector3 spawn;
    private Quaternion spawnRotation;
    private bool buttonInitialized;
    private bool buttonWasDown;
    private bool viewWasDown;
    private bool airborne;
    private Vector3 birdSpawn;
    private Quaternion birdSpawnRotation;
    private Vector3 previousBirdLocal;
    private bool hasBirdSample;

    // Match the airframe visual scale in the farm scene. Aircraft physics use the original root scale.
    private const float AirframeVisualScale = 1.3f;
    // Proxies for the visible drone fuselage and wing, expanded by the bird's body radius.
    private static readonly Bounds FuselageHitZone = new Bounds(new Vector3(0, 0.66f, 0.17f) * AirframeVisualScale, new Vector3(1.47f, 1.35f, 5.3f) * AirframeVisualScale);
    private static readonly Bounds WingHitZone = new Bounds(new Vector3(0, 0.73f, 0.04f) * AirframeVisualScale, new Vector3(5.35f, 0.92f, 2.0f) * AirframeVisualScale);
    private bool settling;
    private bool ridgeCrash;
    private WheelCollider[] wheels;
    private float lastGroundContact = float.NegativeInfinity;
    private float settledFor;

    private void Start()
    {
        if (NetworkConnection.IsQuestClient) return;
        pilot = GetComponent<AirplaneController>();
        body = GetComponent<Rigidbody>();
        wheels = GetComponentsInChildren<WheelCollider>();
        bird = FindFirstObjectByType<BirdFlapPreview>();
        spawn = body.position;
        spawnRotation = body.rotation;
        HoldAircraft();
        if (bird)
        {
            birdSpawn = bird.transform.position;
            birdSpawnRotation = bird.transform.rotation;
            bird.enabled = false;
        }
    }

    public void ConfirmBird()
    {
        if (!NetworkConnection.IsQuestClient && State == Phase.Waiting)
            BirdReady = true;
    }

    public void StartMaintenanceRound()
    {
        if (NetworkConnection.IsQuestClient || State != Phase.Waiting || !pilot || !body) return;

        PilotReady = BirdReady = true;
        StartRound();
    }

    private void StartRound()
    {
        RemainingSeconds = RoundDurationSeconds;
        ReleaseAircraft();
        if (bird) bird.enabled = true;
    }

    private void Update()
    {
        if (!pilot) return;
        var input = pilot.arduinoInput;
        bool connected = input && input.IsConnected;
        bool pressed = connected && input.LeftButton;
        bool viewPressed = connected && input.RightButton;
        if (buttonInitialized && viewPressed && !viewWasDown)
            ViewRevision++;
        viewWasDown = viewPressed;
        ThrottleCentered = connected && Mathf.Abs(input.ThrottleInput) < 0.05f;
        ArduinoButtonStatus = !connected ? (input ? input.Status : "Arduino input unavailable")
            : $"Arduino   D2 Confirm/Reset: {(input.LeftButton ? "pressed" : "up")}   D3 View: {(input.RightButton ? "pressed" : "up")}";
        bool confirm = buttonInitialized && pressed && !buttonWasDown;
        buttonInitialized = connected;
        buttonWasDown = pressed;
        if (State == Phase.Waiting)
        {
            if (!connected) PilotReady = false;
            if (confirm) PilotReady = true;
            if (PilotReady && BirdReady && ThrottleCentered && !pressed)
                StartRound();
        }
        else if (State == Phase.Flying && !settling)
        {
            RemainingSeconds = Mathf.Max(0f, RemainingSeconds - Time.deltaTime);
            if (RemainingSeconds <= 0f)
            {
                State = Phase.AircraftWon;
                if (bird) bird.enabled = false;
                HoldAircraft();
            }
        }
        else if ((State == Phase.BirdWonLanded || State == Phase.AircraftWon) && confirm)
        {
            RestartCompletedRound();
        }
        else if (State == Phase.Crashed && RecoverySecondsLeft <= 0f)
        {
            HoldAircraft();
            ResetAircraftPose();
            ReleaseAircraft();
        }

    }

    public void RestartCompletedRound()
    {
        if (NetworkConnection.IsQuestClient || !body ||
            (State != Phase.BirdWonLanded && State != Phase.AircraftWon)) return;
        ResetAircraftPose();
        if (bird) bird.transform.SetPositionAndRotation(birdSpawn, birdSpawnRotation);
        RemainingSeconds = RoundDurationSeconds;
        PilotReady = BirdReady = false;
        State = Phase.Waiting;
    }

    private void ResetAircraftPose()
    {
        body.position = spawn;
        body.rotation = spawnRotation;
        body.transform.SetPositionAndRotation(spawn, spawnRotation);
        Physics.SyncTransforms();
        SpawnRevision++;
        airborne = false;
        hasBirdSample = false;
    }

    internal static bool CrossesHitZone(Bounds zone, Vector3 from, Vector3 to)
    {
        if (zone.Contains(from) || zone.Contains(to)) return true;
        var segment = to - from;
        float length = segment.magnitude;
        return length > 0.0001f && zone.IntersectRay(new Ray(from, segment / length), out float distance) &&
            distance >= 0 && distance <= length;
    }

    private void LateUpdate()
    {
        if (!body || !bird || State != Phase.Flying || settling) return;
        Vector3 local = transform.InverseTransformPoint(bird.transform.position);
        Vector3 previous = hasBirdSample ? previousBirdLocal : local;
        previousBirdLocal = local;
        hasBirdSample = true;
        if (!CrossesHitZone(FuselageHitZone, previous, local) && !CrossesHitZone(WingHitZone, previous, local)) return;

        State = Phase.BirdWon;
        settledFor = 0;
        settling = true;
        bird.enabled = false;
        pilot.SetFlightHeld(true);
    }

    private void ReleaseAircraft()
    {
        State = Phase.Flying;
        settling = false;
        ridgeCrash = false;
        hasBirdSample = false;
        settledFor = 0;
        lastGroundContact = float.NegativeInfinity;
        body.isKinematic = false;
        pilot.SetFlightHeld(false);
    }

    private void FixedUpdate()
    {
        if (!body || body.isKinematic || (State != Phase.Flying && State != Phase.BirdWon && State != Phase.Crashed)) return;
        if (body.position.y > spawn.y + 0.8f)
            airborne = true;
        if (!settling)
        {
            foreach (var wheel in wheels)
            {
                if (!wheel.GetGroundHit(out var contact) || !contact.collider.GetComponent<FarmRidgeSurface>())
                    continue;
                BeginImpact(true);
                break;
            }
            if (!settling) return;
        }

        bool supported = Time.fixedTime - lastGroundContact < 0.12f;
        foreach (var wheel in wheels)
            supported |= wheel.isGrounded;
        // Sleeping rigidbodies stop sending collision-stay callbacks.
        supported |= body.IsSleeping() && !float.IsNegativeInfinity(lastGroundContact);
        if (supported && ridgeCrash)
        {
            var slide = Vector3.ProjectOnPlane(body.linearVelocity, Vector3.up);
            body.AddForce(-slide * 3.2f, ForceMode.Acceleration);
            body.AddTorque(-body.angularVelocity * 4f, ForceMode.Acceleration);
        }
        bool still = body.linearVelocity.sqrMagnitude < 0.25f &&
            body.angularVelocity.sqrMagnitude < 0.36f;
        settledFor = supported && still ? settledFor + Time.fixedDeltaTime : 0f;
        if (settledFor < 0.65f) return;
        if (State == Phase.BirdWon) State = Phase.BirdWonLanded;
        HoldAircraft();
    }

    private void OnCollisionEnter(Collision collision) => ObserveContact(collision, true);
    private void OnCollisionStay(Collision collision) => ObserveContact(collision, false);

    private void ObserveContact(Collision collision, bool entering)
    {
        if (!body || (State != Phase.Flying && State != Phase.BirdWon && State != Phase.Crashed)) return;
        bool groundContact = false;
        for (int i = 0; i < collision.contactCount; i++)
        {
            if (collision.GetContact(i).normal.y <= 0.35f) continue;
            groundContact = true;
            lastGroundContact = Time.fixedTime;
            break;
        }

        bool tippedOnGround = groundContact && Vector3.Dot(transform.up, Vector3.up) < 0.35f;
        bool hardImpact = entering && airborne && collision.relativeVelocity.sqrMagnitude > 25f;
        bool mountainImpact = collision.collider.GetComponent<FarmRidgeSurface>() != null;
        if (settling || (!tippedOnGround && !hardImpact && !mountainImpact)) return;
        BeginImpact(mountainImpact);
    }

    private void BeginImpact(bool mountain)
    {
        State = Phase.Crashed;
        recoverAt = Time.time + CrashRecoverySeconds;
        settling = true;
        ridgeCrash = mountain;
        // Remove pilot thrust, then let the airframe finish bouncing and sliding.
        pilot.SetFlightHeld(true);
    }

    private void HoldAircraft()
    {
        pilot.SetFlightHeld(true);
        if (!body.isKinematic)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.isKinematic = true;
        }
    }
}
