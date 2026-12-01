using System;
public static class RcTests
{
    private static int passed;
    private static void Check(bool value, string name) { if (!value) throw new Exception(name); passed++; }
    private static bool Near(float a, float b) => Math.Abs(a - b) < 0.0001f;
    public static void Main()
    {
        Check(FlightRcProtocol.TryParse("RC:0,1023,512,513,1,0", out var sample) && sample.LX == 0 && sample.LY == 1023 && sample.LeftPressed && !sample.RightPressed, "packet / buttons");
        string[] invalid = {null, "", "RC:", "512,512,512,512,0,0", "RC:512,512,512,512,0",
            "RC:512,512,512,512,0,0,0", "RC:-1,512,512,512,0,0", "RC:1024,512,512,512,0,0",
            "RC:512,512,512,512,2,0", "RC:512,NaN,512,512,0,0", "RC:512,1.5,512,512,0,0",
            "RC:512, 512,512,512,0,0", "RC:512,2147483648,512,512,0,0"};
        foreach (var line in invalid) Check(!FlightRcProtocol.TryParse(line, out _), "reject " + line);
        int frames = 0;
        var framer = new FlightRcProtocol.Framer();
        Action<string> feed = text => { var chars = text.ToCharArray(); framer.Feed(chars, chars.Length, _ => frames++); };
        feed("RC:512,51"); Check(frames == 0, "partial not emitted");
        feed("2,512,512,0,0\r\nRC:0,1023,0,1023,1,1\n"); Check(frames == 2, "fragmented / CRLF / multiple frames");
        feed(new string('X', 1000) + "\nRC:512,512,512,512,0,0\n"); Check(frames == 3, "oversized recovery");
        var axis = new FlightRcProtocol.Axis();
        Check(Near(axis.Normalize(512), 0), "center");
        Check(Near(axis.Normalize(550), 0) && Near(axis.Normalize(470), 0), "deadzone both sides");
        Check(Near(axis.Normalize(0), -1) && Near(axis.Normalize(1023), 1), "endpoints");
        axis.invert = true; Check(Near(axis.Normalize(1023), -1), "independent invert");
        axis.centerValue = 600; Check(Near(axis.Normalize(600), 0), "calibration");
        axis.invert = false;
        float previous = -2;
        for (int i = 0; i <= 1023; i++)
        {
            float value = axis.Normalize(i);
            Check(value >= -1 && value <= 1 && value >= previous, "bounded monotonic axis");
            previous = value;
        }
        Check(FlightRcProtocol.IsFresh(1, 0.8, true, 0.3), "fresh");
        Check(!FlightRcProtocol.IsFresh(1.11, 0.8, true, 0.3), "stale > 0.3s");
        Check(!FlightRcProtocol.IsFresh(1, 0.8, false, 0.3), "no sample");
        Check(Near(FlightRcProtocol.IntegrateThrottle(0.65f, 0, 0.25f, 5), 0.65f), "release / disconnect keeps throttle");
        Check(Near(FlightRcProtocol.IntegrateThrottle(0.5f, 1, 0.25f, 1), 0.75f), "increase rate");
        Check(Near(FlightRcProtocol.IntegrateThrottle(0.5f, -1, 0.25f, 1), 0.25f), "decrease rate");
        Check(Near(FlightRcProtocol.IntegrateThrottle(0.9f, 1, 0.25f, 5), 1), "max throttle");
        Check(Near(FlightRcProtocol.IntegrateThrottle(0.1f, -1, 0.25f, 5), 0), "min throttle");
        Console.WriteLine("PASS: " + passed + " parser, framing, axes, timeout and throttle assertions.");
    }
}
