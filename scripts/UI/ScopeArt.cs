using System;
using System.Collections.Generic;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>One silhouette in the glass. `File` = its picture in assets/art/scope ("" = painted in code), `Scale` = its size at range 0,
/// `Echo` = whether the radar gets anything back from it, `Sunk` = how many rows of it are under the ground (at size 1), `Over` = lamps, smoke and the like, painted on top (foot of the shape, scale, time).</summary>
public sealed record ScopeShape(string File, float Scale, bool Echo, Action<CanvasItem, Vector2, float, float> Over = null, float Sunk = 5f);

/// <summary>The ground a shape is planted in: the landscape strip, and how far the glass is turned along it.</summary>
public readonly record struct Soil(Texture2D Picture, float Left);

/// <summary>Every silhouette the data may ask for, and how it is drawn standing in the haze.</summary>
public static class ScopeArt
{
    /// <summary>Where feet stand in the glass at range 100 and at range 0. tools/make_scope.py lays open ground under every row from FootFar down.</summary>
    public const float FootFar = 168f, FootNear = 202f;
    public static float Foot(float range) => Mathf.Lerp(FootNear, FootFar, Mathf.Clamp(range / 100f, 0f, 1f));
    /// <summary>The highest the earth is heaped round anything, above its feet.</summary>
    public const float Heap = 7f;
    static Soil _soil;
    /// <summary>How badly the air tears whatever is painted next (0 = whole), and the time it is torn at. PeriscopeView sets it for a contact seen
    /// through interference; ScopeDread for the things only bad air shows.</summary>
    public static float Tear, TearTime;

    static readonly Color Amber = new("f2c45a"), Red = new("e0503f"), Pale = new("cdbf9c"), Soot = new("0b0d0a");

    public static readonly Dictionary<string, ScopeShape> Shapes = new()
    {
        ["wreck"] = new("s_wreck", 1f, true, (c, p, s, t) => Smoke(c, p + new Vector2(14, -92) * s, t, s)),
        ["tank"] = new("s_titan", 1.1f, true),
        ["tank_lit"] = new("s_titan", 1.1f, true, (c, p, s, t) => Lamp(c, p + new Vector2(-6, -118) * s, Amber, 0.5f + 0.5f * Mathf.Sin(t * 2f), s)),
        ["lights"] = new("", 1f, false, (c, p, s, t) => { for (int i = 0; i < 7; i++) Post(c, p + new Vector2(i * 17 - 52, 0) * s, (18 + i * 5 % 13) * s); for (int i = 0; i < 7; i++) Lamp(c, p + new Vector2(i * 17 - 52, -18 - i * 5 % 13) * s, Amber, Mathf.Sin(t * 1.3f + i * 2f) > -0.2f ? 1f : 0.08f, s); }),
        ["figure"] = new("s_figure", 0.72f, false),
        ["suit"] = new("s_suit", 0.62f, false),
        ["crowd"] = new("s_crowd", 0.7f, false),
        ["tower"] = new("s_tower", 1.15f, true, (c, p, s, t) => Lamp(c, p + new Vector2(0, -186) * s, Red, t % 2.4f < 0.4f ? 1f : 0.05f, s * 1.4f)),
        ["ship"] = new("s_lander", 1.15f, true, Sunk: 9f),
        ["city"] = new("s_city", 1.15f, true, (c, p, s, t) => { if (t % 11f > 1.5f) Lamp(c, p + new Vector2(-61, -44) * s, Amber, 0.7f, s * 0.5f); }),
        ["crosses"] = new("s_crosses", 1f, true, Sunk: 7f),
        ["flare"] = new("", 1f, false, (c, p, s, t) =>
        {
            var f = p + new Vector2(Mathf.Sin(t) * 5f, -110 + t * 3f % 50f) * s;
            c.DrawLine(f, p, new Color(Pale, 0.16f), 2f); // its smoke still leads down to where it was fired from
            c.DrawCircle(p, 9f * s, new Color(Red, 0.10f));
            Lamp(c, f, Red, 0.8f + 0.2f * Mathf.Sin(t * 19f), s * 2.2f);
        }),
        ["convoy"] = new("", 1f, true, (c, p, s, t) => { for (int i = 0; i < 4; i++) Stand(c, "s_titan", p + new Vector2(i * 54 - 82, i % 2 * 3) * s, 0.42f * s, Colors.White); }),
        ["door"] = new("s_door", 0.9f, false),
        ["walker"] = new("s_stilt", 1f, true, (c, p, s, t) => Lamp(c, p + new Vector2(-18, -196) * s, Amber, t % 7f > 0.3f ? 0.6f : 0f, s * 0.6f)),
        ["tracks"] = new("", 1f, false, (c, p, s, t) =>
        {
            for (int i = 0; i < 7; i++) { float k = 1f + i * 0.55f; c.DrawColoredPolygon(Print(p + new Vector2((i % 2 == 0 ? -9 : 9) * k, i * 7f * k), 4.2f * k), new Color(Soot, 0.75f)); }
        }),
        ["eye"] = new("s_eye", 0.72f, true, (c, p, s, t) => { if (t % 6f < 0.18f) c.DrawCircle(p + new Vector2(0, -88) * s, 30f * s, Soot); }, 14f),
        ["empty"] = new("", 1f, false, (c, p, s, t) => { for (int i = 0; i < 5; i++) c.DrawLine(p + new Vector2(-30 + i * 14 + t * 2f % 14f, 10 + i % 2) * s, p + new Vector2(-24 + i * 14 + t * 2f % 14f, 10 + i % 2) * s, new Color(Soot, 0.5f), 2f); }),
        ["oldtank"] = new("s_btank", 0.72f, true),
        ["guns"] = new("s_guns", 0.8f, true, Sunk: 6f),
        ["face"] = new("s_face", 1.1f, false, Sunk: 8f),
        ["crane"] = new("s_crane", 1.2f, true),
        ["hand"] = new("s_hand", 1.15f, true, Sunk: 24f),
        // ---------- targets ----------
        ["hunter"] = new("s_hunter", 0.95f, true, (c, p, s, t) => Lamp(c, p + new Vector2(-8, -98) * s, Red, t % 1.7f < 0.9f ? 1f : 0.2f, s)),
        ["swarm"] = new("s_swarm", 0.85f, true, (c, p, s, t) => Dust(c, p, t, s)),
        ["mass"] = new("s_mass", 1.25f, true, Sunk: 26f),
        ["enemy"] = new("s_enemy", 1f, true),
        ["siege"] = new("s_siege2", 1.25f, true, (c, p, s, t) => Smoke(c, p + new Vector2(8, -150) * s, t, s)),
        ["pack"] = new("s_pack", 0.8f, true),
        ["ladders"] = new("s_ladders", 0.9f, true, (c, p, s, t) => Dust(c, p, t, s)),
        ["hulk"] = new("s_target", 1.1f, true),
        // ---------- the descent (v0.29) ----------
        ["sister"] = new("s_sister", 1.05f, true),
        ["ladle"] = new("s_ladle", 1f, true, (c, p, s, t) => Lamp(c, p + new Vector2(0, -52) * s, Amber, 0.55f + 0.3f * Mathf.Sin(t * 0.9f), s * 1.6f)),
        ["cast"] = new("s_cast", 1f, true),
        ["horns"] = new("s_horns", 0.95f, true),
        ["pump"] = new("s_pump", 0.95f, true, (c, p, s, t) => Smoke(c, p + new Vector2(20, -120) * s, t, s)),
        ["rack"] = new("s_rack", 1f, true, (c, p, s, t) => Lamp(c, p + new Vector2(0, -150) * s, Red, t % 5.2f < 0.25f ? 0.9f : 0.06f, s * 0.7f)),
        ["rows"] = new("s_units", 1f, true),
        ["strider"] = new("s_strider", 0.95f, true, (c, p, s, t) => Lamp(c, p + new Vector2(-4, -112) * s, Amber, t % 3.1f < 1.2f ? 0.8f : 0.1f, s * 0.7f)),
        ["core"] = new("s_core", 1.05f, true, (c, p, s, t) => Lamp(c, p + new Vector2(0, -96) * s, Pale, 0.35f + 0.25f * Mathf.Sin(t * 0.5f), s * 2f)),
        ["printer"] = new("s_printer", 0.85f, false),
        // v0.30: Hel
        ["rogue"] = new("s_rogue", 1.05f, true, (c, p, s, t) => Lamp(c, p + new Vector2(-10, -96) * s, new Color("8be08a"), 0.5f + 0.4f * Mathf.Sin(t * 1.3f), s * 0.8f)),
        ["battery"] = new("s_battery", 1.05f, true, (c, p, s, t) => Smoke(c, p + new Vector2(-70, -110) * s, t, s)),
        ["drowned"] = new("s_drowned", 1f, true, Sunk: 10f),
        ["copy"] = new("s_copy", 1f, true),
        ["cairn"] = new("s_cairn", 0.6f, false),
        ["mired"] = new("s_mired", 0.55f, false, (c, p, s, t) => Lamp(c, p + new Vector2(8, -138) * s, Amber, 0.6f + 0.2f * Mathf.Sin(t * 0.7f), s * 0.6f), 6f),
        ["aid"] = new("s_aid", 0.7f, true, (c, p, s, t) => Lamp(c, p + new Vector2(-40, -100) * s, Red, 0.75f, s * 0.5f)),
        // v0.31: the four countries of circles III and VIII
        ["vat"] = new("s_vat", 1.1f, true, (c, p, s, t) => Smoke(c, p + new Vector2(6, -130) * s, t, s)),
        ["diners"] = new("s_diners", 0.75f, false),
        ["press"] = new("s_press", 0.95f, true),
        ["rig"] = new("s_rig", 0.8f, true, Sunk: 4f),
        ["heap"] = new("s_heap", 1f, true, Sunk: 7f),
        ["coats"] = new("s_coats", 0.6f, false),
        ["shear"] = new("s_shear", 0.9f, true),
        ["board"] = new("s_board", 1.1f, true),
    };

    /// <summary>How big a shape looks at a range, against its size at arm's length.</summary>
    public static float Near(float range) => Mathf.Lerp(1.3f, 0.5f, Mathf.Clamp(range / 100f, 0f, 1f));

    public static void Draw(CanvasItem c, string shape, Vector2 foot, float range, float t, Soil soil)
    {
        if (!Shapes.TryGetValue(shape, out var s)) return;
        _soil = soil;
        float k = s.Scale * Near(range), haze = Mathf.Clamp(range / 130f, 0f, 0.75f);
        if (s.File != "") Stand(c, s.File, foot, k, new Color(1f, 1f, 1f, 1f - haze * 0.18f), s.Sunk);
        s.Over?.Invoke(c, foot, k, t);
    }

    /// <summary>A picture half lost in the haze, planted like everything else.</summary>
    public static void Ghostly(CanvasItem c, string file, Vector2 foot, float k, float a, Soil soil) { _soil = soil; Stand(c, file, foot, k, new Color(1f, 1f, 1f, a)); }

    /// <summary>Where a picture stands: its lowest rows go under the ground at its feet.</summary>
    public static Rect2 Box(string file, Vector2 foot, float k, float sunk)
    {
        var size = (Art.Tex("scope/" + file).GetSize() * k).Round();
        return new Rect2(Mathf.Round(foot.X - size.X / 2f), Mathf.Round(foot.Y + sunk * k) - size.Y, size);
    }

    static void Stand(CanvasItem c, string file, Vector2 foot, float k, Color tint, float sunk = 5f)
    {
        var box = Box(file, foot, k, sunk);
        for (int i = 3; i > 0; i--) c.DrawColoredPolygon(Flat(foot + new Vector2(box.Size.X * 0.05f, 2f), box.Size.X * (0.40f + i * 0.06f), 3f + i * 2f * k), new Color(Soot, 0.20f)); // the shadow it throws
        if (Tear > 0f) Bands(c, Art.Tex("scope/" + file), box, tint);
        else c.DrawTextureRect(Art.Tex("scope/" + file), box, false, tint);
        Bury(c, box, foot.Y, k);
    }

    /// <summary>A picture that will not hold still: painted strip by strip, some strips knocked sideways, some not there at all for a moment.
    /// Each strip keeps its own slow clock, so it shivers; it never blinks.</summary>
    static void Bands(CanvasItem c, Texture2D tex, Rect2 box, Color tint)
    {
        const float band = 4f;
        var size = tex.GetSize();
        int tick = Mathf.FloorToInt(TearTime * 6f);
        for (float y = 0; y < box.Size.Y; y += band)
        {
            int row = (int)(y / band);
            uint h = (uint)(row * 73856093 ^ (tick / (2 + row % 3) + row) * 19349663);
            h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
            if (h % 100 < Tear * 24f) continue;
            float shift = h % 8 < 3 ? ((h >> 5) % 9 - 4f) * Tear * 1.5f : 0f, high = Mathf.Min(band, box.Size.Y - y);
            c.DrawTextureRectRegion(tex, new Rect2(box.Position.X + Mathf.Round(shift), box.Position.Y + y, box.Size.X, high), new Rect2(0, y / box.Size.Y * size.Y, size.X, high / box.Size.Y * size.Y), tint);
        }
    }

    /// <summary>One of the shapes only bad air shows: far off, torn, and planted in the ground like everything else.</summary>
    public static void Dread(CanvasItem c, DreadShape d, Vector2 foot, float k, float a, float tear, float t, Soil soil)
    {
        (_soil, Tear, TearTime) = (soil, tear, t);
        Stand(c, d.File, foot, k, new Color(1f, 1f, 1f, a), d.Sunk);
        Tear = 0f;
    }

    /// <summary>The country's own ground closes over the feet: a ragged bank of it, higher in the middle, painted from the landscape itself.</summary>
    static void Bury(CanvasItem c, Rect2 box, float footY, float k)
    {
        if (_soil.Picture == null) return;
        const int step = 3;
        for (float x = Mathf.Round(box.Position.X) - 6f; x < box.End.X + 6f; x += step)
        {
            float along = Mathf.PosMod(_soil.Left + x, _soil.Picture.GetWidth());
            float top = Mathf.Round(footY - Bank(along) * Mathf.Min(1f, k)), low = Mathf.Max(box.End.Y, footY) + 2f;
            c.DrawTextureRectRegion(_soil.Picture, new Rect2(x, top, step, low - top), new Rect2(along, top, step, low - top));
            c.DrawRect(new Rect2(x, top, step, 1), new Color(Soot, 0.65f));
        }
    }

    /// <summary>How high the earth is heaped at a place along the horizon. Tied to the place, so it does not crawl when the glass turns.</summary>
    public static float Bank(float along)
    {
        float a = Mathf.Floor(along / 3f);
        return Mathf.Clamp(3f + 2f * Mathf.Sin(a * 0.55f) + 1.4f * Mathf.Sin(a * 1.7f + 2f), 0f, Heap);
    }

    static Vector2[] Flat(Vector2 at, float rx, float ry)
    {
        var p = new Vector2[16];
        for (int i = 0; i < p.Length; i++) p[i] = at + Vector2.FromAngle(i * Mathf.Tau / p.Length) * new Vector2(rx, ry);
        return p;
    }

    static void Post(CanvasItem c, Vector2 foot, float high)
    {
        c.DrawCircle(foot, 3f, new Color(Soot, 0.4f));
        c.DrawLine(foot, foot - new Vector2(0, high), new Color(Soot, 0.8f), 1.5f);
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
