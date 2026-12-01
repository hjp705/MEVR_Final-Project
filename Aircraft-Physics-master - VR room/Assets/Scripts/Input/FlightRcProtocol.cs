using System;
using System.Globalization;
using System.Text;

/// <summary>Independent RC protocol, framing and input math; no Unity or serial dependencies.</summary>
public static class FlightRcProtocol
{
    public struct Sample
    {
        public int LX, LY, RX, RY;
        public bool LeftPressed, RightPressed;
    }

    public static bool TryParse(string line, out Sample sample)
    {
        sample = default;
        if (line == null) return false;
        line = line.TrimEnd('\r');
        if (line.Length > 64 || !line.StartsWith("RC:", StringComparison.Ordinal)) return false;
        string[] parts = line.Substring(3).Split(',');
        if (parts.Length != 6) return false;
        var values = new int[6];
        for (int i = 0; i < parts.Length; i++)
        {
            if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out values[i])) return false;
            if (values[i] < 0 || values[i] > (i < 4 ? 1023 : 1)) return false;
        }
        sample = new Sample {LX = values[0], LY = values[1], RX = values[2], RY = values[3],
            LeftPressed = values[4] == 1, RightPressed = values[5] == 1};
        return true;
    }

    [Serializable]
    public sealed class Axis
    {
        public int centerValue = 512;
        public float deadZone = 0.1f;
        public bool invert;

        public float Normalize(int raw)
        {
            int center = Math.Max(1, Math.Min(1022, centerValue));
            float value = raw >= center ? (raw - center) / (float)(1023 - center) : (raw - center) / (float)center;
            value = Math.Max(-1, Math.Min(1, value));
            float zone = Math.Max(0, Math.Min(0.95f, deadZone));
            float magnitude = Math.Abs(value);
            float output = magnitude <= zone ? 0 : Math.Sign(value) * (magnitude - zone) / (1 - zone);
            return invert ? -output : output;
        }
    }

    public static float IntegrateThrottle(float current, float input, float rate, float deltaTime)
    {
        return Math.Max(0, Math.Min(1, current + input * Math.Max(0, rate) * Math.Max(0, deltaTime)));
    }

    public static bool IsFresh(double now, double lastValid, bool hasSample, double timeout)
        => hasSample && now - lastValid >= 0 && now - lastValid <= timeout;

    public sealed class Framer
    {
        private readonly StringBuilder pending = new StringBuilder(64);
        private bool discard;
        public void Feed(char[] buffer, int count, Action<Sample> valid)
        {
            for (int i = 0; i < count; i++)
            {
                char c = buffer[i];
                if (c == '\n')
                {
                    if (!discard && TryParse(pending.ToString(), out var sample)) valid(sample);
                    pending.Clear(); discard = false;
                }
                else if (!discard)
                {
                    if (pending.Length >= 64) { pending.Clear(); discard = true; }
                    else pending.Append(c);
                }
            }
        }
    }
}
