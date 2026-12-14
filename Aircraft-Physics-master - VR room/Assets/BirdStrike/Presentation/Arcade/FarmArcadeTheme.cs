using UnityEngine;

internal sealed class FarmArcadeTheme
{
    internal static readonly Color Bird = new Color32(248, 198, 91, 255);
    internal static readonly Color Pilot = new Color32(82, 190, 255, 255);
    internal static readonly Color Panel = new Color32(20, 35, 50, 221);
    internal static readonly Color Text = new Color32(244, 247, 250, 255);
    internal static readonly Color Muted = new Color32(166, 183, 198, 255);
    internal static readonly Color Warning = new Color32(255, 92, 96, 255);
    internal static readonly Color Tracking = new Color32(114, 218, 160, 255);

    private readonly GUIStyle label = new GUIStyle(GUI.skin.label) { richText = true };
    private readonly GUIStyle button = new GUIStyle(GUI.skin.button)
    {
        alignment = TextAnchor.MiddleLeft,
        fontStyle = FontStyle.Bold,
        richText = true,
        padding = new RectOffset(20, 20, 2, 2)
    };

    private readonly FlightComfortUI audio;

    internal FarmArcadeTheme(FlightComfortUI audio)
    {
        this.audio = audio;
        foreach (var state in new[] { button.normal, button.hover, button.active, button.focused,
                                      button.onNormal, button.onHover, button.onActive, button.onFocused })
        {
            state.background = null;
            state.textColor = Text;
        }
    }

    internal static void Fill(Rect r, Color color, float radius = 0f)
    {
        if (Event.current.type == EventType.Repaint)
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, color, 0, radius);
    }

    internal void Label(Rect rect, string content, int size, Color color, bool bold = false,
        TextAnchor align = TextAnchor.MiddleLeft)
    {
        label.fontSize = size;
        label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        label.alignment = align;
        label.normal.textColor = color;
        GUI.Label(rect, content, label);
    }

    internal bool Action(Rect rect, string text, Color accent, bool enabled = true)
    {
        bool over = rect.Contains(Event.current.mousePosition);
        bool pressed = over && Input.GetMouseButton(0);
        bool selected = GUI.GetNameOfFocusedControl() == text;
        var color = !enabled ? new Color32(26, 40, 53, 220) :
            pressed ? new Color32(43, 74, 96, 255) : selected ? new Color32(51, 77, 98, 255) : over ? new Color32(40, 61, 80, 255) :
            new Color32(29, 47, 64, 245);
        Fill(rect, color, 12);
        Fill(new Rect(rect.x + 3, rect.y + 10, 4, rect.height - 20), enabled ? accent : Muted, 2);
        var old = GUI.enabled;
        GUI.enabled = old && enabled;
        button.fontSize = 24;
        GUI.SetNextControlName(text);
        bool activated = GUI.Button(rect, text, button);
        GUI.enabled = old;
        if (activated) audio.PlayArcadeSound(false);
        return activated;
    }

    internal void Stat(Rect rect, string title, string number, string unit, Color accent)
    {
        Fill(rect, Panel, 12);
        Label(new Rect(rect.x + 14, rect.y + 7, rect.width - 28, 23), title, 17, Muted, true);
        Label(new Rect(rect.x + 14, rect.y + 30, rect.width - 28, 45), number, 36, accent, true);
        Label(new Rect(rect.x + 14, rect.y + 73, rect.width - 28, 23), unit, 16, Text);
    }
}
