using System;
using System.Collections.Generic;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>One silhouette in the glass. `File` = its picture in assets/art/scope ("" = painted in code), `Scale` = its size at range 0,
/// `Echo` = whether the radar gets anything back from it, `Over` = lamps, smoke and the like, painted on top (foot of the shape, scale, time).</summary>
public sealed record ScopeShape(string File, float Scale, bool Echo, Action<CanvasItem, Vector2, float, float> Over = null);

/// <summary>Every silhouette the data may ask for, and how it is drawn standing in the haze.</summary>
public static class ScopeArt
{
    static readonly Color Amber = new("f2c45a"), Red = new("e0503f"), Pale = new("cdbf9c"), Soot = new("0b0d0a");

    public static readonly Dictionary<string, ScopeShape> Shapes = new()
    {
        ["wreck"] = new("s_wreck", 1f, true, (c, p, s, t) => Smoke(c, p + new Vector2(14, -92) * s, t, s)),
        ["tank"] = new("s_titan", 1.1f, true),
        ["tank_lit"] = new("s_titan", 1.1f, true, (c, p, s, t) => Lamp(c, p + new Vector2(-6, -118) * s, Amber, 0.5f + 0.5f * Mathf.Sin(t * 2f), s)),
        ["lights"] = new("", 1f, false, (c, p, s, t) => { for (int i = 0; i < 7; i++) Lamp(c, p + new Vector2(i * 17 - 52, -18 - i * 5 % 13) * s, Amber, Mathf.Sin(t * 1.3f + i * 2f) > -0.2f ? 1f : 0.08f, s); }),
        ["figure"] = new("s_figure", 0.72f, false),
        ["suit"] = new("s_suit", 0.62f, false),
        ["crowd"] = new("s_crowd", 0.7f, false),
        ["tower"] = new("s_tower", 1.15f, true, (c, p, s, t) => Lamp(c, p + new Vector2(0, -186) * s, Red, t % 2.4f < 0.4f ? 1f : 0.05f, s * 1.4f)),
        ["ship"] = new("s_lander", 1.15f, true),
        ["city"] = new("s_city", 1.15f, true, (c, p, s, t) => { if (t % 11f > 1.5f) Lamp(c, p + new Vector2(-61, -44) * s, Amber, 0.7f, s * 0.5f); }),
        ["crosses"] = new("s_crosses", 0.9f, true),
        ["flare"] = new("", 1f, false, (c, p, s, t) =>
        {
            var f = p + new Vector2(Mathf.Sin(t) * 5f, -110 + t * 3f % 50f) * s;
            c.DrawLine(f, f + new Vector2(5, -46) * s, new Color(Pale, 0.25f), 3f);
            Lamp(c, f, Red, 0.8f + 0.2f * Mathf.Sin(t * 19f), s * 2.2f);
        }),
        ["convoy"] = new("", 1f, true, (c, p, s, t) => { for (int i = 0; i < 4; i++) Stand(c, "s_titan", p + new Vector2(i * 54 - 82, i % 2 * 3) * s, 0.42f * s, Colors.White); }),
        ["door"] = new("s_door", 0.9f, false),
        ["walker"] = new("s_stilt", 1f, true, (c, p, s, t) => Lamp(c, p + new Vector2(-18, -196) * s, Amber, t % 7f > 0.3f ? 0.6f : 0f, s * 0.6f)),
        ["tracks"] = new("", 1f, false, (c, p, s, t) =>
        {
            for (int i = 0; i < 7; i++) { float k = 1f + i * 0.55f; c.DrawColoredPolygon(Print(p + new Vector2((i % 2 == 0 ? -9 : 9) * k, i * 7f * k), 4.2f * k), new Color(Soot, 0.75f)); }
        }),
        ["eye"] = new("s_eye", 0.72f, true, (c, p, s, t) => { if (t % 6f < 0.18f) c.DrawCircle(p + new Vector2(0, -100) * s, 30f * s, Soot); }),
        ["empty"] = new("", 1f, false, (c, p, s, t) => { for (int i = 0; i < 5; i++) c.DrawLine(p + new Vector2(-30 + i * 14 + t * 2f % 14f, 10 + i % 2) * s, p + new Vector2(-24 + i * 14 + t * 2f % 14f, 10 + i % 2) * s, new Color(Soot, 0.5f), 2f); }),
        ["oldtank"] = new("s_btank", 0.72f, true),
        ["guns"] = new("s_guns", 0.7f, true),
        ["face"] = new("s_face", 1.3f, false),
        ["crane"] = new("s_crane", 1.2f, true),
        ["hand"] = new("s_hand", 1.2f, true),
        // ---------- targets ----------
        ["hunter"] = new("s_hunter", 0.95f, true, (c, p, s, t) => Lamp(c, p + new Vector2(-8, -98) * s, Red, t % 1.7f < 0.9f ? 1f : 0.2f, s)),
        ["swarm"] = new("s_swarm", 0.85f, true, (c, p, s, t) => Dust(c, p, t, s)),
        ["mass"] = new("s_mass", 1.25f, true),
        ["enemy"] = new("s_enemy", 1f, true),
        ["siege"] = new("s_siege2", 1.25f, true, (c, p, s, t) => Smoke(c, p + new Vector2(8, -150) * s, t, s)),
        ["pack"] = new("s_pack", 0.8f, true),
        ["ladders"] = new("s_ladders", 0.9f, true, (c, p, s, t) => Dust(c, p, t, s)),
        ["hulk"] = new("s_target", 1.1f, true),
    };

    /// <summary>How big a shape looks at a range, against its size at arm's length.</summary>
    public static float Near(float range) => Mathf.Lerp(1.3f, 0.5f, Mathf.Clamp(range / 100f, 0f, 1f));

    public static void Draw(CanvasItem c, string shape, Vector2 foot, float range, float t)
    {
        if (!Shapes.TryGetValue(shape, out var s)) return;
        float k = s.Scale * Near(range), haze = Mathf.Clamp(range / 130f, 0f, 0.75f);
        if (s.File != "") Stand(c, s.File, foot, k, new Color(1f, 1f, 1f, 1f - haze * 0.45f));
        s.Over?.Invoke(c, foot, k, t);
    }

    static void Stand(CanvasItem c, string file, Vector2 foot, float k, Color tint)
    {
        var tex = Art.Tex("scope/" + file);
        var size = (tex.GetSize() * k).Round();
        c.DrawTextureRect(tex, new Rect2((foot - new Vector2(size.X / 2f, size.Y - 3f * k)).Round(), size), false, tint);
    }

    static void Lamp(CanvasItem c, Vector2 p, Color col, float a, float s)
    {
        c.DrawCircle(p, 11f * s, new Color(col, 0.10f * a));
        c.DrawCircle(p, 6f * s, new Color(col, 0.20f * a));
        c.DrawCircle(p, 2.2f * s, new Color(col, a));
    }

    static void Smoke(CanvasItem c, Vector2 p, float t, float s)
    {
        for (int i = 0; i < 9; i++) c.DrawCircle(p + new Vector2(i * 6 + Mathf.Sin(t * 0.8f + i) * 3f, -i * 11) * s, (4f + i * 1.9f) * s, new Color(0.05f, 0.055f, 0.045f, 0.55f - i * 0.055f));
    }

    static void Dust(CanvasItem c, Vector2 p, float t, float s)
    {
        for (int i = 0; i < 8; i++) c.DrawCircle(p + new Vector2(i * 22 - 78 + Mathf.Sin(t * 1.4f + i * 2f) * 5f, 2 - i % 3 * 4) * s, (9f + i % 3 * 4) * s, new Color(0.42f, 0.42f, 0.33f, 0.20f));
    }

    static Vector2[] Print(Vector2 at, float r) => new[] { at + new Vector2(-r, 0), at + new Vector2(-r * 0.6f, -r * 0.5f), at + new Vector2(r * 0.6f, -r * 0.5f), at + new Vector2(r, 0), at + new Vector2(r * 0.6f, r * 0.55f), at + new Vector2(-r * 0.6f, r * 0.55f) };
}
