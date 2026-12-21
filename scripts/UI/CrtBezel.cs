using System;
using System.Collections.Generic;
using Godot;

namespace IronCoffin.UI;

/// <summary>A heavy physical CRT monitor: riveted steel casing, a recessed glass tube with phosphor glow, and a lower lip
/// carrying the nameplate, a speaker grille and indicator LEDs. Put the screen's contents in <see cref="Body"/>.</summary>
public partial class CrtBezel : Control
{
    public string Nameplate = "";
    public float Rim = 38f, Lip = 60f;
    public Color GlassColour = new(0.012f, 0.040f, 0.022f);
    public Color Glow = new(0.25f, 1f, 0.45f, 0.10f);
    /// <summary>label, colour, state (0 off, 1 on, 2 blinking)</summary>
    public readonly List<(string label, Color colour, Func<int> state)> Leds = new();
    public MarginContainer Body { get; private set; }

    StyleBoxFlat _well, _glass;
    GradientTexture2D _glow;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        _well = new StyleBoxFlat { BgColor = CrtSkin.Steel0, BorderColor = CrtSkin.Ink };
        _well.SetCornerRadiusAll(30); _well.SetBorderWidthAll(2);
        _well.BorderWidthBottom = 4;
        _glass = new StyleBoxFlat { BgColor = GlassColour, BorderColor = CrtSkin.Ink };
        _glass.SetCornerRadiusAll(22); _glass.SetBorderWidthAll(2);
        _glow = new GradientTexture2D
        {
            Gradient = new Gradient { Colors = new[] { Colors.White, new Color(1, 1, 1, 0) }, Offsets = new[] { 0f, 1f } },
            Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(1f, 0.5f), Width = 96, Height = 96,
        };
        Body = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        Body.SetAnchorsPreset(LayoutPreset.FullRect);
        Body.AddThemeConstantOverride("margin_left", (int)Rim + 24);
        Body.AddThemeConstantOverride("margin_right", (int)Rim + 24);
        Body.AddThemeConstantOverride("margin_top", (int)Rim + 18);
        Body.AddThemeConstantOverride("margin_bottom", (int)Lip + 18);
        AddChild(Body);
    }

    public Rect2 GlassRect => new(Rim, Rim, Size.X - 2 * Rim, Size.Y - Rim - Lip);

    public override void _Process(double delta) { if (IsVisibleInTree()) QueueRedraw(); }

    public override void _Draw()
    {
        var all = new Rect2(Vector2.Zero, Size);
        float w = Size.X, h = Size.Y;
        // casing
        DrawRect(all, CrtSkin.Steel2);
        DrawRect(new Rect2(0, 0, w, 4), CrtSkin.Steel4);
        DrawRect(new Rect2(0, 0, 4, h), CrtSkin.Steel4);
        DrawRect(new Rect2(0, h - 5, w, 5), CrtSkin.Steel0);
        DrawRect(new Rect2(w - 5, 0, 5, h), CrtSkin.Steel0);
        DrawRect(new Rect2(4, 4, w - 9, 2), CrtSkin.Steel3);
        DrawRect(all, CrtSkin.Ink, false, 2f);
        // lip seam
        float seam = h - Lip + 10f;
        DrawLine(new Vector2(8, seam), new Vector2(w - 8, seam), CrtSkin.Steel0, 2f);
        DrawLine(new Vector2(8, seam + 2), new Vector2(w - 8, seam + 2), CrtSkin.Steel4, 1f);
        // rivets: corners, and marching along the top and the lip
        float inset = Mathf.Min(Rim, 36f) * 0.45f;
        int n = Mathf.Max(1, Mathf.RoundToInt((w - 2 * inset) / 150f));
        for (int i = 0; i <= n; i++)
        {
            float x = Mathf.Lerp(inset, w - inset, i / (float)n);
            RivetAt(new Vector2(x, inset));
            RivetAt(new Vector2(x, h - 9f));
        }
        int m = Mathf.Max(1, Mathf.RoundToInt((h - Lip - 2 * inset) / 150f));
        for (int i = 1; i < m; i++)
        {
            float y = Mathf.Lerp(inset, h - Lip, i / (float)m);
            RivetAt(new Vector2(inset, y));
            RivetAt(new Vector2(w - inset, y));
        }
        // tube
        var g = GlassRect;
        DrawStyleBox(_well, g.Grow(9f));
        DrawStyleBox(_glass, g);
        DrawTextureRect(_glow, g.Grow(-6f), false, Glow);
        DrawColoredPolygon(new[] { g.Position + new Vector2(30, 6), g.Position + new Vector2(g.Size.X * 0.45f, 6), g.Position + new Vector2(g.Size.X * 0.25f, 34), g.Position + new Vector2(12, 34) },
            new Color(1, 1, 1, 0.022f));
        // lip: nameplate, grille, LEDs
        float mid = h - Lip / 2f + 8f;
        var plate = CrtSkin.Display;
        DrawString(plate, new Vector2(Rim + 9, mid + 6), Nameplate, HorizontalAlignment.Left, -1, 12, CrtSkin.Ink);
        DrawString(plate, new Vector2(Rim + 8, mid + 5), Nameplate, HorizontalAlignment.Left, -1, 12, CrtSkin.Steel6);
        for (int i = 0; i < 14; i++)
            DrawRect(new Rect2(w / 2f - 56 + i * 8, mid - 9, 3, 18), CrtSkin.Steel0);
        float x0 = w - Rim - 8;
        var mono = CrtSkin.Mono;
        bool blinkOn = Time.GetTicksMsec() % 800 < 460;
        for (int i = Leds.Count - 1; i >= 0; i--)
        {
            var (label, colour, state) = Leds[i];
            float tw = mono.GetStringSize(label, HorizontalAlignment.Left, -1, 11).X;
            x0 -= tw;
            DrawString(mono, new Vector2(x0, mid + 4), label, HorizontalAlignment.Left, -1, 11, CrtSkin.Steel5);
            x0 -= 14;
            int s = state?.Invoke() ?? 1;
            bool lit = s == 1 || (s == 2 && blinkOn);
            var c = new Vector2(x0, mid);
            DrawCircle(c, 6.5f, CrtSkin.Ink);
            DrawCircle(c, 5f, lit ? colour : colour.Darkened(0.78f));
            if (lit) { DrawCircle(c, 10f, new Color(colour, 0.16f)); DrawCircle(c + new Vector2(-1.5f, -1.5f), 1.4f, colour.Lightened(0.6f)); }
            x0 -= 22;
        }
    }

    void RivetAt(Vector2 p)
    {
        DrawCircle(p + new Vector2(1, 1.5f), 5f, CrtSkin.Ink);
        DrawCircle(p, 4.5f, CrtSkin.Steel4);
        DrawCircle(p + new Vector2(-1.2f, -1.2f), 1.6f, CrtSkin.Steel6);
    }
}
