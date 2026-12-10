using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace BirdPose
{
    /// <summary>
    /// Body pose -> flight input.
    ///   Bank       -1..+1   lean left / right        (shoulder-line roll + torso lean + head offset)
    ///   Pitch      -1..+1   +1 = dive, -1 = pull up  (head drops / torso foreshortens when you lean forward)
    ///   WingSpread  0..1    arms stretched out sideways => glide
    ///   Dash        0..1    spinning forearms like a propeller
    ///   OnFlap(strength)    a big downward arm stroke
    /// All distances are divided by the shoulder width, so it works at any distance from the camera.
    /// Joints that are off-screen / lost are handled by PoseTracker (hold / reconstruct), and the
    /// detectors here simply ignore joints that are not freshly measured.
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public class FlightGestureController : MonoBehaviour
    {
        public PoseTracker tracker;

        [Header("Lean (turn)")]
        [Tooltip("Lean angle (degrees) that equals full bank.")]
        public float maxBankDeg = 18f;
        [Range(0f, 0.5f)] public float bankDeadzone = 0.08f;
        [Tooltip("Head sideways offset (in shoulder widths) -> degrees of lean.")]
        public float headDegPerShoulderWidth = 35f;

        [Header("Dive / pull up (lean forward / back)")]
        [Tooltip("Fraction by which head-height / torso shrinks for a full dive.")]
        public float pitchRange = 0.35f;
        [Range(0f, 0.5f)] public float pitchDeadzone = 0.15f;

        [Header("Flap")]
        [Tooltip("Minimum hand travel (shoulder widths) for a flap.")]
        public float flapAmplitude = 0.8f;
        [Tooltip("Minimum downward hand speed (shoulder widths / second).")]
        public float flapMinSpeed = 1.5f;
        [Tooltip("Hand must rise this much before the next flap can count.")]
        public float flapRearm = 0.4f;
        public float flapPeakDecay = 1.5f;
        public float flapCooldown = 0.22f;

        [Header("Propeller dash")]
        public float dashWindow = 0.6f;
        public float dashStartDeg = 180f;
        public float dashFullDeg = 400f;

        [Header("Smoothing")]
        public float smoothing = 10f;

        [Header("Calibration")]
        [Tooltip("Calibrate automatically (standing relaxed, arms out) the first time a person is seen.")]
        public bool autoCalibrate = true;
        public float calibrateCountdown = 3f;
        public float calibrateSampleTime = 1.2f;

        [Header("Debug")]
        [Tooltip("When nobody is in front of the camera: A/D = bank, W/S = pitch, Space = flap, Left Shift = wings open.")]
        public bool keyboardFallback = true;

        // ---- outputs ---------------------------------------------------------------------------
        public float Bank { get; private set; }
        public float Pitch { get; private set; }
        public float WingSpread { get; private set; } = 0.5f;
        public float Dash { get; private set; }
        public int FlapCount { get; private set; }
        public float LastFlapStrength { get; private set; }
        public bool Calibrated { get; private set; }
        public bool Calibrating => calibrating;
        public string CalibrationMessage { get; private set; } = "";
        public event Action<float> OnFlap;

        // ---- internals -------------------------------------------------------------------------
        float tBank, tPitch, tSpread = 0.5f, tDash;
        float lastFlapTime = -10f;

        readonly StrokeDetector[] strokes = { new StrokeDetector(), new StrokeDetector() };
        readonly SpinTracker[] spins = { new SpinTracker(), new SpinTracker() };

        struct Metrics
        {
            public bool hasShoulders, hasRoll, hasTorso, hasNose, hasArmL, hasArmR;
            public float S, rollDeg, torsoDeg, torsoLen, headX, noseH, armL, armR;
        }

        // Neutral reference captured during calibration.
        struct Baseline
        {
            public bool hasRoll, hasTorso, hasNose;
            public float rollDeg, torsoDeg, torsoLen, headX, noseH, armL, armR;
        }

        Baseline baseline = new Baseline { armL = 1.5f, armR = 1.5f };

        bool calibrating, sampling;
        Accum acc = new Accum();

        sealed class Accum
        {
            public int shoulderFrames, roll, torso, nose, armL, armR;
            public float rollSum, torsoDegSum, torsoLenSum, headXSum, noseHSum, armLSum, armRSum;

            public void Add(Metrics m)
            {
                if (m.hasShoulders) shoulderFrames++;
                if (m.hasRoll) { roll++; rollSum += m.rollDeg; }
                if (m.hasTorso) { torso++; torsoDegSum += m.torsoDeg; torsoLenSum += m.torsoLen; }
                if (m.hasNose) { nose++; headXSum += m.headX; noseHSum += m.noseH; }
                if (m.hasArmL) { armL++; armLSum += m.armL; }
                if (m.hasArmR) { armR++; armRSum += m.armR; }
            }
        }

        // ------------------------------------------------------------------------------------------
        void Awake()
        {
            if (tracker == null) tracker = FindFirstObjectByType<PoseTracker>();
        }

        void OnEnable()
        {
            if (tracker != null) tracker.Updated += OnTrackerUpdated;
        }

        void OnDisable()
        {
            if (tracker != null) tracker.Updated -= OnTrackerUpdated;
        }

        void Update()
        {
            if (tracker == null) return;

            if (!tracker.PersonPresent)
            {
                SetNeutral();
                ResetDetectors();
                if (keyboardFallback) ApplyKeyboard();
            }

            float k = 1f - Mathf.Exp(-smoothing * Time.unscaledDeltaTime);
            Bank = Mathf.Lerp(Bank, tBank, k);
            Pitch = Mathf.Lerp(Pitch, tPitch, k);
            WingSpread = Mathf.Lerp(WingSpread, tSpread, k);
            Dash = Mathf.Lerp(Dash, tDash, k);
        }

        void SetNeutral()
        {
            tBank = 0f;
            tPitch = 0f;
            tSpread = 0.5f;
            tDash = 0f;
        }

        void ResetDetectors()
        {
            for (int i = 0; i < 2; i++)
            {
                strokes[i].Invalidate();
                spins[i].Invalidate();
            }
        }

        void ApplyKeyboard()
        {
            tBank = DebugKeys.Horizontal();
            tPitch = DebugKeys.Vertical();
            tSpread = DebugKeys.WingsOpen() ? 1f : 0.5f;
            if (DebugKeys.FlapPressed()) RaiseFlap(0.8f);
        }

        // ------------------------------------------------------------------------------------------
        // Called for every new pose packet (~30 Hz).
        // ------------------------------------------------------------------------------------------
        void OnTrackerUpdated(float dt)
        {
            if (!tracker.PersonPresent) return;

            Joint[] J = tracker.Joints;
            Metrics m = Measure(J);

            if (sampling) acc.Add(m);
            if (autoCalibrate && !Calibrated && !calibrating && m.hasShoulders && tracker.TrackingQuality >= 0.5f)
                StartCoroutine(CalibrateRoutine(0f));

            if (!m.hasShoulders)
            {
                // Can't see the shoulders at all: glide straight and level.
                tBank = 0f;
                tPitch = 0f;
                tSpread = 0.4f;
                tDash = 0f;
                ResetDetectors();
                return;
            }

            float S = m.S;

            // ---- bank ------------------------------------------------------------------------------
            float bs = 0f, bw = 0f;
            if (m.hasRoll)
            {
                bs += (m.rollDeg - (baseline.hasRoll ? baseline.rollDeg : 0f)) * 1.0f;
                bw += 1.0f;
            }
            if (m.hasTorso)
            {
                bs += (m.torsoDeg - (baseline.hasTorso ? baseline.torsoDeg : 0f)) * 1.2f;
                bw += 1.2f;
            }
            if (m.hasNose)
            {
                bs += (m.headX - (baseline.hasNose ? baseline.headX : 0f)) * headDegPerShoulderWidth * 0.6f;
                bw += 0.6f;
            }
            float bankDeg = bw > 0f ? bs / bw : 0f;
            tBank = Dead(Mathf.Clamp(bankDeg / maxBankDeg, -1f, 1f), bankDeadzone);

            // ---- pitch (needs a calibrated baseline) ---------------------------------------------
            float cosB = Mathf.Cos(Mathf.Clamp(bankDeg, -35f, 35f) * Mathf.Deg2Rad);
            float ps = 0f, pw = 0f;
            if (Calibrated && m.hasNose && baseline.hasNose && baseline.noseH > 0.15f)
            {
                float nh = m.noseH / cosB;
                ps += (baseline.noseH - nh) / baseline.noseH;
                pw += 1f;
            }
            if (Calibrated && m.hasTorso && baseline.hasTorso && baseline.torsoLen > 0.3f)
            {
                float tl = m.torsoLen / cosB;
                ps += (baseline.torsoLen - tl) / baseline.torsoLen * 1.2f;
                pw += 1.2f;
            }
            float pitchRaw = pw > 0f ? ps / pw / Mathf.Max(pitchRange, 0.05f) : 0f;
            tPitch = Dead(Mathf.Clamp(pitchRaw, -1f, 1f), pitchDeadzone);

            // ---- wing spread (arms stretched sideways) -----------------------------------------
            float ext = 0f;
            int n = 0;
            if (J[Kp.LWrist].Valid && J[Kp.LShoulder].Valid)
            {
                float e = (J[Kp.LShoulder].pos.x - J[Kp.LWrist].pos.x) / (S * baseline.armL);
                ext += Mathf.Clamp01(e);
                n++;
            }
            if (J[Kp.RWrist].Valid && J[Kp.RShoulder].Valid)
            {
                float e = (J[Kp.RWrist].pos.x - J[Kp.RShoulder].pos.x) / (S * baseline.armR);
                ext += Mathf.Clamp01(e);
                n++;
            }
            tSpread = n > 0 ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.85f, ext / n)) : 0.4f;

            // ---- flap: downward stroke of either hand --------------------------------------------
            bool stroke = false;
            float strength = 0f;
            for (int side = 0; side < 2; side++)
            {
                int sh = side == 0 ? Kp.LShoulder : Kp.RShoulder;
                int other = side == 0 ? Kp.RShoulder : Kp.LShoulder;
                int wr = side == 0 ? Kp.LWrist : Kp.RWrist;

                int useSh = J[sh].Valid ? sh : (J[other].Valid ? other : -1);
                if (!J[wr].Fresh || useSh < 0)
                {
                    strokes[side].Invalidate();   // wrist lost / reconstructed: never fake a flap
                    continue;
                }

                float h = (J[useSh].pos.y - J[wr].pos.y) / S;     // + = hand above shoulder
                if (strokes[side].Step(h, dt, flapAmplitude, flapMinSpeed, flapPeakDecay, flapRearm, out float s))
                {
                    stroke = true;
                    strength = Mathf.Max(strength, s);
                }
            }
            if (stroke) RaiseFlap(strength);

            // ---- dash: forearm keeps rotating in one direction ------------------------------------------
            float maxNet = 0f;
            for (int side = 0; side < 2; side++)
            {
                int el = side == 0 ? Kp.LElbow : Kp.RElbow;
                int wr = side == 0 ? Kp.LWrist : Kp.RWrist;
                if (!J[el].Fresh || !J[wr].Fresh)
                {
                    spins[side].Invalidate();
                    continue;
                }
                float net = spins[side].Step(J[el].pos, J[wr].pos, Time.unscaledTime, dashWindow);
                maxNet = Mathf.Max(maxNet, Mathf.Abs(net));
            }
            tDash = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(dashStartDeg, dashFullDeg, maxNet));
        }

        void RaiseFlap(float strength)
        {
            if (Time.unscaledTime - lastFlapTime < flapCooldown) return;
            lastFlapTime = Time.unscaledTime;
            FlapCount++;
            LastFlapStrength = strength;
            OnFlap?.Invoke(strength);
        }

        static float Dead(float x, float dz)
        {
            float a = Mathf.Abs(x);
            if (a <= dz) return 0f;
            return Mathf.Sign(x) * (a - dz) / (1f - dz);
        }

        // ------------------------------------------------------------------------------------------
        Metrics Measure(Joint[] J)
        {
            var m = new Metrics();
            if (!J[Kp.LShoulder].Valid || !J[Kp.RShoulder].Valid || !tracker.ShoulderWidthKnown) return m;

            m.hasShoulders = true;
            float S = tracker.ShoulderWidth;
            m.S = S;

            Vector2 ls = J[Kp.LShoulder].pos, rs = J[Kp.RShoulder].pos;
            Vector2 c = (ls + rs) * 0.5f;
            bool shFresh = J[Kp.LShoulder].Fresh && J[Kp.RShoulder].Fresh;

            if (shFresh)
            {
                Vector2 d = rs - ls;                               // right shoulder lower (y bigger) => lean right (+)
                m.rollDeg = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
                m.hasRoll = true;

                if (J[Kp.LHip].Fresh && J[Kp.RHip].Fresh)
                {
                    Vector2 hip = (J[Kp.LHip].pos + J[Kp.RHip].pos) * 0.5f;
                    float len = hip.y - c.y;
                    if (len > 0.3f * S)
                    {
                        m.torsoDeg = Mathf.Atan2(c.x - hip.x, len) * Mathf.Rad2Deg;
                        m.torsoLen = len / S;
                        m.hasTorso = true;
                    }
                }
            }

            if (J[Kp.Nose].Fresh)
            {
                m.headX = (J[Kp.Nose].pos.x - c.x) / S;
                m.noseH = (c.y - J[Kp.Nose].pos.y) / S;
                m.hasNose = true;
            }

            if (J[Kp.LShoulder].Fresh && J[Kp.LWrist].Fresh)
            {
                m.armL = Vector2.Distance(J[Kp.LShoulder].pos, J[Kp.LWrist].pos) / S;
                m.hasArmL = true;
            }
            if (J[Kp.RShoulder].Fresh && J[Kp.RWrist].Fresh)
            {
                m.armR = Vector2.Distance(J[Kp.RShoulder].pos, J[Kp.RWrist].pos) / S;
                m.hasArmR = true;
            }
            return m;
        }

        // ------------------------------------------------------------------------------------------
        // Calibration: stand upright with your arms stretched out (T-pose) and hold still.
        // ------------------------------------------------------------------------------------------
        public void StartCalibration()
        {
            if (calibrating) return;
            StartCoroutine(CalibrateRoutine(calibrateCountdown));
        }

        public void ResetCalibration()
        {
            baseline = new Baseline { armL = 1.5f, armR = 1.5f };
            Calibrated = false;
            CalibrationMessage = "";
        }

        IEnumerator CalibrateRoutine(float countdown)
        {
            calibrating = true;

            float t = countdown;
            while (t > 0f)
            {
                CalibrationMessage = "Stand upright, arms out like wings... " + Mathf.CeilToInt(t);
                t -= Time.unscaledDeltaTime;
                yield return null;
            }

            CalibrationMessage = "Hold still...";
            acc = new Accum();
            sampling = true;
            yield return new WaitForSecondsRealtime(calibrateSampleTime);
            sampling = false;

            if (acc.shoulderFrames >= 5)
            {
                var b = new Baseline { armL = 1.5f, armR = 1.5f };
                if (acc.roll >= 5) { b.hasRoll = true; b.rollDeg = acc.rollSum / acc.roll; }
                if (acc.torso >= 5)
                {
                    b.hasTorso = true;
                    b.torsoDeg = acc.torsoDegSum / acc.torso;
                    b.torsoLen = acc.torsoLenSum / acc.torso;
                }
                if (acc.nose >= 5)
                {
                    b.hasNose = true;
                    b.headX = acc.headXSum / acc.nose;
                    b.noseH = acc.noseHSum / acc.nose;
                }
                if (acc.armL >= 5) b.armL = Mathf.Clamp(acc.armLSum / acc.armL, 1.0f, 2.2f);
                if (acc.armR >= 5) b.armR = Mathf.Clamp(acc.armRSum / acc.armR, 1.0f, 2.2f);

                baseline = b;
                Calibrated = true;
                CalibrationMessage = "Calibrated";
            }
            else
            {
                CalibrationMessage = "Calibration failed: can't see both shoulders. Step back a little.";
            }

            calibrating = false;
        }

        // ------------------------------------------------------------------------------------------
        /// <summary>Detects one big downward stroke of a hand (hand height relative to its shoulder).</summary>
        sealed class StrokeDetector
        {
            bool has, armed;
            float hi, lo, prev;

            public void Invalidate()
            {
                has = false;
            }

            public bool Step(float h, float dt, float amp, float vMin, float decay, float rearm, out float strength)
            {
                strength = 0f;
                if (!has)
                {
                    has = true;
                    armed = true;
                    hi = lo = prev = h;
                    return false;
                }

                float v = (prev - h) / Mathf.Max(dt, 1e-3f);   // + while the hand moves down
                prev = h;

                if (!armed)
                {
                    lo = Mathf.Min(lo, h);
                    if (h - lo >= rearm)
                    {
                        armed = true;
                        hi = h;
                    }
                    return false;
                }

                hi = Mathf.Max(h, hi - decay * dt);
                float drop = hi - h;
                if (drop >= amp && v >= vMin)
                {
                    strength = Mathf.Clamp01(drop / (amp * 2.2f));
                    armed = false;
                    lo = h;
                    return true;
                }
                return false;
            }
        }

        /// <summary>Net rotation (degrees) of the forearm (elbow -> wrist) over a short window.
        /// Flapping swings back and forth (small net), a propeller keeps turning (large net).</summary>
        sealed class SpinTracker
        {
            struct Sample { public float t, a; }

            readonly List<Sample> buf = new List<Sample>();
            bool has;
            float prevAngle, unwrapped;

            public void Invalidate()
            {
                has = false;
                buf.Clear();
            }

            public float Step(Vector2 elbow, Vector2 wrist, float now, float window)
            {
                Vector2 d = wrist - elbow;
                if (d.sqrMagnitude < 1e-6f) return 0f;

                float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
                if (!has)
                {
                    has = true;
                    prevAngle = ang;
                    unwrapped = 0f;
                }
                else
                {
                    unwrapped += Mathf.DeltaAngle(prevAngle, ang);
                    prevAngle = ang;
                }

                buf.Add(new Sample { t = now, a = unwrapped });
                while (buf.Count > 1 && now - buf[0].t > window) buf.RemoveAt(0);
                return buf[buf.Count - 1].a - buf[0].a;
            }
        }
    }

    /// <summary>Keyboard fallback that works with the old and the new Input System.</summary>
    static class DebugKeys
    {
        public static float Horizontal()
        {
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            if (k == null) return 0f;
            return (k.dKey.isPressed ? 1f : 0f) - (k.aKey.isPressed ? 1f : 0f);
#elif ENABLE_LEGACY_INPUT_MANAGER
            return (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f);
#else
            return 0f;
#endif
        }

        public static float Vertical()   // +1 = dive (S), -1 = pull up (W)
        {
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            if (k == null) return 0f;
            return (k.sKey.isPressed ? 1f : 0f) - (k.wKey.isPressed ? 1f : 0f);
#elif ENABLE_LEGACY_INPUT_MANAGER
            return (Input.GetKey(KeyCode.S) ? 1f : 0f) - (Input.GetKey(KeyCode.W) ? 1f : 0f);
#else
            return 0f;
#endif
        }

        public static bool WingsOpen()
        {
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            return k != null && k.leftShiftKey.isPressed;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKey(KeyCode.LeftShift);
#else
            return false;
#endif
        }

        public static bool FlapPressed()
        {
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            return k != null && k.spaceKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.Space);
#else
            return false;
#endif
        }
    }
}
