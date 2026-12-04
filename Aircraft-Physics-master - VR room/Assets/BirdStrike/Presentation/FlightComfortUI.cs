using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Unity.XR.CoreUtils;

/// <summary>Low-detail training environment and cockpit instruments; never changes tracked head pose.</summary>
[DefaultExecutionOrder(-800)]
public sealed class FlightComfortUI : MonoBehaviour
{
    public static FlightComfortUI Instance { get; private set; }
    public bool ShowNetworkDetails { get; private set; }
    [Header("Comfort presentation")]
    public bool useOpenSea = true;
    public bool smoothDesktopCamera = true;
    private Transform aircraft, bird;
    [Header("Pilot HUD")]
    [SerializeField] private Camera pilotCamera;
    [SerializeField] private Canvas birdDesktopCanvas;
    [SerializeField] private AirplaneController pilot;
    [SerializeField] private Shader stereoHudShader;
    private Canvas pilotCanvas;
    private Text throttleText, axisText, flightText, statusText;
    private RectTransform throttleFill;
    private Text pilotLocations;
    private string aircraftLocation = "Altitude -- m   |   X --   Y --   Z --";
    private string birdLocation = "Altitude -- m   |   X --   Y --   Z --";
    private GUIStyle birdHeading, birdReading, birdButton;
    private Material stereoHudMaterial;
    private float nextSample;
    private readonly List<Material> materials = new List<Material>();
    private Font font;
    private BirdFlapPreview preview;
    private readonly Color ink = new Color(0.035f, 0.08f, 0.12f, 0.94f);
    private readonly Color mint = new Color(0.44f, 0.94f, 0.79f);
    private bool quest;
    private FieldOperatorView fieldView;

    private void Awake()
    {
        if (Instance != null) { Destroy(gameObject); return; }
        Instance = this;
    }
    private void Start()
    {
        quest = NetworkConnection.IsQuestClient;
        fieldView = GetComponent<FieldOperatorView>();
        aircraft = GameObject.Find("Aircraft")?.transform;
        bird = GameObject.Find("BirdRoot")?.transform;
        if (aircraft == null || bird == null) return;
        preview = bird.GetComponent<BirdFlapPreview>();
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (useOpenSea) BuildEnvironment();
        BuildHUD();
    }
    private Material Flat(Color color)
    {
        var shader = Shader.Find("Unlit/Color");
        if (shader == null) shader = Shader.Find("Standard");
        var mat = new Material(shader) { color = color };
        materials.Add(mat);
        return mat;
    }
    private void BuildEnvironment()
    {
        var level = GameObject.Find("Level");
        if (level != null)
        {
            // Retain the ground collider. Remove obstacles together with their visuals, avoiding invisible walls.
            foreach (Transform child in level.transform)
            {
                if (child.name == "Floor")
                {
                    var renderer = child.GetComponent<Renderer>();
                    if (renderer != null) renderer.sharedMaterial = Flat(new Color(0.28f, 0.47f, 0.53f));
                }
                else child.gameObject.SetActive(false);
            }
        }
        var sea = GameObject.CreatePrimitive(PrimitiveType.Plane);
        sea.name = "Calm Sea";
        sea.transform.SetParent(transform, false);
        sea.transform.position = new Vector3(0, -0.08f, 0);
        sea.transform.localScale = Vector3.one * 500f;
        sea.GetComponent<Collider>().enabled = false;
        sea.GetComponent<Renderer>().sharedMaterial = Flat(new Color(0.28f, 0.47f, 0.53f));
        // A plain runway provides a stationary take-off reference without repeated grid patterns.
        var runway = GameObject.CreatePrimitive(PrimitiveType.Cube);
        runway.name = "Quiet Runway";
        runway.transform.SetParent(transform, false);
        runway.transform.position = new Vector3(0, -0.035f, 220);
        runway.transform.localScale = new Vector3(22, 0.04f, 650);
        runway.GetComponent<Collider>().enabled = false;
        runway.GetComponent<Renderer>().sharedMaterial = Flat(new Color(0.36f, 0.42f, 0.43f));
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.69f, 0.81f, 0.84f);
        RenderSettings.fogStartDistance = 350f;
        RenderSettings.fogEndDistance = 1800f;
        gameObject.AddComponent<CarrierSeaScenery>().Build();
        // No animated ocean, camera shake, or post-processing.
    }
    private RectTransform Box(string name, Transform parent, Vector2 min, Vector2 max, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = min; rect.anchorMax = max;
        rect.offsetMin = Vector2.zero; rect.offsetMax = Vector2.zero;
        var image = go.GetComponent<Image>();
        if (stereoHudMaterial != null) image.material = stereoHudMaterial;
        image.color = color; image.raycastTarget = false;
        return rect;
    }
    private Text Label(string name, Transform parent, string value, int size, Color color,
        Vector2 min, Vector2 max, TextAnchor alignment = TextAnchor.MiddleLeft)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = min; rect.anchorMax = max;
        rect.offsetMin = new Vector2(16, 0); rect.offsetMax = new Vector2(-16, 0);
        var text = go.GetComponent<Text>();
        if (stereoHudMaterial != null) text.material = stereoHudMaterial;
        text.font = font; text.fontSize = size; text.color = color; text.text = value;
        text.alignment = alignment; text.raycastTarget = false;
        return text;
    }
    private void BuildHUD()
    {
        if (pilotCamera == null || pilot == null) return;
        var go = new GameObject("Pilot HUD", typeof(RectTransform), typeof(Canvas));
        var root = go.GetComponent<RectTransform>();
        pilotCanvas = go.GetComponent<Canvas>();
        pilotCanvas.sortingOrder = 100;
        if (quest)
        {
            stereoHudMaterial = new Material(stereoHudShader);
            materials.Add(stereoHudMaterial);
            root.SetParent(pilotCamera.transform, false);
            root.localPosition = new Vector3(-0.56f, 0.5f, 1.1f);
            root.localScale = Vector3.one * 0.001f;
            root.sizeDelta = new Vector2(310, 156);
            pilotCanvas.renderMode = RenderMode.WorldSpace;
            pilotCanvas.worldCamera = pilotCamera;
        }
        else
        {
            root.SetParent(transform, false);
            pilotCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1440, 900);
            scaler.matchWidthOrHeight = 1f;
            var frame = new GameObject("Top Left", typeof(RectTransform)).GetComponent<RectTransform>();
            frame.SetParent(root, false);
            frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(0, 1);
            frame.anchoredPosition = new Vector2(18, -18);
            frame.sizeDelta = new Vector2(310, 156);
            root = frame;

            var origin = pilotCamera.GetComponentInParent<XROrigin>();
            if (origin != null && fieldView == null)
            {
                origin.transform.SetParent(aircraft, false);
                origin.transform.SetLocalPositionAndRotation(new Vector3(-0.22f, 1.18f, 1.03f), Quaternion.identity);
                origin.CameraFloorOffsetObject.transform.localPosition = Vector3.zero;
            }
            SetDesktopPilotView(fieldView != null);
        }

        var panel = Box("Instruments", root, Vector2.zero, Vector2.one, new Color(ink.r, ink.g, ink.b, 0.86f));
        throttleText = Label("Throttle", panel, "", 18, mint, new Vector2(0, 0.77f), Vector2.one);
        var track = Box("Throttle Track", panel, new Vector2(0.05f, 0.745f), new Vector2(0.95f, 0.79f), new Color(0.2f, 0.33f, 0.37f));
        throttleFill = Box("Throttle Fill", track, Vector2.zero, Vector2.up, mint);
        axisText = Label("Control Inputs", panel, "", 15, Color.white, new Vector2(0, 0.43f), new Vector2(1, 0.73f));
        flightText = Label("Flight Data", panel, "", 15, Color.white, new Vector2(0, 0.30f), new Vector2(1, 0.43f));
        statusText = Label("Status", panel, "", 13, Color.white, Vector2.zero, new Vector2(1, 0.30f));
        var locations = Box("World Positions", root, Vector2.zero, Vector2.right, new Color(ink.r, ink.g, ink.b, 0.86f));
        locations.offsetMin = new Vector2(0, -82);
        locations.offsetMax = new Vector2(0, -6);
        pilotLocations = Label("Aircraft and Bird Positions", locations, "", 14, Color.white, Vector2.zero, Vector2.one);
    }

    private void SetDesktopPilotView(bool active)
    {
        pilotCanvas.enabled = active;
        if (fieldView != null) fieldView.SetDesktopPilot(active);
        if (active) ShowNetworkDetails = false;
        if (birdDesktopCanvas != null) birdDesktopCanvas.enabled = !active;
    }

    private void LateUpdate()
    {
        if (pilotCanvas == null) return;
        if (!quest && Input.GetKeyDown(KeyCode.F2)) SetDesktopPilotView(!pilotCanvas.enabled);
        if (Time.unscaledTime < nextSample) return;
        nextSample = Time.unscaledTime + 0.05f;
        var connection = NetworkConnection.Instance;
        UpdateLocations(connection);
        if (!pilotCanvas.enabled) return;
        bool connected = connection != null && connection.ConnectedToPeer;
        bool available = !quest || (connection != null && connection.HasRemoteTelemetry);
        var controls = quest ? available ? connection.RemoteControls : default : pilot.ControlTelemetry;
        var flight = quest ? available ? connection.RemoteFlight : default : pilot.FlightTelemetry;
        throttleText.text = available ? $"Throttle   {controls.x:P0}" : "Throttle   --";
        throttleFill.anchorMax = new Vector2(Mathf.Clamp01(controls.x), 1);
        axisText.text = available
            ? $"Throttle Input   {controls.y:0.00}     Pitch   {controls.z:0.00}\nRoll   {controls.w:0.00}                     Yaw    {flight.x:0.00}"
            : "Throttle Input   --     Pitch   --\nRoll   --                     Yaw   --";
        flightText.text = available ? $"Speed   {flight.y:0.0} m/s     Altitude   {flight.z:0.0} m" : "Speed   --     Altitude   --";
        string mode = available ? (flight.w == 0 ? "Keyboard" : "Arduino") : "--";
        string arduinoStatus = available ? LinkStatus(flight.w == 2) : "--";
        statusText.text = $"Input Mode   {mode}\nArduino Status   {arduinoStatus}\nNetwork Status   {LinkStatus(connected)}";
    }

    private static string LinkStatus(bool connected) => connected ? "Connected" : "Disconnected";

    private void UpdateLocations(NetworkConnection connection)
    {
        Vector3 aircraftWorld = aircraft.position;
        Vector3 birdWorld = bird.position;
        bool available = !quest || (connection != null && connection.TryGetRemotePositions(out aircraftWorld, out birdWorld));
        const string missing = "Altitude -- m   |   X --   Y --   Z --";
        aircraftLocation = available ? FormatLocation(aircraftWorld) : missing;
        birdLocation = available ? FormatLocation(birdWorld) : missing;
        pilotLocations.text = $"Aircraft  {aircraftLocation}\nBird        {birdLocation}".Replace("   |   ", "\n");
    }

    private static string FormatLocation(Vector3 world) =>
        $"Altitude {world.y:0.0} m   |   X {world.x:0.0}   Y {world.y:0.0}   Z {world.z:0.0}";

    private void CreateBirdStyles()
    {
        var plum = new Color(0.25f, 0.18f, 0.32f);
        birdHeading = new GUIStyle(GUI.skin.label) { fontSize = 17, fontStyle = FontStyle.Bold };
        birdReading = new GUIStyle(GUI.skin.label) { fontSize = 13 };
        birdButton = new GUIStyle(GUI.skin.button) { fontSize = 13, fixedHeight = 27 };
        birdHeading.normal.textColor = plum;
        birdReading.normal.textColor = plum;
        birdButton.normal.textColor = plum;
    }

    private void DrawBirdCard(Rect rect, Color color)
    {
        GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, color, 0, 12);
    }

    private void OnGUI()
    {
        if (quest || pilotCanvas == null) return;
        var oldMatrix = GUI.matrix;
        float scale = Mathf.Min(Screen.height / 900f, Screen.width / 700f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
        if (pilotCanvas.enabled)
        {
            GUI.Label(new Rect(18, 264, 160, 24), "F2  Bird view");
            if (fieldView != null)
            {
                string nextView = fieldView.IsFpv ? "Ground operator" : "Drone FPV";
                if (GUI.Button(new Rect(18, 291, 170, 27), "F3  " + nextView))
                    fieldView.ToggleFpv();
            }
            GUI.matrix = oldMatrix;
            return;
        }

        if (birdHeading == null) CreateBirdStyles();
        var card = new Rect(Screen.width / scale - 374, 18, 356, 247);
        DrawBirdCard(card, new Color(1f, 0.96f, 0.90f, 0.97f));
        GUILayout.BeginArea(new Rect(card.x + 14, card.y + 9, card.width - 28, card.height - 16));
        GUILayout.Label("Bird view", birdHeading);
        DrawBirdCard(new Rect(0, 27, card.width - 28, 43), new Color(0.98f, 0.83f, 0.88f));
        DrawBirdCard(new Rect(0, 75, card.width - 28, 43), new Color(0.79f, 0.93f, 0.88f));
        GUI.Label(new Rect(9, 27, 300, 21), "Bird", birdHeading);
        GUI.Label(new Rect(9, 47, 308, 20), birdLocation, birdReading);
        GUI.Label(new Rect(9, 75, 300, 21), "Aircraft", birdHeading);
        GUI.Label(new Rect(9, 95, 308, 20), aircraftLocation, birdReading);
        GUILayout.Space(98);
        if (preview != null)
        {
            GUILayout.Label($"Wingbeats   {preview.Intensity * 3.5f:0.0} / s", birdReading);
            preview.SetPreviewIntensity(GUILayout.HorizontalSlider(preview.Intensity, 0, 1));
        }
        GUILayout.Space(4);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button(fieldView == null ? "Pilot view (F2)" : "Operator view (F2)", birdButton)) SetDesktopPilotView(true);
        if (GUILayout.Button(ShowNetworkDetails ? "Hide network" : "Network settings", birdButton))
            ShowNetworkDetails = !ShowNetworkDetails;
        GUILayout.EndHorizontal();
        GUILayout.EndArea();
        GUI.matrix = oldMatrix;
    }
    private void OnDestroy()
    {
        foreach (var mat in materials) if (mat != null) Destroy(mat);
        if (Instance == this) Instance = null;
    }
}
