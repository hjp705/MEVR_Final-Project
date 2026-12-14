using UnityEngine;

namespace BirdPose
{
    /// <summary>
    /// On-screen skeleton preview + readouts + Calibrate button (IMGUI, works with both input systems).
    /// Joint colours: green = measured, cyan = off-screen estimate, yellow = held, orange = reconstructed.
    /// Joints that are outside the picture are drawn on the border of the preview with a ring.
    /// </summary>
    public class PoseDebugOverlay : MonoBehaviour
    {
        public PoseReceiver receiver;
        public PoseTracker tracker;
        public FlightGestureController gesture;

        public bool visible = true;
        public Vector2 previewSize = new Vector2(320f, 240f);

        GUIStyle label;

        void Awake()
        {
            if (receiver == null) receiver = FindFirstObjectByType<PoseReceiver>();
            if (tracker == null) tracker = FindFirstObjectByType<PoseTracker>();
            if (gesture == null) gesture = FindFirstObjectByType<FlightGestureController>();
        }

        void OnGUI()
        {
            if (!visible || tracker == null) return;

            float s = Mathf.Max(1f, Screen.height / 720f);
            Matrix4x4 old = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));

            if (label == null)
            {
                label = new GUIStyle(GUI.skin.label) { fontSize = 13 };
                label.normal.textColor = Color.white;
            }

            var rect = new Rect(10f, 10f, previewSize.x, previewSize.y);
            DrawSkeleton(rect);

            // text
            float y = rect.yMax + 6f;
            string conn = receiver != null && receiver.IsConnected ? "connected" : "NO DATA (start pose_server.py)";
            Line(ref y, $"UDP: {conn}   {tracker.PacketRate:0} pkt/s");
            Line(ref y, $"Person: {(tracker.PersonPresent ? "yes" : "no")}   quality: {tracker.TrackingQuality:0.00}");

            if (gesture != null)
            {
                Line(ref y, $"Bank {gesture.Bank:+0.00;-0.00}   Pitch {gesture.Pitch:+0.00;-0.00}   Wings {gesture.WingSpread:0.00}   Dash {gesture.Dash:0.00}");
                Line(ref y, $"Flaps: {gesture.FlapCount}   last strength {gesture.LastFlapStrength:0.00}");
                Line(ref y, gesture.Calibrated ? "Calibrated" : "Not calibrated");
                if (!string.IsNullOrEmpty(gesture.CalibrationMessage)) Line(ref y, gesture.CalibrationMessage);

                if (GUI.Button(new Rect(rect.x, y + 4f, 170f, 30f), "Calibrate (arms out)"))
                    gesture.StartCalibration();
            }

            GUI.matrix = old;
        }

        public void DrawSkeleton(Rect rect)
        {
            if (tracker == null || Event.current.type != EventType.Repaint) return;
            // Work in screen pixels. Rotating about an unscaled pivot under the arcade
            // HUD matrix can otherwise send bones away from their joint positions.
            Matrix4x4 previous = GUI.matrix;
            Vector2 min = previous.MultiplyPoint3x4(rect.min);
            Vector2 max = previous.MultiplyPoint3x4(rect.max);
            var clip = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            GUI.matrix = Matrix4x4.identity;
            GUI.BeginGroup(clip);
            try
            {
                DrawSkeletonContents(new Rect(0f, 0f, clip.width, clip.height));
            }
            finally
            {
                GUI.EndGroup();
                GUI.matrix = previous;
            }
        }

        private void DrawSkeletonContents(Rect rect)
        {
            Fill(rect, new Color(0f, 0f, 0f, 0.55f));

            // skeleton
            var J = tracker.Joints;
            for (int b = 0; b < Kp.Bones.GetLength(0); b++)
            {
                int a = Kp.Bones[b, 0], c = Kp.Bones[b, 1];
                if (!J[a].Valid || !J[c].Valid) continue;
                DrawLine(ToRect(J[a].pos, rect, out _), ToRect(J[c].pos, rect, out _), 2f, new Color(1f, 1f, 1f, 0.5f));
            }
            for (int i = 0; i < Kp.Count; i++)
            {
                if (!J[i].Valid) continue;
                Vector2 p = ToRect(J[i].pos, rect, out bool outside);
                Color col = StateColor(J[i].state);
                Fill(new Rect(p.x - 3f, p.y - 3f, 6f, 6f), col);
                if (outside) Ring(p, 7f, col);
            }

        }

        void Line(ref float y, string text)
        {
            GUI.Label(new Rect(10f, y, 520f, 20f), text, label);
            y += 19f;
        }

        Vector2 ToRect(Vector2 p, Rect r, out bool outside)
        {
            float nx = p.x / tracker.Aspect;
            float ny = p.y;
            outside = nx < 0f || nx > 1f || ny < 0f || ny > 1f;
            nx = Mathf.Clamp01(nx);
            ny = Mathf.Clamp01(ny);
            return new Vector2(r.x + nx * r.width, r.y + ny * r.height);
        }

        static Color StateColor(JointState st)
        {
            switch (st)
            {
                case JointState.Measured: return new Color(0.2f, 1f, 0.3f);
                case JointState.Extrapolated: return new Color(0.2f, 0.9f, 1f);
                case JointState.Held: return new Color(1f, 0.95f, 0.2f);
                case JointState.Reconstructed: return new Color(1f, 0.55f, 0.1f);
                default: return Color.gray;
            }
        }

        static void Fill(Rect r, Color c)
        {
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        static void Ring(Vector2 p, float radius, Color c)
        {
            const int n = 12;
            Vector2 prev = p + new Vector2(radius, 0f);
            for (int i = 1; i <= n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                Vector2 cur = p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
                DrawLine(prev, cur, 1.5f, c);
                prev = cur;
            }
        }

        static void DrawLine(Vector2 a, Vector2 b, float width, Color c)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            if (len < 0.01f) return;

            Matrix4x4 m = GUI.matrix;
            Color old = GUI.color;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, a);
            GUI.color = c;
            GUI.DrawTexture(new Rect(a.x, a.y - width * 0.5f, len, width), Texture2D.whiteTexture);
            GUI.color = old;
            GUI.matrix = m;
        }
    }
}
