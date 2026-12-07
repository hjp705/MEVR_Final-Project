using System;
using UnityEngine;

namespace BirdPose
{
    /// <summary>COCO-17 keypoint indices.</summary>
    public static class Kp
    {
        public const int Nose = 0, LEye = 1, REye = 2, LEar = 3, REar = 4,
            LShoulder = 5, RShoulder = 6, LElbow = 7, RElbow = 8,
            LWrist = 9, RWrist = 10, LHip = 11, RHip = 12,
            LKnee = 13, RKnee = 14, LAnkle = 15, RAnkle = 16;

        public const int Count = 17;

        public static readonly int[,] Bones =
        {
            {5, 6}, {5, 7}, {7, 9}, {6, 8}, {8, 10}, {5, 11}, {6, 12}, {11, 12},
            {11, 13}, {13, 15}, {12, 14}, {14, 16}, {0, 1}, {0, 2}, {1, 3}, {2, 4}
        };
    }

    public enum JointState
    {
        Lost,           // nothing usable
        Held,           // not seen for a moment: last known position
        Reconstructed,  // not seen: rebuilt from a visible neighbour + the last known bone vector
        Extrapolated,   // YOLO put it outside the picture with some confidence: used as a (weak) measurement
        Measured        // seen normally
    }

    public struct Joint
    {
        /// <summary>Unit-height space: y = 0 (top) .. 1 (bottom), x = 0 (screen left, MIRRORED) .. aspect. May be outside.</summary>
        public Vector2 pos;
        public float conf;
        public JointState state;
        public float age;               // seconds since the last real measurement

        public bool Valid => state != JointState.Lost;
        public bool Fresh => state == JointState.Measured || state == JointState.Extrapolated;
    }

    /// <summary>
    /// Turns raw (noisy, sometimes missing) YOLO keypoints into a stable skeleton:
    ///  - rejects low-confidence points
    ///  - out-of-frame points: optionally accepted as weak "Extrapolated" measurements
    ///  - lost points: Held for a short time, then Reconstructed from a visible neighbour, then Lost
    ///  - One Euro smoothing
    /// Everything is expressed in a mirrored, unit-height space so screen-left == person's left.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class PoseTracker : MonoBehaviour
    {
        [Header("Source")]
        public PoseReceiver receiver;
        [Tooltip("Mirror the image so it behaves like a mirror (recommended).")]
        public bool mirror = true;

        [Header("Joint acceptance")]
        [Range(0f, 1f)] public float confMin = 0.40f;
        [Tooltip("Normalised tolerance around the picture edge still counted as 'inside'.")]
        public float frameMargin = 0.02f;
        [Tooltip("Accept joints YOLO places outside the picture (e.g. a wrist past the edge) as weak measurements.")]
        public bool useOffscreenExtrapolation = true;
        [Range(0f, 1f)] public float extrapMinConf = 0.20f;
        [Tooltip("How far outside the picture (fraction of the frame) an extrapolated joint may be.")]
        public float extrapRange = 0.5f;

        [Header("Lost joint handling (seconds)")]
        public float holdTime = 0.30f;
        public float reconstructTime = 2.0f;
        [Tooltip("No person for this long => PersonPresent = false.")]
        public float personLostTime = 0.7f;

        [Header("One Euro filter (applied at start)")]
        public float minCutoff = 1.6f;
        public float beta = 8f;

        public Joint[] Joints { get; } = new Joint[Kp.Count];
        public float ShoulderWidth { get; private set; } = 0.3f;
        public bool ShoulderWidthKnown { get; private set; }
        public float Aspect { get; private set; } = 4f / 3f;
        public bool PersonPresent { get; private set; }
        public float TrackingQuality { get; private set; }
        public float PacketRate { get; private set; }

        /// <summary>Raised after every processed packet. Argument = seconds since the previous packet.</summary>
        public event Action<float> Updated;

        // For each joint: neighbours that can be used to rebuild it (first usable one wins).
        static readonly int[][] AnchorTable =
        {
            /* 0 nose      */ new[] {5, 6},
            /* 1 l eye     */ new[] {0},
            /* 2 r eye     */ new[] {0},
            /* 3 l ear     */ new[] {0, 5},
            /* 4 r ear     */ new[] {0, 6},
            /* 5 l shoulder*/ new[] {6, 11},
            /* 6 r shoulder*/ new[] {5, 12},
            /* 7 l elbow   */ new[] {5},
            /* 8 r elbow   */ new[] {6},
            /* 9 l wrist   */ new[] {7, 5},
            /* 10 r wrist  */ new[] {8, 6},
            /* 11 l hip    */ new[] {12, 5},
            /* 12 r hip    */ new[] {11, 6},
            /* 13 l knee   */ new[] {11},
            /* 14 r knee   */ new[] {12},
            /* 15 l ankle  */ new[] {13, 11},
            /* 16 r ankle  */ new[] {14, 12},
        };

        // Parents are processed before children.
        static readonly int[] ProcessOrder = { 5, 6, 11, 12, 0, 7, 8, 9, 10, 1, 2, 3, 4, 13, 14, 15, 16 };
        static readonly int[] QualityJoints = { 5, 6, 7, 8, 9, 10 };

        readonly OneEuroFilter[] fx = new OneEuroFilter[Kp.Count];
        readonly OneEuroFilter[] fy = new OneEuroFilter[Kp.Count];
        readonly Vector2[] lastGood = new Vector2[Kp.Count];
        readonly float[] lastGoodTime = new float[Kp.Count];
        readonly Vector2[,] rel = new Vector2[Kp.Count, Kp.Count];      // bone vector / shoulder width
        readonly bool[,] relValid = new bool[Kp.Count, Kp.Count];

        PoseFrame frame;
        float lastPacketTime = -1f;
        float lastPresentTime = -100f;

        void Awake()
        {
            if (receiver == null) receiver = FindFirstObjectByType<PoseReceiver>();
            for (int i = 0; i < Kp.Count; i++)
            {
                fx[i] = new OneEuroFilter(minCutoff, beta);
                fy[i] = new OneEuroFilter(minCutoff, beta);
                lastGoodTime[i] = -100f;
            }
        }

        void Update()
        {
            if (receiver == null) return;

            if (receiver.TryGetNewFrame(ref frame))
            {
                Process(frame);
            }
            else if (PersonPresent && Time.unscaledTime - lastPresentTime > personLostTime)
            {
                PersonPresent = false;
                TrackingQuality = 0f;
            }
        }

        void Process(PoseFrame f)
        {
            float now = Time.unscaledTime;
            float dt = lastPacketTime < 0f ? 1f / 30f : Mathf.Clamp(now - lastPacketTime, 0.004f, 0.25f);
            lastPacketTime = now;
            PacketRate = Mathf.Lerp(PacketRate, 1f / dt, 0.1f);

            if (f.width > 1f && f.height > 1f) Aspect = f.width / f.height;

            bool present = f.present;
            if (present) lastPresentTime = now;
            PersonPresent = now - lastPresentTime <= personLostTime;

            // ---- 1) classify and filter this frame's measurements ----------------------------
            for (int j = 0; j < Kp.Count; j++)
            {
                var jt = new Joint { state = JointState.Lost, age = now - lastGoodTime[j] };

                if (present)
                {
                    Vector3 k = f.kp[j];
                    float conf = k.z;
                    bool inFrame = k.x >= -frameMargin && k.x <= 1f + frameMargin &&
                                   k.y >= -frameMargin && k.y <= 1f + frameMargin;
                    bool inExtended = k.x >= -extrapRange && k.x <= 1f + extrapRange &&
                                      k.y >= -extrapRange && k.y <= 1f + extrapRange;

                    JointState st = JointState.Lost;
                    if (conf >= confMin && inFrame) st = JointState.Measured;
                    else if (useOffscreenExtrapolation && !inFrame && conf >= extrapMinConf && inExtended)
                        st = JointState.Extrapolated;

                    if (st != JointState.Lost)
                    {
                        float x = (mirror ? 1f - k.x : k.x) * Aspect;
                        float y = k.y;

                        if (now - lastGoodTime[j] > 0.3f)   // reappeared after a gap: don't smear from the old spot
                        {
                            fx[j].Reset();
                            fy[j].Reset();
                        }

                        var p = new Vector2(fx[j].Filter(x, dt), fy[j].Filter(y, dt));
                        lastGood[j] = p;
                        lastGoodTime[j] = now;

                        jt.pos = p;
                        jt.state = st;
                        jt.conf = st == JointState.Measured ? conf : conf * 0.7f;
                        jt.age = 0f;
                    }
                }

                Joints[j] = jt;
            }

            // ---- 2) shoulder width (scale reference) and bone vectors ---------------------------
            if (Joints[Kp.LShoulder].state == JointState.Measured && Joints[Kp.RShoulder].state == JointState.Measured)
            {
                float d = Vector2.Distance(Joints[Kp.LShoulder].pos, Joints[Kp.RShoulder].pos);
                if (d > 0.02f)
                {
                    ShoulderWidth = ShoulderWidthKnown ? Mathf.Lerp(ShoulderWidth, d, 0.15f) : d;
                    ShoulderWidthKnown = true;
                }
            }

            if (ShoulderWidthKnown)
            {
                for (int j = 0; j < Kp.Count; j++)
                {
                    if (Joints[j].state != JointState.Measured) continue;
                    foreach (int a in AnchorTable[j])
                    {
                        if (Joints[a].state != JointState.Measured) continue;
                        Vector2 r = (Joints[j].pos - Joints[a].pos) / ShoulderWidth;
                        rel[j, a] = relValid[j, a] ? Vector2.Lerp(rel[j, a], r, 0.15f) : r;
                        relValid[j, a] = true;
                    }
                }
            }

            // ---- 3) fill in joints we could not measure -----------------------------------------
            foreach (int j in ProcessOrder)
            {
                if (Joints[j].Fresh) continue;

                float age = now - lastGoodTime[j];
                var jt = new Joint { state = JointState.Lost, age = age };

                if (age < reconstructTime && lastGoodTime[j] > -50f)
                {
                    bool done = false;

                    if (age >= holdTime && ShoulderWidthKnown)
                    {
                        foreach (int a in AnchorTable[j])
                        {
                            if (!relValid[j, a] || !Joints[a].Valid) continue;
                            jt.pos = Joints[a].pos + rel[j, a] * ShoulderWidth;
                            jt.state = JointState.Reconstructed;
                            jt.conf = 0.5f * Mathf.Clamp01(1f - age / reconstructTime);
                            done = true;
                            break;
                        }
                    }

                    if (!done)
                    {
                        jt.pos = lastGood[j];
                        jt.state = JointState.Held;
                        jt.conf = 0.6f * Mathf.Clamp01(1f - age / reconstructTime);
                    }
                }

                Joints[j] = jt;
            }

            // ---- 4) overall quality -----------------------------------------------------------------
            int good = 0;
            foreach (int q in QualityJoints)
                if (Joints[q].Fresh) good++;
            TrackingQuality = present ? good / (float)QualityJoints.Length : 0f;

            Updated?.Invoke(dt);
        }
    }
}
