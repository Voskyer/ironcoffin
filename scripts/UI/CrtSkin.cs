using System.Collections.Generic;
using Godot;

namespace IronCoffin.UI;

/// <summary>The shared CRT hardware look. Builds one Godot Theme (set on the root window, so every Control inherits it) from
/// small textures painted here in code: bevelled steel frames with rivet corners, key caps, slider parts, hazard chevrons.
/// Colours are the "Iron Coffin" palette from the art contract. No image files, no PixelLab spend.</summary>
public static class CrtSkin
{
    public static readonly Color Ink = new("0a0a0b"), Steel0 = new("16181a"), Steel1 = new("24282a"), Steel2 = new("363b3d"),
        Steel3 = new("4b5152"), Steel4 = new("666c6a"), Steel5 = new("858a84"), Steel6 = new("a9aca0");
    public static readonly Color Crt0 = new("0f2a18"), Crt1 = new("1f5a30"), Crt2 = new("3fa356"), Crt3 = new("8be08a");
    public static readonly Color Amber0 = new("6b4414"), Amber1 = new("a86a1c"), Amber2 = new("d9952e"), Amber3 = new("f2c45a");
    public static readonly Color Blood0 = new("3a0d0e"), Blood1 = new("6e1718"), Blood2 = new("a52522"), BloodLit = new("e0503f");
    public static readonly Color Glass = new(0.030f, 0.055f, 0.040f, 0.96f);

    static readonly Dictionary<string, StyleBox> Boxes = new();
    static readonly Dictionary<string, Texture2D> Textures = new();
    static FontFile _mono, _display;
    static Theme _theme;

    public static FontFile Mono => _mono ??= GD.Load<FontFile>("res://assets/fonts/ShareTechMono-Regular.ttf");
    public static FontFile Display => _display ??= GD.Load<FontFile>("res://assets/fonts/Michroma-Regular.ttf");
    public static Theme Theme => _theme ??= Build();

    // ---------- painted textures ----------
    static Texture2D Paint(string key, int w, int h, System.Func<int, int, Color> pixel)
    {
        if (Textures.TryGetValue(key, out var cached)) return cached;
        var img = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
            img.SetPixel(x, y, pixel(x, y));
        return Textures[key] = ImageTexture.CreateFromImage(img);
    }

    /// <summary>Depth from the nearest edge, and whether that edge is lit (top or left) or in shadow.</summary>
    static (int d, bool lit) Edge(int x, int y, int w, int h)
    {
        int d = Mathf.Min(Mathf.Min(x, y), Mathf.Min(w - 1 - x, h - 1 - y));
        return (d, Mathf.Min(x, y) <= Mathf.Min(w - 1 - x, h - 1 - y));
    }

    static bool Rivet(int x, int y, int w, int h, int at, out Color c)
    {
        int rx = x < w / 2 ? x - at : x - (w - 1 - at), ry = y < h / 2 ? y - at : y - (h - 1 - at);
        c = default;
        if (Mathf.Abs(rx) > 1 || Mathf.Abs(ry) > 1) return false;
        c = rx + ry < 0 ? Steel6 : rx + ry > 0 ? Ink : Steel5;
        return true;
    }

    /// <summary>Heavy bulkhead frame: 8px of bevelled steel with a rivet in each corner around a recessed glass panel.</summary>
    public static StyleBox Frame(Color accent, int pad = 8, bool glass = true)
    {
        string key = $"frame/{accent.ToHtml()}/{pad}/{glass}";
        if (Boxes.TryGetValue(key, out var sb)) return sb;
        var tex = Paint(key, 48, 48, (x, y) =>
        {
            var (d, lit) = Edge(x, y, 48, 48);
            if (d is >= 3 and <= 7 && Rivet(x, y, 48, 48, 5, out var r)) return r;
            return d switch
            {
                0 => Ink, 1 => lit ? Steel5 : Steel1, 2 => lit ? Steel4 : Steel2, <= 7 => Steel3,
                8 => lit ? Steel1 : Steel4, 9 => Ink, 10 => accent.Darkened(0.25f),
                _ => glass ? Glass : new Color(0, 0, 0, 0),
            };
        });
        return Boxes[key] = Stretch(tex, 12, pad + 11);
    }

    /// <summary>Light frame for cards that sit inside a bulkhead frame: one bevel, an accent line, glass.</summary>
    public static StyleBox Card(Color accent, int pad = 4, Color? fill = null)
    {
        var bg = fill ?? Glass;
        string key = $"card/{accent.ToHtml()}/{pad}/{bg.ToHtml()}";
        if (Boxes.TryGetValue(key, out var sb)) return sb;
        var tex = Paint(key, 24, 24, (x, y) =>
        {
            var (d, lit) = Edge(x, y, 24, 24);
            return d switch { 0 => Ink, 1 => lit ? Steel4 : Steel1, 2 => Steel2, 3 => Ink, 4 => accent.Darkened(0.2f), _ => bg };
        });
        return Boxes[key] = Stretch(tex, 6, pad + 5);
    }

    /// <summary>Hardware key cap. down = pressed in (bevel flipped).</summary>
    public static StyleBox Key(Color face, Color rim, bool down = false, bool flat = false, int pad = 6)
    {
        string key = $"key/{face.ToHtml()}/{rim.ToHtml()}/{down}/{flat}/{pad}";
        if (Boxes.TryGetValue(key, out var sb)) return sb;
        var tex = Paint(key, 24, 24, (x, y) =>
        {
            var (d, lit) = Edge(x, y, 24, 24);
            bool hi = lit != down;
            return d switch
            {
                0 => Ink, 1 => flat ? Steel2 : hi ? Steel5 : Steel0, 2 => flat ? Steel1 : hi ? Steel4 : Steel1, 3 => rim,
                _ => face,
            };
        });
        var box = Stretch(tex, 6, pad + 4);
        if (down) { box.ContentMarginTop += 1; box.ContentMarginBottom -= 1; }
        return Boxes[key] = box;
    }

    static StyleBoxTexture Stretch(Texture2D tex, int margin, int content)
    {
        var sb = new StyleBoxTexture { Texture = tex };
        sb.SetTextureMarginAll(margin);
        sb.SetContentMarginAll(content);
        return sb;
    }

    public static StyleBoxFlat Flat(Color bg, Color border, int borderW = 1, int pad = 0)
    {
        var sb = new StyleBoxFlat { BgColor = bg, BorderColor = border, AntiAliasing = false };
        sb.SetBorderWidthAll(borderW);
        sb.SetContentMarginAll(pad);
        return sb;
    }

    /// <summary>Diagonal warning stripes, tiled. Amber and black by default.</summary>
    public static Texture2D Chevrons(Color? colour = null)
    {
        var c = colour ?? Amber2;
        return Paint($"chev/{c.ToHtml()}", 16, 8, (x, y) => (x + y) % 16 < 8 ? c : Ink);
    }

    static Texture2D Grabber(bool hot) => Paint($"grab/{hot}", 14, 24, (x, y) =>
    {
        var (d, lit) = Edge(x, y, 14, 24);
        if (d >= 3 && x is 6 or 7) return hot ? Amber3 : Crt3; // index line
        return d switch { 0 => Ink, 1 => lit ? Steel6 : Steel1, 2 => lit ? Steel5 : Steel2, _ => Steel3 };
    });

    // ---------- the theme ----------
    static Theme Build()
    {
        var t = new Theme { DefaultFont = Mono, DefaultFontSize = 14 };
        var face = new Color(0.065f, 0.105f, 0.080f);
        t.SetStylebox("normal", "Button", Key(face, Crt1));
        t.SetStylebox("hover", "Button", Key(new Color(0.10f, 0.17f, 0.115f), Amber2));
        t.SetStylebox("pressed", "Button", Key(Crt1, Crt3, down: true));
        t.SetStylebox("disabled", "Button", Key(Steel0, Steel2, flat: true));
        t.SetStylebox("focus", "Button", new StyleBoxEmpty());
        t.SetColor("font_color", "Button", Crt3);
        t.SetColor("font_hover_color", "Button", Amber3);
        t.SetColor("font_pressed_color", "Button", Amber3);
        t.SetColor("font_hover_pressed_color", "Button", Amber3);
        t.SetColor("font_disabled_color", "Button", Steel3);
        t.SetColor("font_focus_color", "Button", Crt3);

        t.SetStylebox("panel", "PanelContainer", Frame(Crt2));
        t.SetStylebox("panel", "Panel", Frame(Crt2));
        t.SetColor("font_color", "Label", Crt3);

        t.SetStylebox("slider", "HSlider", Flat(Ink, Steel3, 1, 3));
        t.SetStylebox("grabber_area", "HSlider", Flat(Crt1, Crt2, 1, 3));
        t.SetStylebox("grabber_area_highlight", "HSlider", Flat(Amber1, Amber2, 1, 3));
        t.SetIcon("grabber", "HSlider", Grabber(false));
        t.SetIcon("grabber_highlight", "HSlider", Grabber(true));
        t.SetIcon("grabber_disabled", "HSlider", Grabber(false));

        t.SetStylebox("background", "ProgressBar", Flat(Ink, Steel2));
        t.SetStylebox("fill", "ProgressBar", Flat(Crt2, Crt2, 0));

        foreach (var bar in new[] { "VScrollBar", "HScrollBar" })
        {
            t.SetStylebox("scroll", bar, Flat(Ink, Steel1, 1, 4));
            t.SetStylebox("grabber", bar, Flat(Crt1, Crt2));
            t.SetStylebox("grabber_highlight", bar, Flat(Amber1, Amber2));
            t.SetStylebox("grabber_pressed", bar, Flat(Amber2, Amber3));
        }
        t.SetStylebox("separator", "HSeparator", new StyleBoxLine { Color = Crt1, Thickness = 2 });
        t.SetStylebox("panel", "TooltipPanel", Card(Amber2, 4));
        t.SetColor("font_color", "TooltipLabel", Amber3);

        t.SetColor("default_color", "RichTextLabel", Crt3);
        t.SetFont("normal_font", "RichTextLabel", Mono);
        t.SetStylebox("normal", "RichTextLabel", new StyleBoxEmpty());
        t.SetStylebox("focus", "RichTextLabel", new StyleBoxEmpty());
        return t;
    }
}
