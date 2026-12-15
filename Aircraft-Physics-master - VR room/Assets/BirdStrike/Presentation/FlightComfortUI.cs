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
    private FarmArcadeUI arcade;
    private Texture2D arcadeBird, arcadePilot;
    private bool questDebug, questDebugPressed, questMotionPressed;
    private bool questReducedMotion, questResultVisible;
    private CanvasGroup questResultGroup;
    private Animator questResultAnimator;
    [SerializeField] private AudioClip arcadeClickSound, arcadeWinSound;

    public void PlayArcadeSound(bool win)
    {
        var clip = win ? arcadeWinSound : arcadeClickSound;
        if (!clip) return;
        if (!TryGetComponent<AudioSource>(out var source))
        {
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
        }
        source.PlayOneShot(clip, PlayerPrefs.GetFloat("BirdStrike.SfxVolume", 1f));
    }

    public bool HasArcadeSounds => arcadeClickSound || arcadeWinSound;
    public bool ArcadePilotView => pilotCanvas && pilotCanvas.enabled;

    public void ToggleArcadeView() => SetDesktopPilotView(!ArcadePilotView);
    public void ToggleArcadeNetwork() => ShowNetworkDetails = !ShowNetworkDetails;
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
    private FarmFlightSession farmSession;
    private RectTransform farmNotice;
    private RectTransform questVictoryShade;
    private const float TimerOpacity = 0.58f;
    private const float VictoryPanelOpacity = 0.84f;
    private static readonly Color VictoryShade = new Color(0f, 0f, 0f, 0.62f);
    private static readonly Color VictoryPanel = new Color(1f, 0.90f, 0.23f, VictoryPanelOpacity);
    private static readonly Color VictoryText = new Color(0.17f, 0.12f, 0.025f);
    private GUIStyle roundTimerStyle;
    private static readonly Color CountdownRed = new Color(1f, 0.24f, 0.24f);
    private Text farmNoticeText;
    private UnityEngine.UI.Image farmNoticeBackground;
    private float victoryShownAt = -1f;
    private GUIStyle victoryHeading;
    private Texture2D victoryTrophy;
    private RawImage questVictoryTrophy;
    private GUIStyle victoryReading;
    private static readonly Color[] ConfettiColors =
    {
        new Color(0.98f, 0.34f, 0.39f), new Color(1f, 0.74f, 0.25f),
        new Color(0.34f, 0.82f, 0.63f), new Color(0.39f, 0.67f, 1f),
        new Color(0.94f, 0.55f, 0.88f)
    };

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
        farmSession = aircraft.GetComponent<FarmFlightSession>();
        BuildHUD();
        if (!quest && fieldView && farmSession && pilotCanvas)
        {
            pilotCanvas.gameObject.AddComponent<CanvasGroup>().alpha = 0f;
            arcade = gameObject.AddComponent<FarmArcadeUI>();
            arcade.Bind(this, fieldView, farmSession, pilot, bird, aircraft);
        }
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
        bool farmHud = fieldView != null;
        if (farmHud)
        {
            victoryTrophy = Resources.Load<Texture2D>("FarmVictoryTrophy");
            arcadeBird = Resources.Load<Texture2D>("ArcadeBird");
            arcadePilot = Resources.Load<Texture2D>("ArcadePilot");
        }
        Vector2 panelSize = farmHud ? new Vector2(440, 222) : new Vector2(310, 156);
        if (quest)
        {
            stereoHudMaterial = new Material(stereoHudShader);
            materials.Add(stereoHudMaterial);
            root.SetParent(pilotCamera.transform, false);
            root.localPosition = farmHud ? new Vector3(0, 0.30f, 1.15f) : new Vector3(-0.56f, 0.5f, 1.1f);
            root.localScale = Vector3.one * 0.001f;
            root.sizeDelta = panelSize;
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
            frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(farmHud ? 0.5f : 0f, 1f);
            frame.anchoredPosition = new Vector2(farmHud ? 0f : 18f, -18f);
            frame.sizeDelta = panelSize;
            root = frame;

            var origin = pilotCamera.GetComponentInParent<XROrigin>();
            if (origin != null && fieldView == null)
            {
                origin.transform.SetParent(aircraft, false);
                origin.transform.SetLocalPositionAndRotation(new Vector3(-0.22f, 1.18f, 1.03f), Quaternion.identity);
                origin.CameraFloorOffsetObject.transform.localPosition = Vector3.zero;
            }
            // The farm bird camera renders directly to the Game view.
            if (farmHud) fieldView.birdCamera.targetTexture = null;
            SetDesktopPilotView(false);
        }

        if (quest && farmSession)
        {
            questVictoryShade = Box("Victory shade", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), VictoryShade);
            // A head-locked world-space quad covers both eyes behind the HUD.
            questVictoryShade.sizeDelta = new Vector2(12000f, 12000f);
            questVictoryShade.gameObject.SetActive(false);
            var panelPrefab = Resources.Load<GameObject>("ArcadeUI/Panel");
            farmNotice = panelPrefab
                ? Instantiate(panelPrefab, root, false).GetComponent<RectTransform>()
                : Box("Flight session notice", root, new Vector2(0.5f, 0), new Vector2(0.5f, 0), FarmArcadeTheme.Panel);
            farmNotice.name = "Flight session notice";
            farmNotice.anchorMin = farmNotice.anchorMax = new Vector2(0.5f, 0f);
            farmNoticeBackground = farmNotice.GetComponent<UnityEngine.UI.Image>();
            farmNoticeBackground.material = stereoHudMaterial;
            questResultGroup = farmNotice.gameObject.AddComponent<CanvasGroup>();
            var reveal = Resources.Load<RuntimeAnimatorController>("ArcadeUI/ResultReveal");
            if (reveal)
            {
                questResultAnimator = farmNotice.gameObject.AddComponent<Animator>();
                questResultAnimator.runtimeAnimatorController = reveal;
                questResultAnimator.updateMode = AnimatorUpdateMode.UnscaledTime;
                questResultAnimator.enabled = false;
            }
            questReducedMotion = PlayerPrefs.GetInt("BirdStrike.ReducedMotion", 0) != 0;
            farmNotice.sizeDelta = new Vector2(480, 135);
            farmNotice.anchoredPosition = new Vector2(0, -193);
            farmNoticeText = Label("Flight session", farmNotice, "", 24, Color.white, Vector2.zero,
                Vector2.one, TextAnchor.MiddleCenter);
            var trophyObject = new GameObject("Victory trophy", typeof(RectTransform), typeof(RawImage));
            questVictoryTrophy = trophyObject.GetComponent<RawImage>();
            var trophyRect = questVictoryTrophy.rectTransform;
            trophyRect.SetParent(farmNotice, false);
            trophyRect.anchorMin = trophyRect.anchorMax = new Vector2(0.5f, 1f);
            trophyRect.anchoredPosition = new Vector2(0f, -50f);
            trophyRect.sizeDelta = new Vector2(84f, 84f);
            questVictoryTrophy.texture = victoryTrophy;
            questVictoryTrophy.material = stereoHudMaterial;
            questVictoryTrophy.raycastTarget = false;
            trophyObject.SetActive(false);
        }

        var panel = Box("Instruments", root, Vector2.zero, Vector2.one, farmHud ? FarmArcadeTheme.Panel : new Color(ink.r, ink.g, ink.b, 0.86f));
        throttleText = Label("Throttle", panel, "", farmHud ? 25 : 18, mint, new Vector2(0, 0.77f), Vector2.one);
        var track = Box("Throttle Track", panel, new Vector2(0.05f, 0.745f), new Vector2(0.95f, 0.79f), new Color(0.2f, 0.33f, 0.37f));
        throttleFill = Box("Throttle Fill", track, Vector2.zero, Vector2.up, mint);
        axisText = Label("Control Inputs", panel, "", farmHud ? 21 : 15, Color.white, new Vector2(0, 0.43f), new Vector2(1, 0.73f));
        flightText = Label("Flight Data", panel, "", farmHud ? 21 : 15, Color.white, new Vector2(0, 0.30f), new Vector2(1, 0.43f));
        statusText = Label("Status", panel, "", farmHud ? 19 : 13, Color.white, Vector2.zero, new Vector2(1, 0.30f));
        var locations = Box("World Positions", root, Vector2.zero, Vector2.right, new Color(ink.r, ink.g, ink.b, 0.86f));
        locations.offsetMin = new Vector2(0, farmHud ? -108 : -82);
        locations.offsetMax = new Vector2(0, -6);
        pilotLocations = Label("Aircraft and Bird Positions", locations, "", farmHud ? 19 : 14, Color.white, Vector2.zero, Vector2.one);
    }

    private void SetDesktopPilotView(bool active)
    {
        pilotCanvas.enabled = active;
        if (fieldView != null) fieldView.SetDesktopPilot(active);
        if (active) ShowNetworkDetails = false;
        if (birdDesktopCanvas != null) birdDesktopCanvas.enabled = !active && fieldView == null;
    }

    private void LateUpdate()
    {
        if (pilotCanvas == null) return;
        if (!quest && Input.GetKeyDown(KeyCode.F2)) SetDesktopPilotView(!pilotCanvas.enabled);
        if (quest && fieldView)
        {
            var right = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(UnityEngine.XR.XRNode.RightHand);
            bool pressed = right.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryButton, out bool a) && a;
            if (pressed && !questDebugPressed) questDebug = !questDebug;
            questDebugPressed = pressed;
            var left = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(UnityEngine.XR.XRNode.LeftHand);
            bool motion = left.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryButton, out bool x) && x;
            if (motion && !questMotionPressed)
            {
                questReducedMotion = !questReducedMotion;
                PlayerPrefs.SetInt("BirdStrike.ReducedMotion", questReducedMotion ? 1 : 0);
            }
            questMotionPressed = motion;
            axisText.enabled = pilotLocations.enabled = questDebug;
        }
        if (Time.unscaledTime < nextSample) return;
        nextSample = Time.unscaledTime + 0.05f;
        var connection = NetworkConnection.Instance;
        UpdateLocations(connection);
        if (farmNotice)
        {
            bool hasState = connection != null && connection.HasRemoteFarmState;
            var phase = hasState ? connection.RemoteFarmPhase : FarmFlightSession.Phase.Waiting;
            float remaining = hasState ? connection.RemoteFarmRemainingSeconds : -1f;
            bool showTimer = phase == FarmFlightSession.Phase.Flying && remaining >= 0f;
            bool warning = showTimer && remaining <= 10f;
            farmNotice.gameObject.SetActive(phase != FarmFlightSession.Phase.Flying || showTimer);
            farmNoticeText.color = warning ? CountdownRed : Color.white;
            farmNoticeText.rectTransform.localScale = Vector3.one * (warning && !questReducedMotion ? CountdownPulse() : 1f);
            bool defeat = phase == FarmFlightSession.Phase.BirdWon || phase == FarmFlightSession.Phase.BirdWonLanded;
            bool result = defeat || phase == FarmFlightSession.Phase.AircraftWon;
            questVictoryShade.gameObject.SetActive(result);
            if (result && !questResultVisible) PlayArcadeSound(true);
            if (questResultAnimator && result && !questReducedMotion && !questResultVisible)
            {
                questResultAnimator.enabled = true;
                questResultAnimator.Play("Reveal", 0, 0f);
            }
            else if (!result || questReducedMotion)
            {
                if (questResultAnimator) questResultAnimator.enabled = false;
                questResultGroup.alpha = 1f;
            }
            questResultVisible = result;
            questVictoryTrophy.texture = defeat ? arcadeBird : arcadePilot;
            questVictoryTrophy.color = defeat ? FarmArcadeTheme.Bird : FarmArcadeTheme.Pilot;
            questVictoryTrophy.gameObject.SetActive(result && questVictoryTrophy.texture != null);
            farmNoticeText.rectTransform.offsetMax = new Vector2(-16f, result ? -92f : 0f);
            if (result) farmNoticeText.color = defeat ? FarmArcadeTheme.Bird : FarmArcadeTheme.Pilot;
            farmNotice.sizeDelta = result ? new Vector2(640f, 225f) : new Vector2(480f, 135f);
            farmNotice.anchoredPosition = new Vector2(0f, result ? -225f : -193f);
            farmNoticeText.fontSize = showTimer ? 38 : result ? 29 : 24;
            farmNoticeBackground.color = result ? FarmArcadeTheme.Panel
                : new Color(ink.r, ink.g, ink.b, showTimer ? TimerOpacity : 0.96f);
            if (showTimer)
                farmNoticeText.text = FormatCountdown(remaining);
            else if (phase == FarmFlightSession.Phase.AircraftWon)
                farmNoticeText.text = "<size=46>PILOT WINS!</size>\nNot today, little bird. Press D2 for a new round.";
            else if (defeat)
            {
                farmNoticeText.text = phase == FarmFlightSession.Phase.BirdWon
                    ? "<size=46>BIRD WINS!</size>\nNature 1 — Technology 0."
                    : "<size=46>BIRD WINS!</size>\nPress Arduino D2 for a new round";
            }
            else if (!hasState)
                farmNoticeText.text = "Waiting for Windows host";
            else if (phase == FarmFlightSession.Phase.Recovering)
                farmNoticeText.text = "Aircraft returned to the runway. Release the button and center the throttle.";
            else if (phase == FarmFlightSession.Phase.Crashed)
            {
                float recovery = connection.RemoteFarmRecoverySeconds;
                string resume = recovery >= 0f
                    ? $"Returning to the runway in {Mathf.CeilToInt(recovery)} s" : "Waiting for runway reset";
                farmNoticeText.text = $"Aircraft crashed\n{resume}\nMatch timer paused";
            }
            else
                farmNoticeText.text = "Waiting for both players\n" +
                    ((connection.RemoteFarmReady & 1) != 0 ? "Pilot ready" : "Press the Arduino button") + "  |  " +
                    ((connection.RemoteFarmReady & 2) != 0 ? "Bird ready" : "Bird waiting");
        }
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
        if (quest || pilotCanvas == null || arcade) return;
        var oldMatrix = GUI.matrix;
        float scale = Mathf.Min(Screen.height / 900f, Screen.width / 700f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
        if (farmSession && farmSession.State == FarmFlightSession.Phase.Flying)
            DrawRoundTimer(scale);
        else if (farmSession)
        {
            if (birdHeading == null) CreateBirdStyles();
            if (farmSession.State == FarmFlightSession.Phase.BirdWon ||
                farmSession.State == FarmFlightSession.Phase.BirdWonLanded)
            {
                DrawVictoryShade(scale);
                DrawBirdVictory(scale);
                GUI.matrix = oldMatrix;
                return;
            }
            else if (farmSession.State == FarmFlightSession.Phase.AircraftWon)
            {
                DrawVictoryShade(scale);
                DrawVictoryCard(scale, false);
                GUI.matrix = oldMatrix;
                return;
            }
            else
            {
                victoryShownAt = -1f;
                DrawFarmStartup(scale);
            }
        }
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
        var card = new Rect(Screen.width / scale - 374, 18, 356, fieldView != null ? 299 : 274);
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
        var connection = NetworkConnection.Instance;
        bool questConnected = connection != null && connection.ConnectedToPeer;
        GUILayout.Label(questConnected ? "Quest: Connected" : "Quest: Disconnected", birdReading);
        if (fieldView != null)
            GUILayout.Label("Camera flight | Arms out to calibrate", birdReading);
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
    private static string FormatCountdown(float remaining)
    {
        int seconds = Mathf.CeilToInt(Mathf.Max(remaining, 0f));
        return $"{seconds / 60:00}:{seconds % 60:00}";
    }

    private static float CountdownPulse() =>
        1f + 0.22f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4f * Mathf.PI));

    private void DrawRoundTimer(float scale)
    {
        roundTimerStyle ??= new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontStyle = FontStyle.Bold
        };
        float remaining = farmSession.RemainingSeconds;
        bool warning = remaining <= 10f;
        roundTimerStyle.normal.textColor = warning ? CountdownRed : Color.white;
        roundTimerStyle.fontSize = warning ? Mathf.RoundToInt(38f * CountdownPulse()) : 38;
        var card = new Rect(Screen.width / scale * 0.5f - 72f, pilotCanvas.enabled ? 338f : 16f, 144f, 68f);
        DrawBirdCard(card, new Color(ink.r, ink.g, ink.b, TimerOpacity));
        GUI.Label(card, FormatCountdown(remaining), roundTimerStyle);
    }

    private static void DrawVictoryShade(float scale)
    {
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width / scale, Screen.height / scale),
            Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, VictoryShade, 0f, 0f);
    }

    private void DrawVictoryCard(float scale, bool birdWon)
    {
        if (victoryHeading == null)
        {
            victoryHeading = new GUIStyle(birdHeading) { fontSize = 52, alignment = TextAnchor.MiddleCenter };
            victoryHeading.normal.textColor = VictoryText;
            victoryReading = new GUIStyle(victoryHeading) { fontSize = 22, fontStyle = FontStyle.Normal };
        }

        var card = new Rect(Screen.width / scale * 0.5f - 270f, Screen.height / scale * 0.44f - 133f, 540f, 266f);
        DrawBirdCard(card, VictoryPanel);
        if (victoryTrophy)
            GUI.DrawTexture(new Rect(card.center.x - 43f, card.y + 8f, 86f, 86f), victoryTrophy, ScaleMode.ScaleToFit);
        GUI.Label(new Rect(card.x, card.y + 88f, card.width, 69f), birdWon ? "Bird wins" : "Aircraft wins", victoryHeading);
        GUI.Label(new Rect(card.x, card.y + 165f, card.width, 30f),
            birdWon ? "The bird hit the aircraft." : "Time is up. The aircraft avoided the bird.", victoryReading);
        bool readyForRestart = !birdWon || farmSession.State == FarmFlightSession.Phase.BirdWonLanded;
        GUI.Label(new Rect(card.x, card.y + 205f, card.width, 32f),
            readyForRestart ? "Press Arduino D2 for a new round." : "Wait for the aircraft to come to rest.", victoryReading);
    }

    private void DrawBirdVictory(float scale)
    {
        if (victoryShownAt < 0) victoryShownAt = Time.unscaledTime;
        float elapsed = Time.unscaledTime - victoryShownAt;
        float x = Screen.width / scale * 0.5f;
        float y = Screen.height / scale * 0.44f;
        if (Event.current.type == EventType.Repaint && elapsed < 3.5f)
        {
            var old = GUI.color;
            for (int i = 0; i < 70; i++)
            {
                float t = elapsed - (i % 7) * 0.045f;
                if (t < 0) continue;
                float angle = (i * 2.39996f) % (Mathf.PI * 2);
                float speed = 95 + 36 * (i % 9);
                GUI.color = ConfettiColors[i % ConfettiColors.Length];
                float px = x + Mathf.Cos(angle) * speed * t;
                float py = y - (135 + 0.6f * speed * Mathf.Abs(Mathf.Sin(angle))) * t + 110 * t * t;
                GUI.DrawTexture(new Rect(px, py, 5 + 2 * (i % 4), 7), Texture2D.whiteTexture);
            }
            GUI.color = old;
        }

        DrawVictoryCard(scale, true);
    }

    private void DrawFarmStartup(float scale)
    {
        bool crashed = farmSession.State != FarmFlightSession.Phase.Waiting;
        float height = crashed ? 220f : 250f;
        var rect = new Rect(Screen.width / scale * 0.5f - 220, Screen.height / scale * 0.5f - height * 0.5f, 440, height);
        DrawBirdCard(rect, new Color(1f, 0.96f, 0.90f, 0.98f));
        GUILayout.BeginArea(new Rect(rect.x + 24, rect.y + 15, rect.width - 48, rect.height - 30));
        GUILayout.Label(farmSession.ArduinoButtonStatus, birdReading);
        GUILayout.Label(crashed ? "Aircraft crashed" : "Farm flight setup", birdHeading);
        if (farmSession.State == FarmFlightSession.Phase.Recovering)
            GUILayout.Label("Release the button and center the throttle to fly again.", birdReading);
        else if (crashed)
            GUILayout.Label($"Returning to the runway in {Mathf.CeilToInt(farmSession.RecoverySecondsLeft)} s. Match timer paused.", birdReading);
        else
        {
            GUILayout.Label(farmSession.PilotReady ? "Pilot: ready" : "Pilot: press the Arduino button", birdReading);
            GUILayout.Label(farmSession.BirdReady ? "Bird: ready" : "Bird: waiting for confirmation", birdReading);
            if (!farmSession.BirdReady && GUILayout.Button("Confirm bird player", birdButton))
                farmSession.ConfirmBird();
            if (farmSession.PilotReady && farmSession.BirdReady)
                GUILayout.Label(farmSession.ThrottleCentered ? "Release the Arduino button to start." : "Return the left stick to center to start.", birdReading);
            GUILayout.Space(8);
            if (GUILayout.Button("Maintenance: Start now", birdButton))
                farmSession.StartMaintenanceRound();
        }
        GUILayout.EndArea();
    }

    private void OnDestroy()
    {
        foreach (var mat in materials) if (mat != null) Destroy(mat);
        if (Instance == this) Instance = null;
    }
}
