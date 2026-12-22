using System;
using Godot;
using IronCoffin.Core;
using IronCoffin.UI;

namespace IronCoffin.Phase2;

/// <summary>What the slit in the bow is showing.</summary>
public enum ScreenFeed { Shut, NoSignal, Wireframe, Thermal }

/// <summary>The forward viewing screen: an armoured slit across the bow of Deck 1 with a wide tube behind the shutters. It is not a window.
/// It draws what the hull's instruments believe is out there, so it knows exactly as much as the radar does and never more:
/// shut in Silent Running, snow while nobody works the radar, a wireframe of the ground ahead, and a heat smear when there is a contact.</summary>
public static class ForwardScreen
{
    // the picture in its own flat units; the canvas is skewed onto the wall when it is drawn
    const float W = (TankLayout.ScreenTo - TankLayout.ScreenFrom + 1) * 32f, H = 64f, Left = 12f, Top = 15f, Right = W - 12f, Bottom = 47f;
    static readonly Color Glass = new("06110a"), Dim = new("1f5a30"), Lit = new("3fa356"), Bright = new("8be08a"), Steel = new("363b3d"), SteelHigh = new("666c6a"), Dark = new("16181a"),
        Cold = new("2b3a48"), Warm = new("8a4726"), Hot = new("d9952e"), White = new("f2c45a"), Red = new("a52522");

    public static ScreenFeed Feed(TankSim s) => s.SilentRunning ? ScreenFeed.Shut : !s.RadarOnline ? ScreenFeed.NoSignal : s.Threat.Active ? ScreenFeed.Thermal : ScreenFeed.Wireframe;

    /// <summary>The two words burnt into the glass: what it is showing (left pane) and what it makes of it (right pane).</summary>
    public static (string mode, string reading) Caption(TankSim s) => Feed(s) switch
    {
        ScreenFeed.Shut => ("SHUTTERS", "DOWN"),
        ScreenFeed.NoSignal => ("NO SIGNAL", "RADAR EMPTY"),
        ScreenFeed.Thermal => ("THERMAL", $"{s.Threat.Bearing:000} / {s.Threat.Distance:0}"),
        _ => ("WIREFRAME", "CLEAR"),
    };

    /// <summary>Where a bearing falls across the glass, 0 to 1. Dead ahead is the middle; what is behind the hull is pinned to the edge it is nearer.</summary>
    public static float Across(float bearing)
    {
        float off = Mathf.PosMod(bearing + 180f, 360f) - 180f;
        return Mathf.Clamp(0.5f + off / 180f, 0.06f, 0.94f);
    }

    public static void Draw(TankScene t)
    {
        var s = t.Sim;
        var feed = Feed(s);
        var corner = Iso.ToScreen(new Vector2(TankLayout.ScreenFrom - 0.5f, TankLayout.ScreenRow + 0.5f)) - new Vector2(0, H);
        t.DrawSetTransformMatrix(new Transform2D(new Vector2(1f, 0.5f), new Vector2(0f, 1f), corner)); // flat picture -> the plane of the bow wall
        Frame(t);
        Fill(t, Left, Top, Right, Bottom, Glass);
        if (feed == ScreenFeed.Shut) Shutters(t);
        else
        {
            if (feed != ScreenFeed.NoSignal) Ground(t, t.Anim, feed == ScreenFeed.Thermal);
            if (feed == ScreenFeed.Thermal) Contact(t, s.Threat, t.Anim);
            float snow = feed == ScreenFeed.NoSignal ? 1f : Mathf.Clamp((60f - s.Hull) / 100f, 0.04f, 0.5f); // a beaten hull has beaten sensors
            Snow(t, t.Anim, snow);
            for (float y = Top + 1f; y < Bottom; y += 3f) Fill(t, Left, y, Right, y + 1f, new Color(0f, 0f, 0f, 0.28f));
            var (mode, reading) = Caption(s);
            var ink = feed == ScreenFeed.Wireframe ? Lit : feed == ScreenFeed.Thermal ? White : Hot;
            Text(t, new Vector2(Left + 4f, Bottom - 3f), mode, ink);
            Text(t, new Vector2(Mathf.Lerp(Left, Right, 2f / 3f) + 5f, Bottom - 3f), reading, ink);
        }
        Slats(t, feed == ScreenFeed.Shut);
        t.DrawSetTransformMatrix(Transform2D.Identity);

        if (feed == ScreenFeed.Shut) return;
        var glow = feed == ScreenFeed.Thermal ? Hot : feed == ScreenFeed.NoSignal ? SteelHigh : Lit;
        float flicker = 0.055f + 0.015f * Mathf.Sin(t.Anim * 9f) * Mathf.Sin(t.Anim * 2.3f);
        for (int i = 0; i < 3; i++) // its light on the deck plates in front of it
        {
            float from = TankLayout.ScreenFrom - 0.4f - i * 0.3f, to = TankLayout.ScreenTo + 0.4f + i * 0.3f, y = TankLayout.ScreenRow + 0.5f;
            t.DrawColoredPolygon(new[] { Iso.ToScreen(new Vector2(from, y)), Iso.ToScreen(new Vector2(to, y)), Iso.ToScreen(new Vector2(to, y + 1f + i * 0.8f)), Iso.ToScreen(new Vector2(from, y + 1f + i * 0.8f)) }, new Color(glow, flicker));
        }
    }

    static void Fill(CanvasItem ci, float x0, float y0, float x1, float y1, Color c) => ci.DrawRect(new Rect2(x0, y0, x1 - x0, y1 - y0), c);

    static void Text(CanvasItem ci, Vector2 at, string text, Color c) => ci.DrawString(CrtSkin.Mono, at, text, HorizontalAlignment.Left, -1, 8, c);

    /// <summary>A thick visor: brow, sill, bolted cheeks and the rubber round the glass.</summary>
    static void Frame(CanvasItem ci)
    {
        Fill(ci, 1f, 5f, W - 1f, 58f, CrtSkin.Ink);
        Fill(ci, 3f, 7f, W - 3f, 56f, Steel);
        Fill(ci, 3f, 7f, W - 3f, 9f, SteelHigh);
        Fill(ci, 3f, 53f, W - 3f, 56f, Dark);
        for (int i = 0; i < 9; i++)
            foreach (float y in new[] { 11.5f, 51f })
            {
                ci.DrawCircle(new Vector2(9f + i * (W - 18f) / 8f, y), 1.7f, CrtSkin.Ink);
                ci.DrawCircle(new Vector2(9f + i * (W - 18f) / 8f, y - 0.5f), 1f, SteelHigh);
            }
        Fill(ci, Left - 3f, Top - 2f, Right + 3f, Bottom + 2f, CrtSkin.Ink);
    }

    /// <summary>The armoured louvres, folded to the edges of the slit while it is open.</summary>
    static void Slats(CanvasItem ci, bool shut)
    {
        if (shut) return;
        for (int i = 0; i < 6; i++)
        {
            float x = Left + (i + 0.5f) * (Right - Left) / 6f;
            Fill(ci, x - 13f, Top - 3f, x + 13f, Top + 1.5f, Dark);
            Fill(ci, x - 13f, Top - 3f, x + 13f, Top - 2f, SteelHigh);
            Fill(ci, x - 13f, Bottom - 0.5f, x + 13f, Bottom + 3f, Dark);
        }
        // two struts: the slit is three panes, not a picture window
        foreach (float k in new[] { 1f / 3f, 2f / 3f }) { float x = Mathf.Lerp(Left, Right, k); Fill(ci, x - 2.5f, Top - 1f, x + 2.5f, Bottom + 1f, CrtSkin.Ink); Fill(ci, x - 1.5f, Top - 1f, x + 0.5f, Bottom + 1f, Steel); }
    }

    static void Shutters(CanvasItem ci)
    {
        for (int i = 0; i < 4; i++)
        {
            float y = Top + i * (Bottom - Top) / 4f;
            Fill(ci, Left, y, Right, y + 7f, Steel.Darkened(0.25f));
            Fill(ci, Left, y, Right, y + 1f, SteelHigh.Darkened(0.2f));
        }
        Text(ci, new Vector2(Left + 52f, 33f), "SHUTTERS DOWN", Hot);
    }

    /// <summary>The ground ahead as the ranging set draws it: a grid sliding under the hull and a broken ridge line.</summary>
    static void Ground(CanvasItem ci, float time, bool thermal)
    {
        float horizon = Top + 13f, mid = (Left + Right) / 2f;
        Color grid = thermal ? Cold : Dim, ridge = thermal ? Warm : Bright;
        if (thermal) Fill(ci, Left, horizon, Right, Bottom, new Color(Cold, 0.35f));
        for (int i = -9; i <= 9; i++)
        {
            Vector2 a = new(mid + i * 9f, horizon), b = new(mid + i * 34f, Bottom);
            if (b.X < Left) b = a.Lerp(b, (a.X - Left) / (a.X - b.X));
            if (b.X > Right) b = a.Lerp(b, (Right - a.X) / (b.X - a.X));
            ci.DrawLine(a, b, new Color(grid, 0.8f), 1f);
        }
        for (int i = 0; i < 6; i++)
        {
            float k = Mathf.PosMod(i / 6f + time * 0.05f, 1f);
            float y = Mathf.Lerp(horizon, Bottom, k * k);
            ci.DrawLine(new Vector2(Left, y), new Vector2(Right, y), new Color(grid, 0.35f + 0.6f * k), 1f);
        }
        var crest = new Vector2[29];
        for (int i = 0; i < crest.Length; i++)
        {
            float x = i + Mathf.Floor(time * 0.6f);
            float h = 3.5f + 3.5f * Mathf.Sin(x * 0.7f) + 2.5f * Mathf.Sin(x * 1.9f + 1f) + 1.5f * Mathf.Sin(x * 4.1f);
            crest[i] = new Vector2(Mathf.Lerp(Left, Right, i / 28f), horizon - Mathf.Max(0f, h));
        }
        ci.DrawPolyline(crest, ridge, 1f);
        ci.DrawLine(new Vector2(mid - 5f, Top + 17f), new Vector2(mid + 5f, Top + 17f), ridge, 1f); // boresight
        ci.DrawLine(new Vector2(mid, Top + 14f), new Vector2(mid, Top + 20f), ridge, 1f);
    }

    /// <summary>A contact is only ever a smear of heat that grows as it comes: never a shape anyone could name.</summary>
    static void Contact(CanvasItem ci, Threat c, float time)
    {
        float near = 1f - Mathf.Clamp(c.Distance / 130f, 0f, 1f), r = 2.5f + 9f * near;
        var at = new Vector2(Mathf.Lerp(Left + 12f, Right - 12f, Across(c.Bearing)), Top + 12f + 5f * near);
        foreach (var (k, colour) in new[] { (1f, Red), (0.7f, Hot), (0.36f, White) })
            for (int i = 0; i < 4; i++)
            {
                float a = i * 1.9f + time * 0.8f;
                IsoDraw.DrawEllipse(ci, at + new Vector2(Mathf.Cos(a) * r * 0.45f, Mathf.Sin(a * 1.3f) * r * 0.25f), r * k, r * k * 0.8f, new Color(colour, 0.5f));
            }
        if (time % 0.9f > 0.6f) return;
        float b = r + 4f, y0 = Mathf.Max(Top + 1f, at.Y - b * 0.8f), y1 = Mathf.Min(Bottom - 9f, at.Y + b * 0.8f);
        ci.DrawPolyline(new[] { new Vector2(at.X - b, y0), new(at.X + b, y0), new(at.X + b, y1), new(at.X - b, y1), new(at.X - b, y0) }, White, 1f);
    }

    static void Snow(CanvasItem ci, float time, float amount)
    {
        var rng = new Random((int)(time * 14f));
        int n = (int)(170 * amount);
        for (int i = 0; i < n; i++)
        {
            float x = Left + (float)rng.NextDouble() * (Right - Left - 5f), y = Top + (float)rng.NextDouble() * (Bottom - Top - 1f);
            Fill(ci, x, y, x + 1f + rng.Next(4), y + 1f, new Color(i % 3 == 0 ? Bright : SteelHigh, 0.25f + 0.4f * (float)rng.NextDouble()));
        }
        if (amount < 0.3f) return;
        float roll = Top + Mathf.PosMod(time * 19f, Bottom - Top - 4f);
        Fill(ci, Left, roll, Right, roll + 4f, new Color(SteelHigh, 0.22f));
    }
}
