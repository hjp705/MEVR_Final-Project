using System;
using System.Collections;
using System.Collections.Generic;
using System.Net;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.XR.Management;
using Unity.XR.CoreUtils;

/// <summary>LAN-only server authority. Identical scene/content must be built on both devices.</summary>
[DefaultExecutionOrder(-1000)]
public sealed class NetworkConnection : MonoBehaviour
{
    public string hostIP = "172.18.24.58";
    public ushort port = 7777;
    [Range(5, 60)] public int snapshotsPerSecond = 30;
    public float retryDelay = 3f;
    public float connectionTimeout = 12f;
    public bool autoConnect = true;

    public static bool IsQuestClient =>
        Application.platform == RuntimePlatform.Android && !Application.isEditor;
    public static NetworkConnection Instance { get; private set; }
    public string Status { get; private set; } = "Starting";
    private const string SnapshotMessage = "BirdStrike.Scene.v1";
    public Vector4 RemoteControls { get; private set; }
    public Vector4 RemoteFlight { get; private set; }
    public bool HasRemoteTelemetry => received && ConnectedToPeer && Time.unscaledTime - lastSnapshot < 1f;
    public bool ConnectedToPeer => manager != null && (IsQuestClient
        ? manager.IsConnectedClient : manager.IsServer && manager.ConnectedClientsIds.Count > 1);

    public bool HasRemoteFarmState => HasRemoteTelemetry && receivedFarmState;
    public FarmFlightSession.Phase RemoteFarmPhase { get; private set; }
    public byte RemoteFarmReady { get; private set; }
    public float RemoteFarmRemainingSeconds { get; private set; } = -1f;
    public float RemoteFarmRecoverySeconds { get; private set; } = -1f;
    public int RemoteFarmViewRevision { get; private set; }
    private int remoteSpawnRevision;
    private bool receivedFarmState;
    private float lastSnapshot = float.NegativeInfinity;
    private float lastPoseSnapshot = float.NegativeInfinity;

    public bool TryGetRemotePositions(out Vector3 aircraftWorld, out Vector3 birdWorld)
    {
        aircraftWorld = aircraftPosition;
        birdWorld = birdPosition;
        return received && ConnectedToPeer && Time.unscaledTime - lastPoseSnapshot < 1f;
    }
    private AirplaneController pilot;
    private NetworkManager manager;
    private UnityTransport transport;
    private Transform aircraft, bird;
    private AeroSurface[] surfaces;
    private BirdFlapPreview birdPreview;
    private bool attempt, received;
    private float nextAttempt, deadline, nextSend;
    private Vector3 aircraftPosition, birdPosition;
    private Quaternion aircraftRotation, birdRotation;
    private float birdIntensity, birdPhase;
    private float[] angles;
    private string ipField, portField;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        aircraft = GameObject.Find("Aircraft")?.transform;
        bird = GameObject.Find("BirdRoot")?.transform;
        if (aircraft == null || bird == null)
        {
            SetStatus("Missing Aircraft or BirdRoot; networking disabled");
            enabled = false;
            return;
        }
        pilot = aircraft.GetComponent<AirplaneController>();
        surfaces = aircraft.GetComponentsInChildren<AeroSurface>();
        angles = new float[surfaces.Length];
        birdPreview = bird.GetComponent<BirdFlapPreview>();
        hostIP = PlayerPrefs.GetString("BirdStrike.HostIP", hostIP);
        port = (ushort)Mathf.Clamp(PlayerPrefs.GetInt("BirdStrike.Port", port), 1, 65535);
        ipField = hostIP; portField = port.ToString();

        var managers = FindObjectsByType<NetworkManager>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (managers.Length > 1 || (managers.Length == 1 && managers[0].IsListening))
        {
            SetStatus("Existing/active NetworkManager conflict; refusing duplicate startup");
            enabled = false;
            return;
        }
        manager = managers.Length == 1 ? managers[0] : gameObject.AddComponent<NetworkManager>();
        transport = manager.GetComponent<UnityTransport>();
        if (transport == null) transport = manager.gameObject.AddComponent<UnityTransport>();
        // Runtime AddComponent does not deserialize an Inspector-created NetworkConfig.
        if (manager.NetworkConfig == null) manager.NetworkConfig = new NetworkConfig();
        manager.NetworkConfig.NetworkTransport = transport;
        manager.NetworkConfig.EnableSceneManagement = false;
        manager.NetworkConfig.NetworkTopology = NetworkTopologyTypes.ClientServer;
        manager.NetworkConfig.PlayerPrefab = null;
        manager.NetworkConfig.ProtocolVersion = 1;
        manager.NetworkConfig.TickRate = (uint)snapshotsPerSecond;
        manager.OnClientConnectedCallback += Connected;
        manager.OnClientDisconnectCallback += Disconnected;
        manager.OnTransportFailure += TransportFailed;
        if (IsQuestClient) ConfigureQuest();
        else
        {
            // Desktop simulation does not initialize the PC OpenXR runtime.
            var origin = FindFirstObjectByType<XROrigin>();
            if (origin != null)
            {
                var driver = origin.Camera.GetComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>();
                if (driver != null) driver.enabled = false;
                origin.Camera.stereoTargetEye = StereoTargetEyeMask.None;
            }
        }
    }

    private IEnumerator Start()
    {
        // Only the native Quest player initializes XR. Windows has no streaming dependency.
        if (IsQuestClient && XRGeneralSettings.Instance != null)
        {
            var xr = XRGeneralSettings.Instance.Manager;
            if (xr.activeLoader == null) yield return xr.InitializeLoader();
            if (xr.activeLoader != null) xr.StartSubsystems();
            else SetStatus("OpenXR initialization failed; check Android XR settings");
        }
        nextAttempt = Time.unscaledTime;
    }

    private void ConfigureQuest()
    {
        aircraft.GetComponent<AirplaneController>().enabled = false;
        aircraft.GetComponent<AircraftPhysics>().enabled = false;
        foreach (var rb in aircraft.GetComponentsInChildren<Rigidbody>())
        { rb.isKinematic = true; rb.detectCollisions = false; }
        foreach (var collider in aircraft.GetComponentsInChildren<Collider>()) collider.enabled = false;
        foreach (var camera in FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (camera.name == "BirdCamera") camera.gameObject.SetActive(false);
        foreach (var canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            if (canvas.renderMode == RenderMode.ScreenSpaceOverlay) canvas.gameObject.SetActive(false);
        var origin = FindFirstObjectByType<XROrigin>();
        if (origin == null) { SetStatus("Missing XR Origin"); return; }
        var seat = new GameObject("Network PilotSeat").transform;
        seat.SetParent(aircraft, false);
        seat.localPosition = new Vector3(-0.22f, 1.18f, 1.03f);
        origin.transform.SetParent(seat, false);
        origin.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Device;
        origin.CameraYOffset = 0;
        origin.CameraFloorOffsetObject.transform.localPosition = Vector3.zero;
    }

    private void Update()
    {
        if (manager == null) return;
        float now = Time.unscaledTime;
        if (attempt && now > deadline && !manager.IsConnectedClient && !manager.IsServer)
            Fail("Connection timed out; check host IP, UDP 7777, firewall and Wi-Fi isolation");
        if (autoConnect && !attempt && !manager.IsListening && !manager.ShutdownInProgress && now >= nextAttempt)
            BeginConnection();
        if (manager.IsServer && now >= nextSend)
        {
            nextSend = now + 1f / snapshotsPerSecond;
            SendSnapshot();
        }
        if (IsQuestClient && received && manager.IsConnectedClient)
        {
            float t = 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime);
            aircraft.SetPositionAndRotation(Vector3.Lerp(aircraft.position, aircraftPosition, t),
                Quaternion.Slerp(aircraft.rotation, aircraftRotation, t));
            bird.SetPositionAndRotation(Vector3.Lerp(bird.position, birdPosition, t),
                Quaternion.Slerp(bird.rotation, birdRotation, t));
            for (int i = 0; i < surfaces.Length; i++) surfaces[i].SetFlapAngle(angles[i]);
            birdPreview.ApplyRemoteAnimation(birdIntensity, birdPhase);
        }
    }

    public void BeginConnection()
    {
        if (manager == null || attempt || manager.IsListening || manager.ShutdownInProgress) return;
        if (!IPAddress.TryParse(hostIP, out var address) || address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork)
        { SetStatus("Enter a valid IPv4 address"); nextAttempt = Time.unscaledTime + retryDelay; return; }
        attempt = true; received = false; receivedFarmState = false; lastSnapshot = float.NegativeInfinity;
        deadline = Time.unscaledTime + connectionTimeout;
        transport.SetConnectionData(hostIP, port, "0.0.0.0");
        SetStatus(IsQuestClient ? "Connecting to host" : "Starting Windows Host");
        try
        {
            bool started = IsQuestClient ? manager.StartClient() : manager.StartHost();
            if (!started) { Fail("NGO startup failed; check previous transport log / port in use"); return; }
            manager.CustomMessagingManager.RegisterNamedMessageHandler(SnapshotMessage, ReceiveSnapshot);
            if (!IsQuestClient) { attempt = false; SetStatus("Host listening on 0.0.0.0:" + port); }
        }
        catch (Exception ex) { Fail(ex.Message); }
    }

    private void Connected(ulong id)
    {
        if (IsQuestClient) { attempt = false; SetStatus("Connected to Host"); }
        else SetStatus("Host: connected client " + id);
    }
    private void Disconnected(ulong id)
    {
        if (!IsQuestClient) { SetStatus("Host: disconnected client " + id); return; }
        Fail(string.IsNullOrEmpty(manager.DisconnectReason) ? "Disconnected / host unreachable (transport timeout)" : manager.DisconnectReason);
    }
    private void TransportFailed() => Fail("UDP transport failure; check network and port availability");
    private void Fail(string reason)
    {
        attempt = false; received = false;
        nextAttempt = Time.unscaledTime + retryDelay;
        SetStatus(reason + "; retrying in " + retryDelay + "s");
        if (manager != null && !manager.ShutdownInProgress) manager.Shutdown();
    }
    private void SetStatus(string value) { Status = value; Debug.Log("[BirdStrike LAN] " + value); }

    private void SendSnapshot()
    {
        using (var writer = new FastBufferWriter(1024, Allocator.Temp))
        {
            writer.WriteValueSafe(aircraft.position);
            writer.WriteValueSafe(aircraft.rotation);
            writer.WriteValueSafe(bird.position);
            writer.WriteValueSafe(bird.rotation);
            writer.WriteValueSafe(birdPreview.Intensity);
            writer.WriteValueSafe(birdPreview.FlapPhase);
            writer.WriteValueSafe(surfaces.Length);
            foreach (var surface in surfaces) writer.WriteValueSafe(surface.NetworkFlapAngle);
            writer.WriteValueSafe(pilot.ControlTelemetry);
            writer.WriteValueSafe(pilot.FlightTelemetry);
            if (pilot.TryGetComponent<FarmFlightSession>(out var farm))
            {
                writer.WriteValueSafe((byte)farm.State);
                writer.WriteValueSafe((byte)((farm.PilotReady ? 1 : 0) | (farm.BirdReady ? 2 : 0)));
                writer.WriteValueSafe(farm.SpawnRevision);
                writer.WriteValueSafe(farm.ViewRevision);
                writer.WriteValueSafe(farm.RemainingSeconds);
                writer.WriteValueSafe(farm.RecoverySecondsLeft);
            }
            foreach (var id in manager.ConnectedClientsIds)
                if (id != NetworkManager.ServerClientId)
                    manager.CustomMessagingManager.SendNamedMessage(SnapshotMessage, id, writer, NetworkDelivery.UnreliableSequenced);
        }
    }
    private void ReceiveSnapshot(ulong sender, FastBufferReader reader)
    {
        if (!IsQuestClient || sender != NetworkManager.ServerClientId) return;
        if (!reader.TryBeginRead(68)) return;
        reader.ReadValueSafe(out Vector3 ap); reader.ReadValueSafe(out Quaternion ar);
        reader.ReadValueSafe(out Vector3 bp); reader.ReadValueSafe(out Quaternion br);
        reader.ReadValueSafe(out float intensity); reader.ReadValueSafe(out float phase);
        reader.ReadValueSafe(out int count);
        if (count != surfaces.Length || !reader.TryBeginRead(count * sizeof(float)))
        { SetStatus("Scene content mismatch; build identical scene on both devices"); return; }
        aircraftPosition = ap; aircraftRotation = ar; birdPosition = bp; birdRotation = br;
        birdIntensity = intensity; birdPhase = phase;
        for (int i = 0; i < count; i++) reader.ReadValueSafe(out angles[i]);
        lastPoseSnapshot = Time.unscaledTime;
        if (!received)
        {
            aircraft.SetPositionAndRotation(ap, ar); bird.SetPositionAndRotation(bp, br);
            received = true;
        }
        if (reader.TryBeginRead(8 * sizeof(float)))
        {
            reader.ReadValueSafe(out Vector4 controls);
            reader.ReadValueSafe(out Vector4 flight);
            RemoteControls = controls;
            RemoteFlight = flight;
            lastSnapshot = Time.unscaledTime;
            if (reader.TryBeginRead(2 + sizeof(int)))
            {
                reader.ReadValueSafe(out byte farmPhase);
                reader.ReadValueSafe(out byte ready);
                reader.ReadValueSafe(out int revision);
                if (receivedFarmState && revision != remoteSpawnRevision)
                    aircraft.SetPositionAndRotation(ap, ar);
                remoteSpawnRevision = revision;
                RemoteFarmPhase = (FarmFlightSession.Phase)farmPhase;
                RemoteFarmReady = ready;
                if (reader.TryBeginRead(sizeof(int)))
                {
                    reader.ReadValueSafe(out int viewRevision);
                    RemoteFarmViewRevision = viewRevision;
                }
                else
                    RemoteFarmViewRevision = 0;
                RemoteFarmRemainingSeconds = -1f;
                if (reader.TryBeginRead(sizeof(float)))
                {
                    reader.ReadValueSafe(out float remaining);
                    RemoteFarmRemainingSeconds = remaining;
                }
                RemoteFarmRecoverySeconds = -1f;
                if (reader.TryBeginRead(sizeof(float)))
                {
                    reader.ReadValueSafe(out float recovery);
                    RemoteFarmRecoverySeconds = recovery;
                }
                receivedFarmState = true;
            }
        }
    }
    private void OnGUI()
    {
        if (IsQuestClient || (FlightComfortUI.Instance != null && !FlightComfortUI.Instance.ShowNetworkDetails)) return;
        GUILayout.BeginArea(new Rect(10, 100, 440, 165), GUI.skin.box);
        GUILayout.Label("Bird Strike LAN | Windows Host | " + Status);
        GUILayout.Label("Quest must use this PC's Wi-Fi IPv4 (not 0.0.0.0)");
        ipField = GUILayout.TextField(ipField ?? hostIP);
        portField = GUILayout.TextField(portField ?? port.ToString());
        if (GUILayout.Button("Save endpoint / Restart"))
        {
            if (IPAddress.TryParse(ipField, out _) && ushort.TryParse(portField, out var value) && value > 0)
            {
                hostIP = ipField; port = value;
                PlayerPrefs.SetString("BirdStrike.HostIP", hostIP);
                PlayerPrefs.SetInt("BirdStrike.Port", port); PlayerPrefs.Save();
                Fail("Endpoint changed");
            }
        }
        GUILayout.EndArea();
    }
    private void OnDestroy()
    {
        if (manager != null)
        {
            manager.OnClientConnectedCallback -= Connected;
            manager.OnClientDisconnectCallback -= Disconnected;
            manager.OnTransportFailure -= TransportFailed;
            if (manager.IsListening) manager.Shutdown();
        }
        if (Instance == this) Instance = null;
    }
}
