using BirdPose;
using UnityEngine;

public sealed class FarmArcadeUI : MonoBehaviour
{
    private enum ScreenPage { Main, SinglePlayer, Training, Settings, Effects, Match, Pause }
    private ScreenPage page, settingsBack;
    private FlightComfortUI comfort;
    private FieldOperatorView view;
    private FarmFlightSession session;
    private AirplaneController pilot;
    private Transform bird, aircraft;
    private PoseTracker tracker;
    private FlightGestureController gesture;
    private PoseDebugOverlay poseOverlay;
    private MatchStatisticsRecorder stats;
    private FarmArcadeTheme theme;
    private Texture2D birdBadge, pilotBadge;
    private bool reducedMotion;
    private BirdFlightEffects effects;
    private float resultAt = -1f;
    private FarmFlightSession.Phase lastPhase;
    public static bool DebugVisible { get; private set; }
    public static bool DesktopActive { get; private set; }

    public void Bind(FlightComfortUI hud, FieldOperatorView operatorView, FarmFlightSession round,
        AirplaneController airplane, Transform birdRoot, Transform aircraftRoot)
    {
        comfort = hud;
        view = operatorView;
        session = round;
        pilot = airplane;
        bird = birdRoot;
        aircraft = aircraftRoot;
        tracker = bird.GetComponent<PoseTracker>();
        gesture = bird.GetComponent<FlightGestureController>();
        poseOverlay = bird.GetComponent<PoseDebugOverlay>();
        if (poseOverlay) poseOverlay.visible = false;
        effects = new BirdFlightEffects();
        stats = gameObject.AddComponent<MatchStatisticsRecorder>();
        stats.Bind(session, bird, aircraft);
        DesktopActive = true;
        DebugVisible = false;
        reducedMotion = PlayerPrefs.GetInt("BirdStrike.ReducedMotion", 0) != 0;
        AudioListener.volume = PlayerPrefs.GetFloat("BirdStrike.Volume", 1f);
        birdBadge = Resources.Load<Texture2D>("ArcadeBird");
        pilotBadge = Resources.Load<Texture2D>("ArcadePilot");
    }

    private void Update()
    {
        if (!session) return;
        if (Input.GetKeyDown(KeyCode.F4)) DebugVisible = !DebugVisible;
        effects.Update(page == ScreenPage.Match && session.State == FarmFlightSession.Phase.Flying &&
            !comfort.ArcadePilotView, reducedMotion, gesture ? gesture.FlapCount : 0);
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (page == ScreenPage.Match) page = ScreenPage.Pause;
            else if (page == ScreenPage.Pause) page = ScreenPage.Match;
            else if (page == ScreenPage.Settings) page = settingsBack;
            else if (page == ScreenPage.Effects) page = ScreenPage.Settings;
            else page = ScreenPage.Main;
        }

        var phase = session.State;
        if (phase != lastPhase)
        {
            if (IsResult(phase) && !IsResult(lastPhase))
            {
                resultAt = Time.unscaledTime;
                comfort.PlayArcadeSound(true);
                page = ScreenPage.Match;
            }
            lastPhase = phase;
        }
    }

    private static bool IsResult(FarmFlightSession.Phase phase) =>
        phase == FarmFlightSession.Phase.BirdWon || phase == FarmFlightSession.Phase.BirdWonLanded ||
        phase == FarmFlightSession.Phase.AircraftWon;

    private void OnDestroy()
    {
        DesktopActive = false;
        DebugVisible = false;
    }

    private void OnGUI()
    {
        if (!session) return;
        theme ??= new FarmArcadeTheme(comfort);
        var previous = GUI.matrix;
        var viewport = new Rect(0, 0, Screen.width, Screen.height);
        // 1920 x 1080 reference, fitted to the active Game view.
        float s = Mathf.Max(0.01f, Mathf.Min(viewport.width / 1920f, viewport.height / 1080f));
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1));
        float width = viewport.width / s;
        float height = viewport.height / s;

        if (page == ScreenPage.Match)
        {
            if (IsResult(session.State)) DrawResults(width, height);
            else
            {
                if (session.State == FarmFlightSession.Phase.Flying && !comfort.ArcadePilotView)
                    effects.Draw(width, height, stats.Bird.Speed, view.birdCamera, aircraft, bird, reducedMotion, theme);
                DrawHud(width, height);
                if (session.State != FarmFlightSession.Phase.Flying) DrawSetup(width, height);
            }
        }
        else DrawMenu(width, height);

        if (DebugVisible) DrawDebug(width);
        GUI.matrix = previous;
    }

    private void DrawMenu(float width, float height)
    {
        FarmArcadeTheme.Fill(new Rect(0, 0, width, height), new Color(0.02f, 0.06f, 0.1f, 0.52f));
        float x = 62, y = (height - 880) * 0.5f;
        FarmArcadeTheme.Fill(new Rect(30, y, 620, 880), FarmArcadeTheme.Panel, 26);
        bool Row(int row, string text, bool enabled = true) =>
            theme.Action(new Rect(x, y + 275 + row * 94, 555, 76), text, FarmArcadeTheme.Bird, enabled);
        theme.Label(new Rect(x, y + 42, 555, 112),
            "BIRD <color=#F8C65B>STRIKE</color>", 74, FarmArcadeTheme.Text, true);
        theme.Label(new Rect(x + 5, y + 153, 555, 58), "FLY. CHASE. SURVIVE.", 28, FarmArcadeTheme.Muted, true);

        switch (page)
        {
            case ScreenPage.Main:
                if (Row(0, "SINGLE PLAYER   ·   Challenge the AI")) page = ScreenPage.SinglePlayer;
                if (Row(1, "MULTIPLAYER   ·   Bird vs. Pilot")) page = ScreenPage.Match;
                if (Row(2, "TRAINING   ·   Practice your flight")) page = ScreenPage.Training;
                if (Row(3, "SETTINGS")) OpenSettings(ScreenPage.Main);
                if (Row(4, "EXIT GAME")) ExitGame();
                break;
            case ScreenPage.SinglePlayer:
                Row(0, "PLAY AS BIRD   ·   AI Pilot coming soon", false);
                Row(1, "PLAY AS PILOT   ·   AI Bird coming soon", false);
                if (Row(3, "BACK")) page = ScreenPage.Main;
                break;
            case ScreenPage.Training:
                Row(0, "BIRD   ·   Flight practice coming soon", false);
                Row(1, "PILOT   ·   Flight practice coming soon", false);
                if (Row(3, "BACK")) page = ScreenPage.Main;
                break;
            case ScreenPage.Pause:
                theme.Label(new Rect(x, y + 214, 550, 35), "Online play continues while this menu is open.", 21, FarmArcadeTheme.Muted);
                if (Row(0, "RESUME")) page = ScreenPage.Match;
                if (Row(1, "SETTINGS")) OpenSettings(ScreenPage.Pause);
                if (Row(2, "MAIN MENU")) page = ScreenPage.Main;
                break;
            case ScreenPage.Settings:
                theme.Label(new Rect(x, y + 230, 500, 40), $"MASTER VOLUME   {AudioListener.volume:P0}", 24, FarmArcadeTheme.Text, true);
                float volume = GUI.HorizontalSlider(new Rect(x, y + 282, 530, 35), AudioListener.volume, 0, 1);
                if (volume != AudioListener.volume)
                {
                    AudioListener.volume = volume;
                    PlayerPrefs.SetFloat("BirdStrike.Volume", volume);
                }
                if (Row(1, $"DEBUG MODE   {(DebugVisible ? "ON" : "OFF")}   ·   F4")) DebugVisible = !DebugVisible;
                if (Row(2, $"REDUCED MOTION   {(reducedMotion ? "ON" : "OFF")}"))
                {
                    reducedMotion = !reducedMotion;
                    PlayerPrefs.SetInt("BirdStrike.ReducedMotion", reducedMotion ? 1 : 0);
                }
                if (comfort.HasArcadeSounds)
                {
                    float sfxVolume = PlayerPrefs.GetFloat("BirdStrike.SfxVolume", 1f);
                    theme.Label(new Rect(x, y + 746, 500, 25), $"SOUND EFFECTS   {sfxVolume:P0}", 20, FarmArcadeTheme.Text);
                    float adjusted = GUI.HorizontalSlider(new Rect(x, y + 778, 530, 18), sfxVolume, 0, 1);
                    if (adjusted != sfxVolume) PlayerPrefs.SetFloat("BirdStrike.SfxVolume", adjusted);
                }
                if (Row(3, "FLIGHT EFFECTS")) page = ScreenPage.Effects;
                if (Row(4, "BACK")) page = settingsBack;
                break;
            case ScreenPage.Effects:
                if (Row(0, $"SPEED LINES   {(effects.SpeedLines ? "ON" : "OFF")}"))
                    effects.SpeedLines = ToggleEffect("BirdStrike.SpeedLines", effects.SpeedLines);
                if (Row(1, $"FEATHERS   {(effects.Feathers ? "ON" : "OFF")}"))
                    effects.Feathers = ToggleEffect("BirdStrike.Feathers", effects.Feathers);
                if (Row(2, $"TARGET FRAME   {(effects.Target ? "ON" : "OFF")}"))
                    effects.Target = ToggleEffect("BirdStrike.Target", effects.Target);
                if (Row(4, "BACK")) page = ScreenPage.Settings;
                break;
        }
    }

    private static bool ToggleEffect(string key, bool current)
    {
        PlayerPrefs.SetInt(key, current ? 0 : 1);
        PlayerPrefs.Save();
        return !current;
    }

    private void OpenSettings(ScreenPage previous)
    {
        settingsBack = previous;
        page = ScreenPage.Settings;
    }

    private static void ExitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void DrawHud(float width, float height)
    {
        bool pilotView = comfort.ArcadePilotView;
        var accent = pilotView ? FarmArcadeTheme.Pilot : FarmArcadeTheme.Bird;
        float speed = pilotView ? pilot.FlightTelemetry.y : stats.Bird.Speed;
        float altitude = pilotView ? aircraft.position.y : bird.position.y;
        theme.Stat(new Rect(28, 28, 232, 105), pilotView ? "PILOT / SURVIVOR" : "BIRD / HUNTER",
            speed.ToString("0.0"), "m/s", accent);
        theme.Stat(new Rect(width - 258, height - 134, 230, 106), "ALTITUDE", altitude.ToString("0.0"), "m", accent);

        float left = session.RemainingSeconds;
        bool urgent = left <= 10f && session.State == FarmFlightSession.Phase.Flying;
        var timer = new Rect(width * 0.5f - 110, 26, 220, 104);
        FarmArcadeTheme.Fill(timer, FarmArcadeTheme.Panel, 12);
        theme.Label(new Rect(timer.x, 36, timer.width, 24), "TIME LEFT", 18, FarmArcadeTheme.Muted, true, TextAnchor.MiddleCenter);
        int size = urgent && !reducedMotion ? 47 + Mathf.RoundToInt(6 * Mathf.Sin(Time.unscaledTime * 12f)) : 47;
        theme.Label(new Rect(timer.x, 59, timer.width, 62), Clock(left), size,
            urgent ? FarmArcadeTheme.Warning : FarmArcadeTheme.Text, true, TextAnchor.MiddleCenter);

        if (theme.Action(new Rect(width - 191, 28, 163, 54), "PAUSE", accent)) page = ScreenPage.Pause;
        if (theme.Action(new Rect(width - 191, 90, 163, 50), "VIEW  F2", accent)) comfort.ToggleArcadeView();
        if (pilotView)
        {
            FarmArcadeTheme.Fill(new Rect(28, height - 133, 310, 105), FarmArcadeTheme.Panel, 12);
            theme.Label(new Rect(42, height - 122, 278, 37), $"THROTTLE   {pilot.AppliedThrottle:P0}", 24, accent, true);
            FarmArcadeTheme.Fill(new Rect(42, height - 76, 280, 12), new Color32(45, 66, 82, 255), 4);
            FarmArcadeTheme.Fill(new Rect(42, height - 76, 280 * Mathf.Clamp01(pilot.AppliedThrottle), 12), accent, 4);
            bool rc = pilot.arduinoInput && pilot.arduinoInput.IsConnected;
            theme.Label(new Rect(42, height - 59, 285, 23), rc ? "ARDUINO CONNECTED   ·   F3 FPV" : "ARDUINO DISCONNECTED",
                15, rc ? FarmArcadeTheme.Tracking : FarmArcadeTheme.Warning);
        }
        else
        {
            if (poseOverlay)
            {
                var preview = new Rect(28, 148, 232, 169);
                FarmArcadeTheme.Fill(preview, FarmArcadeTheme.Panel, 12);
                theme.Label(new Rect(preview.x + 12, preview.y + 4, 208, 26), "POSE PREVIEW", 16,
                    FarmArcadeTheme.Muted, true);
                poseOverlay.DrawSkeleton(new Rect(preview.x + 10, preview.y + 34, 212, 122));
            }
            FarmArcadeTheme.Fill(new Rect(28, height - 110, 345, 82), FarmArcadeTheme.Panel, 12);
            bool tracked = tracker && tracker.PersonPresent;
            theme.Label(new Rect(44, height - 103, 315, 30), tracked ? "POSE TRACKING ACTIVE" : "TRACKING LOST",
                22, tracked ? FarmArcadeTheme.Tracking : FarmArcadeTheme.Warning, true);
            if (theme.Action(new Rect(43, height - 70, 300, 36), "CALIBRATE   ·   Arms out", accent, gesture != null))
                gesture.StartCalibration();
        }
    }

    private void DrawSetup(float width, float height)
    {
        var card = new Rect(width / 2 - 355, height / 2 - 209, 710, 418);
        FarmArcadeTheme.Fill(card, FarmArcadeTheme.Panel, 24);
        float x = card.x + 32, y = card.y + 25;
        bool waiting = session.State == FarmFlightSession.Phase.Waiting;
        theme.Label(new Rect(x, y, 645, 70), waiting ? "READY TO FLY?" : "AIRCRAFT CRASHED",
            45, FarmArcadeTheme.Text, true);
        if (!waiting)
        {
            theme.Label(new Rect(x, y + 92, 645, 60),
                $"Returning to the runway in {Mathf.CeilToInt(session.RecoverySecondsLeft)} s", 28, FarmArcadeTheme.Text);
            theme.Label(new Rect(x, y + 155, 645, 45), "MATCH TIMER PAUSED", 24, FarmArcadeTheme.Warning, true);
            return;
        }
        theme.Label(new Rect(x, y + 84, 645, 36), session.PilotReady ? "PILOT READY" : "PILOT   ·   Press Arduino D2",
            26, FarmArcadeTheme.Pilot, true);
        theme.Label(new Rect(x, y + 126, 645, 38), gesture && !string.IsNullOrEmpty(gesture.CalibrationMessage)
            ? gesture.CalibrationMessage : "BIRD   ·   Stand in view with both arms out", 22, FarmArcadeTheme.Bird);
        if (theme.Action(new Rect(x, y + 180, 645, 62), session.BirdReady ? "BIRD READY" : "CONFIRM BIRD PLAYER",
            FarmArcadeTheme.Bird, !session.BirdReady)) session.ConfirmBird();
        if (theme.Action(new Rect(x, y + 249, 645, 54), "MAINTENANCE   ·   Start now", FarmArcadeTheme.Muted))
            session.StartMaintenanceRound();
        bool paired = NetworkConnection.Instance && NetworkConnection.Instance.ConnectedToPeer;
        if (theme.Action(new Rect(x, y + 313, 300, 49), paired ? "QUEST CONNECTED" : "NETWORK SETTINGS", FarmArcadeTheme.Pilot))
            comfort.ToggleArcadeNetwork();
        if (session.PilotReady && session.BirdReady)
            theme.Label(new Rect(x + 313, y + 313, 330, 44), "Release D2 · center throttle", 19, FarmArcadeTheme.Text);
    }

    private void DrawResults(float width, float height)
    {
        bool birdWon = session.State != FarmFlightSession.Phase.AircraftWon;
        var accent = birdWon ? FarmArcadeTheme.Bird : FarmArcadeTheme.Pilot;
        float t = reducedMotion || resultAt < 0 ? 3f : Time.unscaledTime - resultAt;
        FarmArcadeTheme.Fill(new Rect(0, 0, width, height), new Color(0.01f, 0.03f, 0.06f, 0.78f * Mathf.Clamp01(t / 0.3f)));
        var card = new Rect(width / 2 - 485, height / 2 - 335, 970, 670);
        FarmArcadeTheme.Fill(card, FarmArcadeTheme.Panel, 24);
        if (t >= 0.3f)
        {
            var badge = birdWon ? birdBadge : pilotBadge;
            float glow = reducedMotion ? 0.17f : 0.12f + 0.06f * Mathf.Sin(t * 4);
            FarmArcadeTheme.Fill(new Rect(card.center.x - 103, card.y + 30, 206, 206),
                new Color(accent.r, accent.g, accent.b, glow), 103);
            var pivot = new Vector2(card.center.x, card.y + 133);
            if (birdWon)
            {
                var matrix = GUI.matrix;
                for (int ray = 0; ray < 12; ray++)
                {
                    GUIUtility.RotateAroundPivot(ray * 30f, pivot);
                    FarmArcadeTheme.Fill(new Rect(pivot.x - 2f, pivot.y - 111f, 4f, 19f),
                        new Color(accent.r, accent.g, accent.b, 0.42f), 2f);
                    GUI.matrix = matrix;
                }
            }
            else
            {
                float scanY = reducedMotion ? pivot.y : pivot.y - 66f + Mathf.PingPong(t * 75f, 132f);
                FarmArcadeTheme.Fill(new Rect(pivot.x - 96f, scanY, 192f, 2f),
                    new Color(accent.r, accent.g, accent.b, 0.65f));
            }
            if (badge)
            {
                var old = GUI.color;
                GUI.color = accent;
                GUI.DrawTexture(new Rect(card.center.x - 85, card.y + 48, 170, 170), badge, ScaleMode.ScaleToFit);
                GUI.color = old;
            }
            theme.Label(new Rect(card.x, card.y + 235, card.width, 88),
                birdWon ? "BIRD WINS!" : "PILOT WINS!", 82, accent, true, TextAnchor.MiddleCenter);
            theme.Label(new Rect(card.x, card.y + 326, card.width, 45),
                birdWon ? "Nature 1 — Technology 0." : "Not today, little bird.", 28, FarmArcadeTheme.Text, false, TextAnchor.MiddleCenter);
        }
        if (t >= 0.8f)
        {
            var winner = birdWon ? stats.Bird : stats.Pilot;
            theme.Stat(new Rect(card.x + 48, card.y + 403, 276, 106),
                birdWon ? "CAPTURE TIME" : "SURVIVAL TIME", Clock(stats.Elapsed), "match time", accent);
            theme.Stat(new Rect(card.x + 347, card.y + 403, 276, 106), "TOP SPEED", winner.TopSpeed.ToString("0.0"), "m/s", accent);
            theme.Stat(new Rect(card.x + 646, card.y + 403, 276, 106), "DISTANCE FLOWN", winner.Distance.ToString("0"), "m", accent);
        }
        if (t >= 1.2f)
        {
            bool canReplay = session.State != FarmFlightSession.Phase.BirdWon;
            if (theme.Action(new Rect(card.x + 48, card.y + 552, 420, 69), canReplay ? "PLAY AGAIN" : "WAITING FOR AIRCRAFT TO STOP", accent, canReplay))
                session.RestartCompletedRound();
            if (theme.Action(new Rect(card.x + 501, card.y + 552, 420, 69), "MAIN MENU", accent))
                page = ScreenPage.Main;
        }
    }

    private void DrawDebug(float width)
    {
        var rc = pilot.arduinoInput;
        var connection = NetworkConnection.Instance;
        var raw = rc ? rc.Raw : default;
        var receiver = bird.GetComponent<PoseReceiver>();
        var panel = new Rect(width - 535, 157, 507, 390);
        FarmArcadeTheme.Fill(panel, FarmArcadeTheme.Panel, 12);
        string[] rows =
        {
            $"DEBUG   ·   F4     {1f / Mathf.Max(Time.unscaledDeltaTime, 0.001f):0} FPS",
            receiver && receiver.IsConnected ? $"YOLO connected   ·   {tracker.PacketRate:0} pkt/s" : "YOLO disconnected",
            tracker && tracker.PersonPresent ? $"Tracking quality   {tracker.TrackingQuality:P0}" : "Pose tracking unavailable",
            $"Forearm angle   L {ForearmAngle(Kp.LElbow, Kp.LWrist)}   R {ForearmAngle(Kp.RElbow, Kp.RWrist)}",
            $"Arduino   {session.ArduinoButtonStatus}",
            rc && rc.IsConnected ? $"LX {raw.LX}  LY {raw.LY}  RX {raw.RX}  RY {raw.RY}" : "Raw joystick   —",
            $"Network   {(connection ? connection.Status : "unavailable")}",
            $"Bird   {bird.position:F1}  /  {bird.eulerAngles:F0}   {stats.Bird.Speed:0.0} m/s",
            $"Pilot   {aircraft.position:F1}  /  {aircraft.eulerAngles:F0}   {pilot.FlightTelemetry.y:0.0} m/s"
        };
        for (int i = 0; i < rows.Length; i++)
            theme.Label(new Rect(panel.x + 14, panel.y + 12 + i * 39, panel.width - 28, 33),
                rows[i], 18, i == 0 ? FarmArcadeTheme.Bird : FarmArcadeTheme.Text, i == 0);
    }

    private string ForearmAngle(int elbow, int wrist)
    {
        if (!tracker || !tracker.PersonPresent || !tracker.Joints[elbow].Valid || !tracker.Joints[wrist].Valid)
            return "—";
        Vector2 offset = tracker.Joints[wrist].pos - tracker.Joints[elbow].pos;
        return $"{Mathf.Atan2(offset.y, offset.x) * Mathf.Rad2Deg:0}°";
    }

    private static string Clock(float remaining)
    {
        int seconds = Mathf.CeilToInt(Mathf.Max(0, remaining));
        return $"{seconds / 60:00}:{seconds % 60:00}";
    }
}
