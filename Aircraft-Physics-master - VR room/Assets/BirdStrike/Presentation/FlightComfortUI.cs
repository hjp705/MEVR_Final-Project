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
    private Text speedText, altitudeText, linkText, hintText;
    private Vector3 previousPosition;
    private float speed, nextSample;
    private readonly List<Material> materials = new List<Material>();
    private Font font;
    private BirdFlapPreview preview;
    private readonly Color ink = new Color(0.035f, 0.08f, 0.12f, 0.94f);
    private readonly Color mint = new Color(0.44f, 0.94f, 0.79f);
    private bool quest;

    private void Awake()
    {
        if (Instance != null) { Destroy(gameObject); return; }
        Instance = this;
    }
    private void Start()
    {
        quest = NetworkConnection.IsQuestClient;
        aircraft = GameObject.Find("Aircraft")?.transform;
        bird = GameObject.Find("BirdRoot")?.transform;
        if (aircraft == null || bird == null) return;
        preview = bird.GetComponent<BirdFlapPreview>();
        previousPosition = aircraft.position;
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (useOpenSea) BuildEnvironment();
        // Keep original flight text objects alive for AirplaneController references, but hide their canvas.
        var legacy = GameObject.Find("Canvas");
        if (legacy != null && legacy.TryGetComponent<Canvas>(out var oldCanvas)) oldCanvas.enabled = false;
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
        text.font = font; text.fontSize = size; text.color = color; text.text = value;
        text.alignment = alignment; text.raycastTarget = false;
        return text;
    }
    private void BuildHUD()
    {
        var go = new GameObject("Bird Strike Flight HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.transform.SetParent(transform, false);
        var canvas = go.GetComponent<Canvas>();
        var root = go.GetComponent<RectTransform>();
        if (quest)
        {
            var origin = FindFirstObjectByType<XROrigin>();
            if (origin == null) return;
            // Instrument panel is fixed to the cockpit, not to tracked head movement.
            go.transform.SetParent(origin.transform, false);
            go.transform.localPosition = new Vector3(0, -0.38f, 1.3f);
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one * 0.001f;
            root.sizeDelta = new Vector2(1000, 210);
            canvas.renderMode = RenderMode.WorldSpace;
            var oldStatus = origin.Camera.transform.Find("LAN Status");
            if (oldStatus != null) oldStatus.gameObject.SetActive(false);
        }
        else
        {
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1440, 900);
            scaler.matchWidthOrHeight = 0.5f;
        }

        var top = Box("Header", root, new Vector2(0.025f, quest ? 0.72f : 0.89f), new Vector2(0.975f, quest ? 1f : 0.975f), ink);
        Box("Accent", top, Vector2.zero, new Vector2(0.004f, 1), mint);
        Label("Title", top, "BIRD STRIKE  /  CARRIER", quest ? 23 : 27, Color.white, Vector2.zero, new Vector2(0.65f, 1));
        linkText = Label("Connection", top, "LAN  /  STARTING", 18, mint, new Vector2(0.64f, 0), Vector2.one, TextAnchor.MiddleRight);

        var bottom = Box("Instruments", root, new Vector2(0.025f, quest ? 0f : 0.035f), new Vector2(0.975f, quest ? 0.69f : 0.15f), ink);
        Label("Speed caption", bottom, "AIRCRAFT SPEED", 15, mint, new Vector2(0, 0.6f), new Vector2(0.24f, 1));
        speedText = Label("Speed", bottom, "-- m/s", 32, Color.white, Vector2.zero, new Vector2(0.24f, 0.65f));
        Label("Altitude caption", bottom, "ALTITUDE / WORLD Y", 15, mint, new Vector2(0.25f, 0.6f), new Vector2(0.5f, 1));
        altitudeText = Label("Altitude", bottom, "-- m", 32, Color.white, new Vector2(0.25f, 0), new Vector2(0.5f, 0.65f));
        hintText = Label("Hint", bottom, quest ? "PILOT VIEW\nKeep looking toward the horizon" : "BIRD VIEW\nSPACE Thrust   |   Arrows / WASD Pitch & roll", 18,
            new Color(0.82f, 0.89f, 0.91f), new Vector2(0.51f, 0), Vector2.one);
    }
    private void LateUpdate()
    {
        if (aircraft == null || speedText == null) return;
        float dt = Time.deltaTime;
        if (dt > 0)
        {
            float measured = Vector3.Distance(aircraft.position, previousPosition) / dt;
            speed = Mathf.Lerp(speed, measured, 1 - Mathf.Exp(-3f * dt));
        }
        previousPosition = aircraft.position;
        if (Time.unscaledTime < nextSample) return;
        nextSample = Time.unscaledTime + 0.15f;
        speedText.text = speed.ToString("0.0") + " m/s";
        altitudeText.text = aircraft.position.y.ToString("0.0") + " m";
        var connection = NetworkConnection.Instance;
        linkText.text = connection == null ? "LAN / OFFLINE" : connection.Status;
    }
    private void OnGUI()
    {
        if (quest) return;
        // Controls remain outside the main viewing region.
        var oldMatrix = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity,
            new Vector3(Screen.width / 1440f, Screen.height / 900f, 1));
        GUILayout.BeginArea(new Rect(1110, 115, 294, 105), GUI.skin.box);
        GUILayout.Label("BIRD / FLAP INTENSITY");
        if (preview != null)
        {
            float value = GUILayout.HorizontalSlider(preview.Intensity, 0, 1);
            preview.SetPreviewIntensity(value);
            GUILayout.Label((value * 3.5f).ToString("0.0") + " flaps/s");
        }
        if (GUILayout.Button(ShowNetworkDetails ? "Hide network settings" : "Network settings"))
            ShowNetworkDetails = !ShowNetworkDetails;
        GUILayout.EndArea();
        GUI.matrix = oldMatrix;
    }
    private void OnDestroy()
    {
        foreach (var mat in materials) if (mat != null) Destroy(mat);
        if (Instance == this) Instance = null;
    }
}
