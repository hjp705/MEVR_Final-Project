using UnityEngine;

internal sealed class BirdFlightEffects
{
    internal bool SpeedLines = PlayerPrefs.GetInt("BirdStrike.SpeedLines", 0) != 0;
    internal bool Feathers = PlayerPrefs.GetInt("BirdStrike.Feathers", 0) != 0;
    internal bool Target = PlayerPrefs.GetInt("BirdStrike.Target", 0) != 0;

    private readonly Feather[] feathers = new Feather[18];
    private int nextFeather, lastFlap;

    private struct Feather
    {
        public float Born;
        public Vector2 Origin, Velocity;
        public float Angle;
    }

    internal void Update(bool playing, bool reducedMotion, int flap)
    {
        if (!playing || !Feathers || reducedMotion)
            System.Array.Clear(feathers, 0, feathers.Length);
        else if (flap > lastFlap)
        {
            for (int i = 0; i < 6; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f;
                feathers[nextFeather] = new Feather
                {
                    Born = Time.unscaledTime,
                    Origin = new Vector2(side * (83 + i * 5), 39 - 10 * i),
                    Velocity = new Vector2(side * (145 + i * 14), -72 + i * 20),
                    Angle = side * (20 + i * 11)
                };
                nextFeather = (nextFeather + 1) % feathers.Length;
            }
        }
        lastFlap = flap;
    }

    internal void Draw(float width, float height, float speed, Camera camera, Transform plane, Transform bird,
        bool reducedMotion, FarmArcadeTheme theme)
    {
        if (Event.current.type != EventType.Repaint) return;
        var center = new Vector2(width, height) * 0.5f;
        if (SpeedLines && !reducedMotion)
        {
            float strength = Mathf.InverseLerp(18f, 41.6f, speed);
            for (int i = 0; i < 16 && strength > 0f; i++)
            {
                float phase = Mathf.Repeat(Time.unscaledTime * (0.5f + strength) + i * 0.37f, 1f);
                float angle = i * Mathf.PI / 8f;
                var ray = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector2 edge = center + Vector2.Scale(ray, new Vector2(width * 0.49f, height * 0.48f)) * (0.86f + phase * 0.14f);
                Stroke(edge - ray * (30f + strength * 80f), edge, 2f + strength * 2f,
                    new Color(0.86f, 0.95f, 1f, Mathf.Sin(phase * Mathf.PI) * strength * 0.34f));
            }
        }

        if (Feathers && !reducedMotion)
        {
            foreach (var feather in feathers)
            {
                float age = Time.unscaledTime - feather.Born;
                if (feather.Born <= 0f || age >= 0.9f) continue;
                var position = center + feather.Origin + feather.Velocity * age + Vector2.down * (-105f * age * age);
                float size = Mathf.Lerp(18f, 9f, age / 0.9f);
                var matrix = GUI.matrix;
                GUIUtility.RotateAroundPivot(feather.Angle + 100f * age, position);
                FarmArcadeTheme.Fill(new Rect(position.x - size / 3f, position.y - size, size * 0.67f, size * 1.65f),
                    new Color(1f, 0.81f, 0.39f, (1f - age / 0.9f) * 0.73f), size * 0.34f);
                FarmArcadeTheme.Fill(new Rect(position.x, position.y - size * 0.3f, 1.5f, size),
                    new Color(1f, 0.97f, 0.83f, 1f - age / 0.9f));
                GUI.matrix = matrix;
            }
        }

        if (!Target || !camera || !plane || !bird) return;
        Vector3 viewport = camera.WorldToViewportPoint(plane.position);
        if (!float.IsFinite(viewport.x) || !float.IsFinite(viewport.y)) return;
        float distance = Vector3.Distance(plane.position, bird.position);
        var color = distance < 15f ? FarmArcadeTheme.Warning : distance < 45f ? FarmArcadeTheme.Bird : FarmArcadeTheme.Text;
        bool inFrame = viewport.z > 0f && viewport.x > 0.065f && viewport.x < 0.935f &&
            viewport.y > 0.10f && viewport.y < 0.88f;
        if (inFrame)
        {
            var point = new Vector2(viewport.x * width, (1f - viewport.y) * height);
            float radius = Mathf.Lerp(38f, 15f, Mathf.InverseLerp(12f, 140f, distance));
            for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                {
                    var corner = point + new Vector2(x, y) * radius;
                    Stroke(corner, corner - new Vector2(x * 12, 0), 2.5f, color);
                    Stroke(corner, corner - new Vector2(0, y * 12), 2.5f, color);
                }
            theme.Label(new Rect(point.x - 65f, point.y + radius + 4f, 130f, 25f),
                $"{distance:0} m", 19, color, true, TextAnchor.MiddleCenter);
        }
        else
        {
            // Use camera-local coordinates to avoid perspective mirroring behind the camera.
            Vector3 local = camera.transform.InverseTransformPoint(plane.position);
            Vector2 direction = new Vector2(local.x, -local.y);
            if (direction.sqrMagnitude < 0.001f) direction = Vector2.up;
            direction.Normalize();
            float edge = Mathf.Min((center.x - 100f) / Mathf.Max(Mathf.Abs(direction.x), 0.001f),
                (center.y - 157f) / Mathf.Max(Mathf.Abs(direction.y), 0.001f));
            Vector2 point = center + direction * edge;
            Vector2 side = new Vector2(-direction.y, direction.x);
            Stroke(point, point - direction * 18f + side * 9f, 3f, color);
            Stroke(point, point - direction * 18f - side * 9f, 3f, color);
            theme.Label(new Rect(point.x - 72f, point.y + 12f, 144f, 25f),
                $"{distance:0} m", 19, color, true, TextAnchor.MiddleCenter);
        }
    }

    private static void Stroke(Vector2 from, Vector2 to, float thickness, Color color)
    {
        Vector2 delta = to - from;
        var matrix = GUI.matrix;
        GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg, from);
        FarmArcadeTheme.Fill(new Rect(from.x, from.y - thickness * 0.5f, delta.magnitude, thickness), color, 1f);
        GUI.matrix = matrix;
    }
}
