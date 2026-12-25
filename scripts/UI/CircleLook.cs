using System;
using Godot;

namespace IronCoffin.UI;

/// <summary>How the map of one circle is drawn: the colour of its ground, the third kind of country between its roads, its landmark and the
/// rim round the glass. No two circles share a colour, a landmark or a rim. Above the tar and after the bottom the standing orders use the first.</summary>
public sealed record CircleLook(int Circle, Color Ground, Color Tint, string Filler, Action<CanvasItem, Vector2, Color, float> Rim)
{
    public string Landmark => $"map/mark_{Circle}";
    public static CircleLook Of(int layer) => All[Mathf.Clamp(layer, 1, 9) - 1];

    public static readonly CircleLook[] All =
    {
        new(1, new Color("23241f"), new Color("b9b8a6"), "canyon_peaks", Tally),
        new(2, new Color("1a1c26"), new Color("8f94b4"), "canyon_peaks", Rings),
        new(3, new Color("26231a"), new Color("c2b283"), "the_leavings", Teeth),
        new(4, new Color("2a1c14"), new Color("cf9468"), "canyon_peaks", Coins),
        new(5, new Color("12222a"), new Color("8fb9c4"), "salt_flats", Waves),
        new(6, new Color("1b2422"), new Color("8fb3a2"), "cable_roots", Arches),
        new(7, new Color("2b1512"), new Color("d9826a"), "canyon_peaks", Flames),
        new(8, new Color("29261f"), new Color("d3c9a8"), "salt_flats", Doubles),
        new(9, new Color("141416"), new Color("9a9aa6"), "dead_ground", Spokes),
    };

    // ---------- the nine rims ----------
    static void Along(Vector2 size, float step, Action<Vector2, Vector2> put)
    {
        for (float x = step; x < size.X - 4f; x += step) { put(new Vector2(x, 3f), Vector2.Down); put(new Vector2(x, size.Y - 3f), Vector2.Up); }
        for (float y = step; y < size.Y - 4f; y += step) { put(new Vector2(3f, y), Vector2.Right); put(new Vector2(size.X - 3f, y), Vector2.Left); }
    }

    /// <summary>LIMBO: days counted on a wall, four strokes and one across.</summary>
    static void Tally(CanvasItem ci, Vector2 size, Color c, float t)
    {
        int n = 0;
        Along(size, 9f, (p, d) => { if (++n % 6 < 4) ci.DrawLine(p, p + d * 9f, c, 1.5f); else if (n % 6 == 4) ci.DrawLine(p + d * 2f - d.Orthogonal().Abs() * 38f, p + d * 8f, c, 1.5f); });
    }

    /// <summary>ATTACHMENT: a beacon in each corner, calling.</summary>
    static void Rings(CanvasItem ci, Vector2 size, Color c, float t)
    {
        foreach (var k in new[] { Vector2.Zero, new Vector2(size.X, 0), new Vector2(0, size.Y), size })
            for (int r = 1; r <= 4; r++) ci.DrawArc(k, r * 13f + Mathf.PosMod(t * 5f, 13f), 0f, Mathf.Tau, 40, new Color(c, c.A * (1f - r * 0.2f)), 1.5f);
    }

    /// <summary>GLUTTONY: a mouth.</summary>
    static void Teeth(CanvasItem ci, Vector2 size, Color c, float t) =>
        Along(size, 18f, (p, d) => { var s = d.Orthogonal() * 7f; ci.DrawColoredPolygon(new[] { p - s, p + s, p + d * 11f }, new Color(c, c.A * 0.6f)); });

    /// <summary>GREED: coins laid edge to edge and counted.</summary>
    static void Coins(CanvasItem ci, Vector2 size, Color c, float t) =>
        Along(size, 14f, (p, d) => { ci.DrawArc(p + d * 5f, 5.5f, 0f, Mathf.Tau, 14, c, 1.5f); ci.DrawCircle(p + d * 5f, 1.6f, c); });

    /// <summary>WRATH: water that will not lie still.</summary>
    static void Waves(CanvasItem ci, Vector2 size, Color c, float t)
    {
        for (int k = 0; k < 3; k++)
            foreach (float y in new[] { 7f + k * 6f, size.Y - 7f - k * 6f })
            {
                var line = new Vector2[(int)(size.X / 6f) + 1];
                for (int i = 0; i < line.Length; i++) line[i] = new Vector2(i * 6f, y + 2.6f * Mathf.Sin(i * 0.7f + k * 1.4f + t * 0.8f));
                ci.DrawPolyline(line, new Color(c, c.A * (1f - k * 0.28f)), 1.5f);
            }
    }

    /// <summary>HERESY: the arches of the nave.</summary>
    static void Arches(CanvasItem ci, Vector2 size, Color c, float t)
    {
        for (float x = 0; x < size.X; x += 30f)
        {
            ci.DrawArc(new Vector2(x + 15f, 19f), 13f, Mathf.Pi, Mathf.Tau, 14, c, 1.5f);
            ci.DrawLine(new Vector2(x + 2f, 19f), new Vector2(x + 2f, 27f), c, 1.5f);
            ci.DrawLine(new Vector2(x + 15f, 6f), new Vector2(x + 15f, 0f), c, 1.5f);
        }
        ci.DrawLine(new Vector2(0, size.Y - 5f), new Vector2(size.X, size.Y - 5f), c, 1.5f);
    }

    /// <summary>VIOLENCE: a fire that has been fed for years.</summary>
    static void Flames(CanvasItem ci, Vector2 size, Color c, float t)
    {
        for (float x = 0; x < size.X; x += 13f)
        {
            float h = 12f + 7f * Mathf.Sin(x * 0.37f) + 3f * Mathf.Sin(t * 1.3f + x);
            ci.DrawColoredPolygon(new[] { new Vector2(x, size.Y), new Vector2(x + 13f, size.Y), new Vector2(x + 8f, size.Y - h) }, new Color(c, c.A * 0.55f));
            ci.DrawColoredPolygon(new[] { new Vector2(x, 0), new Vector2(x + 13f, 0), new Vector2(x + 5f, h * 0.45f) }, new Color(c, c.A * 0.35f));
        }
    }

    /// <summary>FRAUD: the frame has been drawn twice, and the two do not agree.</summary>
    static void Doubles(CanvasItem ci, Vector2 size, Color c, float t)
    {
        ci.DrawRect(new Rect2(new Vector2(6, 6), size - new Vector2(12, 12)), c, false, 1.5f);
        ci.DrawRect(new Rect2(new Vector2(11, 3), size - new Vector2(15, 14)), new Color(c, c.A * 0.55f), false, 1.5f);
        Along(size, 46f, (p, d) => ci.DrawLine(p, p + (d + d.Orthogonal() * 0.5f) * 12f, new Color(c, c.A * 0.55f), 1.5f));
    }

    /// <summary>TREACHERY: every line leads down to the same place.</summary>
    static void Spokes(CanvasItem ci, Vector2 size, Color c, float t)
    {
        var sump = new Vector2(size.X - 84f, size.Y / 2f);
        Along(size, 34f, (p, d) => ci.DrawLine(p, p.Lerp(sump, 0.13f), c, 1.5f));
    }
}
