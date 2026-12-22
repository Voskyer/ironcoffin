using Godot;
using IronCoffin.Phase1;

namespace IronCoffin.UI;

/// <summary>The cold open's screen dressing: black bars top and bottom, the place and time in amber, the lines typed out underneath.
/// It removes itself when the opening ends and the 90 seconds begin.</summary>
public partial class PrologueView : CanvasLayer
{
    const int MaxLines = 5;
    public ShipScene Ship;
    Label _header;
    ColorRect _veil;
    readonly Label[] _names = new Label[MaxLines], _words = new Label[MaxLines];

    public override void _Ready()
    {
        Layer = 6;
        var root = new UiRoot();
        AddChild(root);
        var top = new ColorRect { Color = CrtSkin.Ink, MouseFilter = Control.MouseFilterEnum.Ignore };
        top.SetAnchorsPreset(Control.LayoutPreset.TopWide);
        top.OffsetBottom = 92;
        root.AddChild(top);
        var bottom = new ColorRect { Color = CrtSkin.Ink, MouseFilter = Control.MouseFilterEnum.Ignore };
        bottom.SetAnchorsPreset(Control.LayoutPreset.BottomWide);
        bottom.OffsetTop = -214;
        root.AddChild(bottom);
        _veil = UiKit.FullRect(new ColorRect { Color = CrtSkin.Ink });
        root.AddChild(_veil);

        _header = UiKit.Title("", 20, UiKit.Amber);
        _header.Position = new Vector2(48, 34);
        root.AddChild(_header);
        var strip = UiKit.Chevrons(6f, CrtSkin.Amber1);
        strip.SetAnchorsPreset(Control.LayoutPreset.TopWide);
        strip.OffsetTop = 86; strip.OffsetBottom = 92;
        root.AddChild(strip);

        var lines = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        lines.SetAnchorsPreset(Control.LayoutPreset.BottomWide);
        lines.OffsetLeft = 48; lines.OffsetRight = -48; lines.OffsetTop = -200; lines.OffsetBottom = -44;
        lines.AddThemeConstantOverride("separation", 5);
        root.AddChild(lines);
        for (int i = 0; i < MaxLines; i++)
        {
            var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            row.AddThemeConstantOverride("separation", 14);
            _names[i] = UiKit.Label("", 15, UiKit.AmberDim);
            _names[i].CustomMinimumSize = new Vector2(170, 0);
            _names[i].HorizontalAlignment = HorizontalAlignment.Right;
            _words[i] = UiKit.Label("", 16);
            row.AddChild(_names[i]); row.AddChild(_words[i]);
            lines.AddChild(row);
        }
        var keys = UiKit.Label("[E] / CLICK  NEXT        [ENTER]  SKIP TO THE ALARM        [ESC]  PAUSE", 12, UiKit.PhosphorDim);
        keys.SetAnchorsPreset(Control.LayoutPreset.BottomRight);
        keys.GrowHorizontal = Control.GrowDirection.Begin;
        keys.OffsetRight = -48; keys.OffsetTop = -34; keys.OffsetBottom = -14;
        root.AddChild(keys);
    }

    public override void _Process(double delta)
    {
        var open = Ship?.Opening;
        if (open == null) { QueueFree(); return; }
        var beat = open.Beat;
        _header.Text = beat.Header;
        _veil.Color = new Color(CrtSkin.Ink, open.Veil);
        for (int i = 0; i < MaxLines; i++)
        {
            bool on = i < open.Shown && i < beat.Lines.Count;
            _names[i].GetParent<Control>().Visible = on;
            if (!on) continue;
            var line = beat.Lines[i];
            bool caption = line.Who == "", machine = !caption && open.Speaker(line.Who) == line.Who; // not one of the crew: the voice from orbit
            string text = caption ? line.Text : machine ? line.Text : $"\"{line.Text}\"";
            int typed = i == open.Shown - 1 ? Mathf.CeilToInt(text.Length * open.Typed) : text.Length;
            _names[i].Text = caption ? "" : open.Speaker(line.Who);
            _names[i].AddThemeColorOverride("font_color", machine ? UiKit.Alarm : UiKit.AmberDim);
            _words[i].Text = text[..Mathf.Clamp(typed, 0, text.Length)];
            _words[i].AddThemeColorOverride("font_color", caption ? UiKit.PhosphorDim : machine ? UiKit.Amber : UiKit.Phosphor);
        }
    }
}
