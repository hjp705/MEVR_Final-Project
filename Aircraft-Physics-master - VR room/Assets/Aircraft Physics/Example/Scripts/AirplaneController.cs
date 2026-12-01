using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class AirplaneController : MonoBehaviour
{
    public enum InputMode { Keyboard, Arduino }
    [Header("Flight input")]
    public InputMode inputMode = InputMode.Keyboard;
    public ArduinoFlightInput arduinoInput;
    public float Throttle => thrustPercent;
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
    [SerializeField]
    Text displayText = null;

    float thrustPercent;
    float brakesTorque;

    AircraftPhysics aircraftPhysics;
    Rigidbody rb;

    private void Start()
    {
        aircraftPhysics = GetComponent<AircraftPhysics>();
        rb = GetComponent<Rigidbody>();
    }

    private void Update()
    {
        bool arduino = inputMode == InputMode.Arduino;
        if (arduinoInput != null) arduinoInput.SetReading(arduino && HasControlAuthority);
        if (!HasControlAuthority)
        {
            Pitch = Roll = Yaw = 0;
            return;
        }

        if (arduino)
        {
            Pitch = arduinoInput != null && arduinoInput.IsConnected ? arduinoInput.Pitch : 0;
            Roll = arduinoInput != null && arduinoInput.IsConnected ? arduinoInput.Roll : 0;
            Yaw = arduinoInput != null && arduinoInput.IsConnected ? arduinoInput.Yaw : 0;
            float change = arduinoInput != null && arduinoInput.IsConnected ? arduinoInput.ThrottleInput : 0;
            float rate = arduinoInput != null ? arduinoInput.throttleRate : 0;
            thrustPercent = FlightRcProtocol.IntegrateThrottle(thrustPercent, change, rate, Time.deltaTime);
        }
        else
        {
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

        if (displayText == null) return;
        displayText.text = "V: " + ((int)rb.linearVelocity.magnitude).ToString("D3") + " m/s\n";
        displayText.text += "A: " + ((int)transform.position.y).ToString("D4") + " m\n";
        displayText.text += "T: " + (int)(thrustPercent * 100) + "%\n";
        displayText.text += brakesTorque > 0 ? "B: ON" : "B: OFF";
    }

    private void FixedUpdate()
    {
        if (!HasControlAuthority) return;
        SetControlSurfecesAngles(Pitch, Roll, Yaw, Flap);
        aircraftPhysics.SetThrustPercent(thrustPercent);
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
