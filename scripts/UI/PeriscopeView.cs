using System;
using System.Collections.Generic;
using Godot;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>What the periscope sees, painted at low resolution (the panel shows it at double size): ash plain, broken horizon,
/// falling ash, today's silhouettes, then the lens, reticle and grain. No image files.</summary>
public partial class PeriscopeView : Control
{
    public const int Res = 260;
    public Periscope Scope;
    const float Horizon = 146f, Mid = Res / 2f, PerDegree = Res / Periscope.FieldOfView;
    static readonly Color Sky = new("2a3324"), SkyLow = new("6b7a58"), Ash = new("39402f"), AshNear = new("1b2018"), Dark = new("10140f"), Haze = new("4e5a42"),
        Light = new("f2c45a"), Hot = new("e0503f"), Pale = new("cdbf9c");

    /// <summary>Every silhouette the data files may ask for.</summary>
    public static readonly Dictionary<string, Action<PeriscopeView, Vector2, float>> Shapes = new()
    {
        ["wreck"] = (v, p, t) => { v.Hull(p, 1f, 0.16f); v.Smoke(p + new Vector2(8, -14), t); },
        ["tank"] = (v, p, _) => v.Hull(p, 1f, 0f),
        ["tank_lit"] = (v, p, t) => { v.Hull(p, 1f, 0f); v.Lamp(p + new Vector2(-6, -9), Light, 0.6f + 0.4f * Mathf.Sin(t * 2f)); },
        ["lights"] = (v, p, t) => { for (int i = 0; i < 5; i++) v.Lamp(p + new Vector2(i * 9 - 18, -8 - i % 2 * 5), Light, Mathf.Sin(t * 1.3f + i * 2f) > -0.2f ? 1f : 0.1f); },
        ["figure"] = (v, p, _) => v.Person(p, 1.5f),
        ["crowd"] = (v, p, _) => { for (int i = 0; i < 9; i++) v.Person(p + new Vector2(i * 8 - 32, i * 5 % 7), 1f + i % 3 * 0.15f); },
        ["tower"] = (v, p, t) => { v.Mast(p, 58f); v.Lamp(p + new Vector2(0, -58), Hot, t % 2f < 0.3f ? 1f : 0.05f); },
        ["ship"] = (v, p, _) =>
        {
            v.DrawColoredPolygon(new[] { p + new Vector2(-46, 2), p + new Vector2(-40, -20), p + new Vector2(6, -34), p + new Vector2(44, -26), p + new Vector2(50, 2) }, Dark);
            v.DrawRect(new Rect2(p + new Vector2(-6, -44), new Vector2(20, 14)), Dark);
            for (int i = 0; i < 6; i++) v.DrawRect(new Rect2(p + new Vector2(-30 + i * 12, -15), new Vector2(4, 2)), Haze);
        },
        ["city"] = (v, p, _) => { for (int i = 0; i < 9; i++) v.DrawRect(new Rect2(p + new Vector2(i * 9 - 40, -12 - i * 37 % 29), new Vector2(7, 14 + i * 37 % 29)), Dark.Lerp(Haze, 0.35f)); },
        ["crosses"] = (v, p, _) =>
        {
            for (int i = 0; i < 7; i++)
            {
                var q = p + new Vector2(i * 11 - 33, i % 3 * 4);
                v.DrawRect(new Rect2(q + new Vector2(-1, -14), new Vector2(2, 15)), Dark);
                v.DrawRect(new Rect2(q + new Vector2(-4, -11), new Vector2(8, 2)), Dark);
            }
        },
        ["flare"] = (v, p, t) => { var f = p + new Vector2(Mathf.Sin(t) * 3f, -52 + t * 3f % 26f); v.DrawLine(f, f + new Vector2(3, -22), new Color(Haze, 0.8f), 2f); v.Lamp(f, Hot, 1f); },
        ["convoy"] = (v, p, _) => { for (int i = 0; i < 4; i++) v.Hull(p + new Vector2(i * 24 - 36, i % 2 * 2), 0.42f, 0f); },
        ["door"] = (v, p, _) => { v.DrawRect(new Rect2(p + new Vector2(-10, -30), new Vector2(20, 32)), Dark); v.DrawRect(new Rect2(p + new Vector2(-7, -27), new Vector2(14, 29)), Pale); v.Person(p + new Vector2(0, 1), 0.9f); },
        ["walker"] = (v, p, t) =>
        {
            float s = Mathf.Sin(t * 0.7f) * 4f;
            v.DrawColoredPolygon(new[] { p + new Vector2(-16, -46), p + new Vector2(12, -50), p + new Vector2(18, -34), p + new Vector2(-12, -30) }, Dark);
            foreach (float x in new[] { -12f, -3f, 6f, 14f }) { v.DrawLine(p + new Vector2(x, -32), p + new Vector2(x * 1.8f + s, -14), Dark, 3f); v.DrawLine(p + new Vector2(x * 1.8f + s, -14), p + new Vector2(x * 1.3f, 3), Dark, 2f); }
        },
        ["tracks"] = (v, p, _) => { foreach (float x in new[] { -9f, 9f }) v.DrawPolyline(new[] { p + new Vector2(x * 0.3f, 1), p + new Vector2(x, 26), p + new Vector2(x * 3f, 74) }, Dark, 3f); },
        ["eye"] = (v, p, t) => { v.DrawCircle(p + new Vector2(0, -20), 17f, Dark); v.DrawCircle(p + new Vector2(0, -20), 11f, AshNear); if (t % 5f > 0.2f) v.Lamp(p + new Vector2(0, -20), Pale, 0.8f); },
        ["empty"] = (v, p, t) => v.DrawLine(p + new Vector2(-14, 0), p + new Vector2(14, 0), new Color(Haze, 0.4f + 0.2f * Mathf.Sin(t)), 1f),
    };

    void Hull(Vector2 p, float s, float tilt)
    {
        DrawSetTransform(p, tilt, new Vector2(s, s));
        DrawColoredPolygon(new Vector2[] { new(-26, 0), new(-28, -8), new(-18, -14), new(20, -14), new(28, -7), new(25, 1) }, Dark);
        DrawColoredPolygon(new Vector2[] { new(-10, -13), new(-7, -22), new(10, -22), new(13, -13) }, Dark);
        DrawLine(new Vector2(10, -18), new Vector2(38, -21), Dark, 3f);
        for (int i = 0; i < 6; i++) DrawCircle(new Vector2(-20 + i * 8, 0), 4f, AshNear);
        DrawSetTransform(Vector2.Zero);
    }

    void Person(Vector2 p, float s)
    {
        DrawRect(new Rect2(p + new Vector2(-2, -11) * s, new Vector2(4, 7) * s), Dark);
        DrawRect(new Rect2(p + new Vector2(-2, -4) * s, new Vector2(1.5f, 5) * s), Dark);
        DrawRect(new Rect2(p + new Vector2(0.5f, -4) * s, new Vector2(1.5f, 5) * s), Dark);
        DrawCircle(p + new Vector2(0, -13) * s, 2f * s, Dark);
    }

    void Mast(Vector2 p, float h)
    {
        DrawLine(p + new Vector2(-7, 0), p + new Vector2(0, -h), Dark, 2f);
        DrawLine(p + new Vector2(7, 0), p + new Vector2(0, -h), Dark, 2f);
        for (int i = 1; i < 6; i++) { float w = 7f * (1f - i / 6f); DrawLine(p + new Vector2(-w, -h * i / 6f), p + new Vector2(w, -h * i / 6f), Dark, 1f); }
    }

    void Lamp(Vector2 p, Color c, float a)
    {
        DrawCircle(p, 6f, new Color(c, 0.18f * a));
        DrawCircle(p, 2f, new Color(c, a));
    }

    void Smoke(Vector2 p, float t)
    {
        for (int i = 0; i < 6; i++) DrawCircle(p + new Vector2(i * 4 + Mathf.Sin(t + i) * 2f, -i * 8), 3f + i, new Color(0.08f, 0.09f, 0.07f, 0.5f - i * 0.07f));
    }

    readonly RandomNumberGenerator _rng = new();

    public override void _Ready() { Size = new Vector2(Res, Res); MouseFilter = MouseFilterEnum.Ignore; }
    public override void _Process(double delta) => QueueRedraw();

    static float Ridge(float deg) => 9f * Mathf.Sin(Mathf.DegToRad(deg * 3f)) + 6f * Mathf.Sin(Mathf.DegToRad(deg * 7f + 40f)) + 4f * Mathf.Sin(Mathf.DegToRad(deg * 19f));

    public override void _Draw()
    {
        float t = Time.GetTicksMsec() / 1000f;
        DrawRect(new Rect2(0, 0, Res, Res), CrtSkin.Ink);
        if (Scope == null || !Scope.Raised)
        {
            Lens(t, false);
            return;
        }
        for (int y = 0; y < (int)Horizon; y += 4) DrawRect(new Rect2(0, y, Res, 4), Sky.Lerp(SkyLow, Mathf.Pow(y / Horizon, 2f)));
        for (int y = (int)Horizon; y < Res; y += 4) DrawRect(new Rect2(0, y, Res, 4), Ash.Lerp(AshNear, (y - Horizon) / (Res - Horizon)));
        for (int x = 0; x < Res; x += 3)
        {
            float deg = Scope.Bearing + (x - Mid) / PerDegree;
            float h = Mathf.Max(1f, 6f + Ridge(deg));
            DrawRect(new Rect2(x, Horizon - h, 3, h + 1), Haze.Lerp(Dark, 0.3f));
            int slot = Mathf.FloorToInt(deg / 4f);
            if ((slot * 7919 & 31) < 6) DrawRect(new Rect2(x, Horizon - h - (slot * 31 & 15), 3, (slot * 31 & 15) + 2), Haze.Lerp(Dark, 0.55f));
        }
        foreach (var f in Scope.Visible())
        {
            float x = Mid + Periscope.Off(f.Bearing, Scope.Bearing) * PerDegree;
            if (x < -70 || x > Res + 70) continue;
            if (Shapes.TryGetValue(f.What.Shape, out var paint)) paint(this, new Vector2(Mathf.Round(x), Horizon + 6), t);
        }
        for (int i = 0; i < 46; i++) // falling ash
        {
            float x = Mathf.PosMod(i * 53.7f - Scope.Bearing * PerDegree * 0.6f + t * (6 + i % 5), Res), y = Mathf.PosMod(i * 31.3f + t * (9 + i % 7 * 3), Res);
            DrawRect(new Rect2(Mathf.Floor(x), Mathf.Floor(y), 1 + i % 2, 1), new Color(Pale, 0.35f));
        }
        Lens(t, true);
    }

    void Lens(float t, bool live)
    {
        var c = new Vector2(Mid, Mid);
        const float r = 118f;
        if (live)
        {
            for (int i = 0; i < 420; i++) DrawRect(new Rect2(_rng.RandiRange(0, Res), _rng.RandiRange(0, Res), 1, 1), new Color(0.7f, 0.9f, 0.6f, _rng.RandfRange(0.03f, 0.2f)));
            float band = Mathf.PosMod(t * 40f, Res);
            DrawRect(new Rect2(0, band, Res, 10), new Color(0.6f, 0.9f, 0.6f, 0.05f));
            var line = new Color(CrtSkin.Crt3, 0.65f);
            foreach (var (a, b) in new[] { (-r, -14f), (14f, r) })
            {
                DrawLine(c + new Vector2(a, 0), c + new Vector2(b, 0), line, 1f);
                DrawLine(c + new Vector2(0, a), c + new Vector2(0, b), line, 1f);
            }
            for (int d = -20; d <= 20; d += 5) if (d != 0) DrawLine(c + new Vector2(d * PerDegree, -4), c + new Vector2(d * PerDegree, 4), line, 1f);
            DrawArc(c, Periscope.OnTarget * PerDegree, 0, Mathf.Tau, 40, new Color(line, 0.35f), 1f);
            if (Scope.Focus > 0f) DrawArc(c, Periscope.OnTarget * PerDegree, -Mathf.Pi / 2f, -Mathf.Pi / 2f + Mathf.Tau * Scope.Focus, 40, Light, 2f);
        }
        else DrawCircle(c, r, new Color("070a07"));
        DrawArc(c, r - 9f, 0, Mathf.Tau, 72, new Color(0, 0, 0, 0.35f), 20f);
        DrawArc(c, r + 70f, 0, Mathf.Tau, 96, CrtSkin.Ink, 140f);
        DrawArc(c, r + 3f, 0, Mathf.Tau, 96, CrtSkin.Steel3, 5f);
        DrawArc(c, r + 6f, 0, Mathf.Tau, 96, CrtSkin.Steel1, 2f);
        for (int i = 0; i < 12; i++) DrawCircle(c + Vector2.FromAngle(i * Mathf.Tau / 12f) * (r + 4f), 1.6f, CrtSkin.Steel6);
    }
}
