using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(-100)]
public class AirplaneController : MonoBehaviour
{
    public enum InputMode { Keyboard, Arduino }
    [Header("Flight input")]
    public InputMode inputMode = InputMode.Keyboard;
    public ArduinoFlightInput arduinoInput;
    public float Throttle => thrustPercent;
    public float AppliedThrottle { get; private set; }
    public float ThrottleInput { get; private set; }

    public Vector4 ControlTelemetry { get; private set; }
    public Vector4 FlightTelemetry => new Vector4(appliedYaw, rb.linearVelocity.magnitude, rb.position.y,
        inputMode == InputMode.Keyboard ? 0 : arduinoInput != null && arduinoInput.IsConnected ? 2 : 1);

    private bool HasControlAuthority
    {
        get
        {
            if (NetworkConnection.IsQuestClient) return false;
            var manager = Unity.Netcode.NetworkManager.Singleton;
            return manager == null || !manager.IsListening || manager.IsServer;
        }
    }

    [SerializeField]
    List<AeroSurface> controlSurfaces = null;
    [SerializeField]
    List<WheelCollider> wheels = null;
    [SerializeField]
    float rollControlSensitivity = 0.2f;
    [SerializeField]
    float pitchControlSensitivity = 0.2f;
    [SerializeField]
    float yawControlSensitivity = 0.2f;

    [Range(-1, 1)]
    public float Pitch;
    [Range(-1, 1)]
    public float Yaw;
    [Range(-1, 1)]
    public float Roll;
    [Range(0, 1)]
    public float Flap;
    float thrustPercent;
    float brakesTorque;
    float appliedYaw;

    AircraftPhysics aircraftPhysics;
    Rigidbody rb;

    private void Start()
    {
        aircraftPhysics = GetComponent<AircraftPhysics>();
        rb = GetComponent<Rigidbody>();
    }

    private bool flightHeld;

    public void SetFlightHeld(bool held)
    {
        flightHeld = held;
        if (!held) return;
        Pitch = Roll = Yaw = Flap = appliedYaw = ThrottleInput = thrustPercent = AppliedThrottle = brakesTorque = 0;
        ControlTelemetry = default;
        SetControlSurfecesAngles(0, 0, 0, 0);
        aircraftPhysics.SetThrustPercent(0);
    }

    private void Update()
    {
        bool arduino = inputMode == InputMode.Arduino;
        if (arduinoInput != null) arduinoInput.SetReading(arduino && HasControlAuthority);
        if (!HasControlAuthority || flightHeld)
        {
            Pitch = Roll = Yaw = 0;
            return;
        }

        if (arduino)
        {
            Pitch = arduinoInput != null && arduinoInput.IsConnected ? arduinoInput.Pitch : 0;
            Roll = arduinoInput != null && arduinoInput.IsConnected ? arduinoInput.Roll : 0;
            Yaw = arduinoInput != null && arduinoInput.IsConnected ? arduinoInput.Yaw : 0;
            ThrottleInput = arduinoInput != null && arduinoInput.IsConnected ? arduinoInput.ThrottleInput : 0;
            float rate = arduinoInput != null ? arduinoInput.throttleRate : 0;
            thrustPercent = FlightRcProtocol.IntegrateThrottle(thrustPercent, ThrottleInput, rate, Time.deltaTime);
        }
        else
        {
            ThrottleInput = 0;
            Pitch = Input.GetAxis("Vertical");
            Roll = Input.GetAxis("Horizontal");
            Yaw = Input.GetAxis("Yaw");
            if (Input.GetKeyDown(KeyCode.Space))
                thrustPercent = thrustPercent > 0 ? 0 : 1f;
            if (Input.GetKeyDown(KeyCode.F))
                Flap = Flap > 0 ? 0 : 0.3f;
            if (Input.GetKeyDown(KeyCode.B))
                brakesTorque = brakesTorque > 0 ? 0 : 100f;
        }

    }

    private void FixedUpdate()
    {
        if (!HasControlAuthority || flightHeld) return;
        SetControlSurfecesAngles(Pitch, Roll, Yaw, Flap);
        AppliedThrottle = thrustPercent;
        ControlTelemetry = new Vector4(AppliedThrottle, ThrottleInput, Pitch, Roll);
        appliedYaw = Yaw;
        aircraftPhysics.SetThrustPercent(AppliedThrottle);
        foreach (var wheel in wheels)
        {
            wheel.brakeTorque = brakesTorque;
            // small torque to wake up wheel collider
            wheel.motorTorque = 0.01f;
        }
    }

    public void SetControlSurfecesAngles(float pitch, float roll, float yaw, float flap)
    {
        foreach (var surface in controlSurfaces)
        {
            if (surface == null || !surface.IsControlSurface) continue;
            switch (surface.InputType)
            {
                case ControlInputType.Pitch:
                    surface.SetFlapAngle(pitch * pitchControlSensitivity * surface.InputMultiplyer);
                    break;
                case ControlInputType.Roll:
                    surface.SetFlapAngle(roll * rollControlSensitivity * surface.InputMultiplyer);
                    break;
                case ControlInputType.Yaw:
                    surface.SetFlapAngle(yaw * yawControlSensitivity * surface.InputMultiplyer);
                    break;
                case ControlInputType.Flap:
                    surface.SetFlapAngle(Flap * surface.InputMultiplyer);
                    break;
            }
        }
    }

    private void OnDisable()
    {
        if (arduinoInput != null) arduinoInput.SetReading(false);
    }

    private void OnDrawGizmos()
    {
        if (!Application.isPlaying)
            SetControlSurfecesAngles(Pitch, Roll, Yaw, Flap);
    }
}
