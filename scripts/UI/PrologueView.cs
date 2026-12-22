using Godot;
using IronCoffin.Core;
using IronCoffin.Phase1;

namespace IronCoffin.UI;

/// <summary>The cold open's screen dressing: black bars top and bottom, the place and time in amber, the lines typed out underneath.
/// It removes itself when the opening ends and the 90 seconds begin.</summary>
public partial class PrologueView : CanvasLayer
{
    const int MaxLines = 5;
    public ShipScene Ship;
    Label _header, _keys, _delayName;
    /// <summary>The Auto-Proceed key and the reading time beside it.</summary>
    public Button Auto { get; private set; }
    public HSlider Delay { get; private set; }
    ColorRect _veil;
    PanelContainer _card;
    TextureRect _face;
    Label _caption;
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
        _card = UiKit.Panel(UiKit.AmberDim, 8);
        _card.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        _card.GrowHorizontal = Control.GrowDirection.Begin;
        _card.OffsetRight = -48; _card.OffsetTop = 124;
        root.AddChild(_card);
        var file = new VBoxContainer();
        file.AddThemeConstantOverride("separation", 6);
        _card.AddChild(file);
        _face = new TextureRect { CustomMinimumSize = new Vector2(256, 256), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, TextureFilter = CanvasItem.TextureFilterEnum.Nearest };
        file.AddChild(_face);
        _caption = UiKit.Title("", 16, UiKit.Amber);
        _caption.HorizontalAlignment = HorizontalAlignment.Center;
        file.AddChild(_caption);
        var pace = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        pace.AddThemeConstantOverride("separation", 12);
        pace.SetAnchorsPreset(Control.LayoutPreset.BottomLeft);
        pace.OffsetLeft = 48; pace.OffsetTop = -42; pace.OffsetBottom = -10;
        root.AddChild(pace);
        Auto = UiKit.Button("", 13);
        Auto.CustomMinimumSize = new Vector2(214, 30);
        Auto.Pressed += () => Ship?.ToggleAuto();
        pace.AddChild(Auto);
        _delayName = UiKit.Label("", 12, UiKit.PhosphorDim);
        _delayName.CustomMinimumSize = new Vector2(124, 0);
        _delayName.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        Delay = UiKit.Slider(Settings.ReadDelayMin, Settings.ReadDelayMax, 0.5f, Settings.ReadDelay, f =>
        {
            if (Mathf.IsEqualApprox(f, Settings.ReadDelay)) return;
            Settings.ReadDelay = f;
            Settings.Commit();
        });
        Delay.CustomMinimumSize = new Vector2(180, 24);
        Delay.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        pace.AddChild(_delayName);
        pace.AddChild(Delay);

        var keys = _keys = UiKit.Label("", 12, UiKit.PhosphorDim);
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
        bool auto = Settings.AutoProceed, waiting = open.Typed >= 1f;
        Auto.Text = auto ? "[A] AUTO-PROCEED: ON" : "[A] AUTO-PROCEED: OFF";
        UiKit.Lit(Auto, auto, UiKit.Phosphor);
        _delayName.Text = $"READ DELAY {Settings.ReadDelay:0.0} s";
        _delayName.Modulate = Delay.Modulate = new Color(1f, 1f, 1f, auto ? 1f : 0.4f);
        Delay.SetValueNoSignal(Settings.ReadDelay);
        string next = waiting && (auto || Time.GetTicksMsec() % 1000 < 640) ? auto ? $"NEXT IN {Mathf.Max(0f, (1f - open.Waited) * Settings.ReadDelay):0.0}" : "[E] / [SPACE] / CLICK  NEXT >" : "";
        _keys.Text = $"{next,-32}[ENTER] SKIP TO THE ALARM     [ESC] PAUSE";
        _header.Text = beat.Header;
        _card.Visible = open.Pictured != null;
        if (open.Pictured is { } who)
        {
            _face.Texture = Art.Tex(Art.PortraitOf(who));
            _caption.Text = $"{who.Name.ToUpper()}\n{who.Role.ToUpper()}";
            _card.Modulate = new Color(1f, 1f, 1f, 1f - open.Veil);
        }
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
