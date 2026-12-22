using Godot;
using IronCoffin.Audio;
using IronCoffin.Core;

namespace IronCoffin.UI;

/// <summary>Builders for the shared CRT hardware look (see CrtSkin for the theme itself): framed panels, key-cap buttons that
/// click like relays, lit toggle states, lamps, chevron strips, sliders.</summary>
public static class UiKit
{
    public static readonly Color Phosphor = CrtSkin.Crt3;
    public static readonly Color PhosphorDim = CrtSkin.Crt2;
    public static readonly Color Amber = CrtSkin.Amber3;
    public static readonly Color AmberDim = CrtSkin.Amber2;
    public static readonly Color Alarm = CrtSkin.BloodLit;
    public static readonly Color Soot = CrtSkin.Glass;
    public static Font Font => CrtSkin.Mono;

    /// <summary>Flat inset cell (bars, portrait wells). Frames and keys come from the theme.</summary>
    public static StyleBoxFlat Box(Color bg, Color border, int borderW = 2, int pad = 6) => CrtSkin.Flat(bg, border, borderW, pad);

    /// <summary>Riveted bulkhead frame around a glass panel.</summary>
    public static PanelContainer Panel(Color? border = null, int pad = 6)
    {
        var p = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Stop };
        p.AddThemeStyleboxOverride("panel", CrtSkin.Frame(border ?? PhosphorDim, pad));
        return p;
    }

    /// <summary>Lighter frame for a card inside a panel.</summary>
    public static PanelContainer Card(Color? border = null, int pad = 4)
    {
        var p = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Stop };
        p.AddThemeStyleboxOverride("panel", CrtSkin.Card(border ?? CrtSkin.Crt1, pad));
        return p;
    }

    public static Label Label(string text, int size = 14, Color? color = null, int outline = 0)
    {
        var l = new Label { Text = text, MouseFilter = Control.MouseFilterEnum.Ignore };
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", color ?? Phosphor);
        if (outline > 0)
        {
            l.AddThemeColorOverride("font_outline_color", CrtSkin.Ink);
            l.AddThemeConstantOverride("outline_size", outline);
        }
        return l;
    }

    /// <summary>Wide stamped lettering for nameplates and titles.</summary>
    public static Label Title(string text, int size = 18, Color? color = null)
    {
        var l = Label(text, size, color ?? Amber);
        l.AddThemeFontOverride("font", CrtSkin.Display);
        return l;
    }

    /// <summary>Key-cap button. Hover ticks, press clacks (UI bus).</summary>
    public static Button Button(string text, int size = 14, bool heavy = false)
    {
        var b = new Button { Text = text, FocusMode = Control.FocusModeEnum.None };
        b.AddThemeFontSizeOverride("font_size", size);
        b.MouseEntered += () => { if (!b.Disabled) Sfx.I?.Play("hover", -10f); };
        b.ButtonDown += () => Sfx.I?.Play(heavy ? "key" : "click", heavy ? -4f : -8f);
        return b;
    }

    /// <summary>Show a key as latched on (selected tab, active share, engaged switch): its cap lights in the accent colour.</summary>
    public static void Lit(Button b, bool on, Color? accent = null)
    {
        var c = accent ?? Amber;
        string want = on ? c.ToHtml() : "";
        if (b.HasMeta("lit") && b.GetMeta("lit").AsString() == want) return;
        b.SetMeta("lit", want);
        if (!on)
        {
            foreach (var s in new[] { "normal", "hover" }) b.RemoveThemeStyleboxOverride(s);
            if (b.HasMeta("tight")) Tight(b);
            b.RemoveThemeColorOverride("font_color");
            return;
        }
        var face = c.Darkened(0.74f);
        int pad = b.HasMeta("tight") ? 0 : 6;
        b.AddThemeStyleboxOverride("normal", CrtSkin.Key(face, c, down: true, pad: pad));
        b.AddThemeStyleboxOverride("hover", CrtSkin.Key(face.Lightened(0.08f), c, down: true, pad: pad));
        b.AddThemeColorOverride("font_color", c);
    }

    /// <summary>A small key for narrow cards: the same cap with almost no margin round the letters.</summary>
    public static Button SmallKey(string text, int size = 10)
    {
        var b = Button(text, size);
        b.SetMeta("tight", true);
        b.CustomMinimumSize = new Vector2(0, 26);
        Tight(b);
        return b;
    }

    static void Tight(Button b)
    {
        b.AddThemeStyleboxOverride("normal", CrtSkin.Key(CrtSkin.Steel0, CrtSkin.Crt1, pad: 0));
        b.AddThemeStyleboxOverride("hover", CrtSkin.Key(CrtSkin.Steel1, CrtSkin.Amber2, pad: 0));
        b.AddThemeStyleboxOverride("pressed", CrtSkin.Key(CrtSkin.Crt1, CrtSkin.Crt3, down: true, pad: 0));
    }

    /// <summary>Permanently tinted key (OBEY green, DEFY red, DEFER amber).</summary>
    public static Button HardKey(string text, Color accent, int size = 18)
    {
        var b = Button(text, size, heavy: true);
        var face = accent.Darkened(0.72f);
        b.AddThemeStyleboxOverride("normal", CrtSkin.Key(face, accent.Darkened(0.2f), pad: 10));
        b.AddThemeStyleboxOverride("hover", CrtSkin.Key(face.Lightened(0.12f), accent, pad: 10));
        b.AddThemeStyleboxOverride("pressed", CrtSkin.Key(accent.Darkened(0.45f), accent, down: true, pad: 10));
        b.AddThemeStyleboxOverride("disabled", CrtSkin.Key(CrtSkin.Steel0, CrtSkin.Steel2, flat: true, pad: 10));
        foreach (var k in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color" })
            b.AddThemeColorOverride(k, accent.Lightened(0.25f));
        return b;
    }

    public static ProgressBar Bar(Color fill, float width = 80, float height = 8)
    {
        var bar = new ProgressBar
        {
            MinValue = 0, MaxValue = 100, ShowPercentage = false, CustomMinimumSize = new Vector2(width, height),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        bar.AddThemeStyleboxOverride("background", Box(CrtSkin.Ink, CrtSkin.Steel2, 1, 0));
        bar.AddThemeStyleboxOverride("fill", Box(fill, fill.Darkened(0.4f), 1, 0));
        return bar;
    }

    public static HSlider Slider(float min, float max, float step, float value, System.Action<float> changed)
    {
        var s = new HSlider
        {
            MinValue = min, MaxValue = max, Step = step, Value = value, FocusMode = Control.FocusModeEnum.None,
            CustomMinimumSize = new Vector2(220, 24), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
        };
        s.ValueChanged += v => changed((float)v);
        s.DragEnded += _ => Sfx.I?.Play("click", -10f);
        return s;
    }

    /// <summary>Strip of amber-and-black warning chevrons.</summary>
    public static TextureRect Chevrons(float height = 8f, Color? colour = null) => new()
    {
        Texture = CrtSkin.Chevrons(colour), StretchMode = TextureRect.StretchModeEnum.Tile, CustomMinimumSize = new Vector2(0, height),
        MouseFilter = Control.MouseFilterEnum.Ignore, TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
    };

    public static Control Spacer(bool vertical = false) => new()
    {
        MouseFilter = Control.MouseFilterEnum.Ignore,
        SizeFlagsHorizontal = vertical ? Control.SizeFlags.Fill : Control.SizeFlags.ExpandFill,
        SizeFlagsVertical = vertical ? Control.SizeFlags.ExpandFill : Control.SizeFlags.Fill,
    };

    public static T FullRect<T>(T c) where T : Control
    {
        c.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        c.MouseFilter = Control.MouseFilterEnum.Ignore;
        return c;
    }

    /// <summary>Framed crew portrait. The 128px source is shown at 128 or 64 so each shown pixel averages an even 2x2.</summary>
    public static Control Portrait(CrewMember c, int size)
    {
        var frame = new PanelContainer
        {
            CustomMinimumSize = new Vector2(size, size), MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsVertical = Control.SizeFlags.ShrinkBegin, TextureFilter = CanvasItem.TextureFilterEnum.Linear,
        };
        frame.AddThemeStyleboxOverride("panel", Box(c.Color.Darkened(0.78f), CrtSkin.Ink, 1, 0));
        frame.AddChild(new TextureRect
        {
            Texture = Art.Tex(Art.PortraitOf(c)), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = Control.MouseFilterEnum.Ignore,
        });
        if (Art.Exists(Art.PortraitOf(c) + "_eye")) // a Steward's eye shows the same light on its card as on the deck
        {
            var eye = new TextureRect
            {
                Texture = Art.Tex(Art.PortraitOf(c) + "_eye"), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, SelfModulate = c.Anim.Eye,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            frame.AddChild(eye);
            frame.TreeEntered += () => frame.GetTree().ProcessFrame += Follow;
            frame.TreeExiting += () => frame.GetTree().ProcessFrame -= Follow;
            void Follow() => eye.SelfModulate = c.Anim.Eye;
        }
        return frame;
    }
}

/// <summary>Root of a screen-space UI layer. Fills the viewport and follows the UI Scale option without scaling the deck.</summary>
public partial class UiRoot : Control
{
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Theme = CrtSkin.Theme; // a CanvasLayer parent cuts theme inheritance from the root window, so each layer root carries it
        Fit();
        GetViewport().SizeChanged += Fit;
        Settings.Changed += Fit;
    }

    public override void _ExitTree()
    {
        Settings.Changed -= Fit;
        if (GetViewport() is { } vp) vp.SizeChanged -= Fit;
    }

    void Fit()
    {
        if (!IsInsideTree()) return;
        float s = Settings.UiScale;
        SetAnchorsPreset(LayoutPreset.TopLeft);
        Scale = new Vector2(s, s);
        Position = Vector2.Zero;
        Size = GetViewportRect().Size / s;
    }
}

/// <summary>Panel indicator LED.</summary>
public partial class Lamp : Control
{
    public Color Colour = CrtSkin.Crt3;
    public bool On = true, Blink;
    public override void _Ready() { CustomMinimumSize = new Vector2(14, 14); MouseFilter = MouseFilterEnum.Ignore; }
    public override void _Process(double delta) => QueueRedraw();

    public override void _Draw()
    {
        var c = Size / 2f;
        bool lit = On && (!Blink || Time.GetTicksMsec() % 900 < 520);
        DrawCircle(c, 6f, CrtSkin.Ink);
        DrawCircle(c, 4.5f, lit ? Colour : Colour.Darkened(0.75f));
        if (!lit) return;
        DrawCircle(c, 8f, new Color(Colour, 0.18f));
        DrawCircle(c + new Vector2(-1.5f, -1.5f), 1.3f, Colour.Lightened(0.6f));
    }
}
