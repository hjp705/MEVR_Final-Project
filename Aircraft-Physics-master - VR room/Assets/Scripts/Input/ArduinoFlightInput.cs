using System;
using UnityEngine;
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
using System.Collections.Generic;
using System.Diagnostics;
using System.IO.Ports;
using System.Threading;
#endif

[DefaultExecutionOrder(-200)]
[DisallowMultipleComponent]
public sealed class ArduinoFlightInput : MonoBehaviour
{
    [Header("USB Serial (Windows only)")]
    public string comPort = "COM8";
    public int baudRate = 115200;
    [Range(0.05f, 1f)] public float dataTimeout = 0.3f;
    [Header("Mode 2 / independent calibration")]
    public FlightRcProtocol.Axis leftX = new FlightRcProtocol.Axis();
    public FlightRcProtocol.Axis leftY = new FlightRcProtocol.Axis();
    public FlightRcProtocol.Axis rightX = new FlightRcProtocol.Axis();
    public FlightRcProtocol.Axis rightY = new FlightRcProtocol.Axis();
    [Min(0f)] public float throttleRate = 0.5f;
    [Header("Optional debug panel")]
    public bool showDebugUI = true;
    public bool expandDebugUI;
    public AirplaneController flightController;

    public float Pitch { get; private set; }
    public float Roll { get; private set; }
    public float Yaw { get; private set; }
    public float ThrottleInput { get; private set; }
    public bool IsConnected { get; private set; }
    public bool LeftButton { get; private set; }
    public bool RightButton { get; private set; }
    public FlightRcProtocol.Sample Raw { get; private set; }
    public string Status { get; private set; } = "Serial Disconnected";
    private bool requested;
    private string previousStatus;
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
    private sealed class Session
    {
        public readonly object gate = new object();
        public readonly ManualResetEvent stop = new ManualResetEvent(false);
        public Thread thread;
        public volatile bool opened;
        public FlightRcProtocol.Sample sample;
        public double lastValid;
        public bool hasSample;
        public string message = "Opening serial port";
    }
    private Session session;
    private static readonly object portsGate = new object();
    private static readonly HashSet<string> ownedPorts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private static double Clock => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
#endif
    private bool CanControl
    {
        get
        {
            if (NetworkConnection.IsQuestClient) return false;
            var manager = Unity.Netcode.NetworkManager.Singleton;
            return manager == null || !manager.IsListening || manager.IsServer;
        }
    }

    public void SetReading(bool value) => requested = value;

    private void Update()
    {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        if (session != null && session.thread != null && !session.thread.IsAlive)
        {
            session.stop.Dispose();
            session = null;
        }
        if (requested && CanControl && session == null) BeginSession();
        if ((!requested || !CanControl) && session != null) StopSession(false);
        bool fresh = false;
        if (session != null)
        {
            lock (session.gate)
            {
                Raw = session.sample;
                fresh = session.opened && FlightRcProtocol.IsFresh(Clock, session.lastValid, session.hasSample, dataTimeout);
                Status = fresh ? "Serial Connected" : session.opened ? "Serial Disconnected (waiting for valid RC data)" : session.message;
            }
        }
        else Status = "Serial Disconnected (Keyboard mode / inactive)";
        IsConnected = fresh;
#else
        IsConnected = false;
        Status = "Serial Disconnected (Windows only)";
#endif
        if (IsConnected)
        {
            Yaw = leftX.Normalize(Raw.LX);
            ThrottleInput = leftY.Normalize(Raw.LY);
            Roll = rightX.Normalize(Raw.RX);
            Pitch = rightY.Normalize(Raw.RY);
            LeftButton = Raw.LeftPressed; RightButton = Raw.RightPressed;
        }
        else
        {
            Pitch = Roll = Yaw = ThrottleInput = 0;
            LeftButton = RightButton = false;
        }
        if (Status != previousStatus)
        {
            UnityEngine.Debug.Log("[BirdStrike Arduino] " + Status, this);
            previousStatus = Status;
        }
    }

#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
    private void BeginSession()
    {
        string port = (comPort ?? "").Trim().ToUpperInvariant();
        if (!System.Text.RegularExpressions.Regex.IsMatch(port, @"^COM[1-9][0-9]*$"))
        { Status = "Serial Disconnected (invalid COM port)"; return; }
        var current = new Session();
        session = current;
        int baud = baudRate;
        current.thread = new Thread(() => ReadSerial(current, port, baud)) {
            IsBackground = true, Name = "BirdStrike RC " + port
        };
        current.thread.Start();
    }

    private static void ReadSerial(Session current, string port, int baud)
    {
        bool owns = false;
        try
        {
            lock (portsGate) owns = ownedPorts.Add(port);
            if (!owns)
            {
                lock (current.gate) current.message = "Serial Disconnected (another BirdStrike reader owns " + port + ")";
                current.stop.WaitOne();
                return;
            }
            while (!current.stop.WaitOne(0))
            {
                try
                {
                    using (var serial = new SerialPort(port, baud))
                    {
                        serial.ReadTimeout = 100;
                        serial.WriteTimeout = 100;
                        serial.Handshake = Handshake.None;
                        serial.DtrEnable = true; // UNO resets once on open; wait for actual RC packets.
                        serial.RtsEnable = false;
                        serial.Open();
                        current.opened = true;
                        var framer = new FlightRcProtocol.Framer();
                        var buffer = new char[128];
                        while (!current.stop.WaitOne(0))
                        {
                            try
                            {
                                int count = serial.Read(buffer, 0, buffer.Length);
                                framer.Feed(buffer, count, sample => {
                                    lock (current.gate)
                                    {
                                        current.sample = sample;
                                        current.lastValid = Clock;
                                        current.hasSample = true;
                                    }
                                });
                            }
                            catch (TimeoutException) { }
                        }
                    }
                }
                catch (Exception ex)
                {
                    lock (current.gate) current.message = "Serial Disconnected (" + port + ": " + ex.Message + "); retry in 2s";
                }
                finally
                {
                    current.opened = false;
                    lock (current.gate) current.hasSample = false;
                }
                current.stop.WaitOne(2000);
            }
        }
        finally
        {
            current.opened = false;
            if (owns) lock (portsGate) ownedPorts.Remove(port);
        }
    }

    private void StopSession(bool wait)
    {
        if (session == null) return;
        session.stop.Set();
        // No joins during flight/mode changes; bounded wait only when leaving Play or disabling.
        if (wait && session.thread != null) session.thread.Join(300);
        // Retain a winding-down session so a mode switch cannot create a second reader.
        if (session.thread == null || !session.thread.IsAlive)
        {
            session.stop.Dispose();
            session = null;
        }
    }
#endif

    [ContextMenu("Calibrate centers (release both sticks first)")]
    public void CalibrateCenters()
    {
        if (!IsConnected) { UnityEngine.Debug.LogWarning("Calibration needs fresh Arduino packets.", this); return; }
        leftX.centerValue = Raw.LX; leftY.centerValue = Raw.LY;
        rightX.centerValue = Raw.RX; rightY.centerValue = Raw.RY;
        PlayerPrefs.SetInt("BirdStrike.RC.LX", Raw.LX);
        PlayerPrefs.SetInt("BirdStrike.RC.LY", Raw.LY);
        PlayerPrefs.SetInt("BirdStrike.RC.RX", Raw.RX);
        PlayerPrefs.SetInt("BirdStrike.RC.RY", Raw.RY);
        PlayerPrefs.Save();
    }

    private void Awake()
    {
        leftX.centerValue = PlayerPrefs.GetInt("BirdStrike.RC.LX", leftX.centerValue);
        leftY.centerValue = PlayerPrefs.GetInt("BirdStrike.RC.LY", leftY.centerValue);
        rightX.centerValue = PlayerPrefs.GetInt("BirdStrike.RC.RX", rightX.centerValue);
        rightY.centerValue = PlayerPrefs.GetInt("BirdStrike.RC.RY", rightY.centerValue);
    }

    private void OnDisable()
    {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        StopSession(true);
#endif
        IsConnected = false; Pitch = Roll = Yaw = ThrottleInput = 0;
    }
    private void OnApplicationQuit()
    {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        StopSession(true);
#endif
    }

    private void OnGUI()
    {
        if (!showDebugUI || NetworkConnection.IsQuestClient || (FarmArcadeUI.DesktopActive && !FarmArcadeUI.DebugVisible)) return;
        GUILayout.BeginArea(new Rect(12, Screen.height - (expandDebugUI ? 410 : 190), 320, expandDebugUI ? 250 : 35), GUI.skin.box);
        if (GUILayout.Button(expandDebugUI ? "Hide RC controls" : "RC input / Keyboard / Calibration")) expandDebugUI = !expandDebugUI;
        if (expandDebugUI)
        {
            if (flightController != null)
            {
                GUILayout.Label("Input Mode: " + flightController.inputMode);
                if (GUILayout.Button(flightController.inputMode == AirplaneController.InputMode.Keyboard ? "Switch to Arduino" : "Switch to Keyboard"))
                    flightController.inputMode = flightController.inputMode == AirplaneController.InputMode.Keyboard ? AirplaneController.InputMode.Arduino : AirplaneController.InputMode.Keyboard;
                GUILayout.Label("Throttle: " + (flightController.Throttle * 100).ToString("0") + "%");
            }
            GUILayout.Label("Serial Port: " + comPort + "  / " + Status);
            GUILayout.Label($"LY Throttle input: {ThrottleInput:0.00}   LX Yaw: {Yaw:0.00}");
            GUILayout.Label($"RY Pitch: {Pitch:0.00}   RX Roll: {Roll:0.00}");
            GUILayout.Label($"RAW: {Raw.LX}, {Raw.LY}, {Raw.RX}, {Raw.RY}");
            GUILayout.Label("Left Button: " + (LeftButton ? "Pressed" : "Released") + " / Right: " + (RightButton ? "Pressed" : "Released"));
            if (GUILayout.Button("Calibrate centered sticks")) CalibrateCenters();
        }
        GUILayout.EndArea();
    }
}
