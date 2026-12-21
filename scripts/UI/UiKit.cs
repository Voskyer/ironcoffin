using Godot;

namespace IronCoffin.UI;

/// <summary>Placeholder diegetic CRT styling helpers (phosphor green on soot black).</summary>
public static class UiKit
{
    public static readonly Color Phosphor = new(0.45f, 1f, 0.55f);
    public static readonly Color PhosphorDim = new(0.25f, 0.6f, 0.32f);
    public static readonly Color Amber = new(1f, 0.72f, 0.25f);
    public static readonly Color Alarm = new(1f, 0.28f, 0.22f);
    public static readonly Color Soot = new(0.05f, 0.06f, 0.05f, 0.92f);

    public static StyleBoxFlat Box(Color bg, Color border, int borderW = 2, int pad = 6)
    {
        var sb = new StyleBoxFlat
        {
            BgColor = bg, BorderColor = border,
            BorderWidthLeft = borderW, BorderWidthRight = borderW, BorderWidthTop = borderW, BorderWidthBottom = borderW,
            ContentMarginLeft = pad, ContentMarginRight = pad, ContentMarginTop = pad, ContentMarginBottom = pad,
            CornerRadiusTopLeft = 3, CornerRadiusTopRight = 3, CornerRadiusBottomLeft = 3, CornerRadiusBottomRight = 3,
        };
        return sb;
    }

    public static PanelContainer Panel(Color? border = null, int pad = 6)
    {
        var p = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Stop };
        p.AddThemeStyleboxOverride("panel", Box(Soot, border ?? PhosphorDim, 2, pad));
        return p;
    }

    public static Label Label(string text, int size = 14, Color? color = null)
    {
        var l = new Label { Text = text, MouseFilter = Control.MouseFilterEnum.Ignore };
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", color ?? Phosphor);
        l.AddThemeColorOverride("font_outline_color", Colors.Black);
        l.AddThemeConstantOverride("outline_size", 3);
        return l;
    }

    public static Button Button(string text, int size = 14)
    {
        var b = new Button { Text = text, FocusMode = Control.FocusModeEnum.None };
        b.AddThemeFontSizeOverride("font_size", size);
        b.AddThemeColorOverride("font_color", Phosphor);
        b.AddThemeColorOverride("font_hover_color", Amber);
        b.AddThemeColorOverride("font_pressed_color", Colors.Black);
        b.AddThemeStyleboxOverride("normal", Box(new Color(0.06f, 0.1f, 0.07f), PhosphorDim, 2, 6));
        b.AddThemeStyleboxOverride("hover", Box(new Color(0.08f, 0.16f, 0.1f), Amber, 2, 6));
        b.AddThemeStyleboxOverride("pressed", Box(Phosphor, Phosphor, 2, 6));
        b.AddThemeStyleboxOverride("disabled", Box(new Color(0.06f, 0.06f, 0.06f), new Color(0.2f, 0.2f, 0.2f), 2, 6));
        return b;
    }

    public static ProgressBar Bar(Color fill, float width = 80, float height = 8)
    {
        var bar = new ProgressBar
        {
            MinValue = 0, MaxValue = 100, ShowPercentage = false, CustomMinimumSize = new Vector2(width, height),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        bar.AddThemeStyleboxOverride("background", Box(new Color(0.1f, 0.1f, 0.1f), new Color(0, 0, 0), 1, 0));
        bar.AddThemeStyleboxOverride("fill", Box(fill, fill, 0, 0));
        return bar;
    }

    public static T FullRect<T>(T c) where T : Control
    {
        c.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        c.MouseFilter = Control.MouseFilterEnum.Ignore;
        return c;
    }
}
