using Godot;

namespace IronCoffin.Core;

/// <summary>2:1 isometric diamond projection. Grid (x,y) tile centres sit at integer coordinates.</summary>
public static class Iso
{
    public const float TileW = 64f;
    public const float TileH = 32f;
    const float HalfW = TileW / 2f;
    const float HalfH = TileH / 2f;

    public static Vector2 ToScreen(Vector2 g) => new((g.X - g.Y) * HalfW, (g.X + g.Y) * HalfH);
    public static Vector2 ToScreen(Vector2I g) => ToScreen(new Vector2(g.X, g.Y));

    public static Vector2 ToGrid(Vector2 s)
    {
        float a = s.X / HalfW;
        float b = s.Y / HalfH;
        return new Vector2((a + b) / 2f, (b - a) / 2f);
    }

    public static Vector2I ToCell(Vector2 screen)
    {
        var g = ToGrid(screen);
        return new Vector2I(Mathf.RoundToInt(g.X), Mathf.RoundToInt(g.Y));
    }

    public static Vector2I Round(Vector2 g) => new(Mathf.RoundToInt(g.X), Mathf.RoundToInt(g.Y));

    /// <summary>Diamond corners (top, right, bottom, left) for a tile centred at screen point c, raised by lift pixels.</summary>
    public static Vector2[] Diamond(Vector2 c, float lift = 0f, float scale = 1f)
    {
        float w = HalfW * scale, h = HalfH * scale;
        c.Y -= lift;
        return new[] { c + new Vector2(0, -h), c + new Vector2(w, 0), c + new Vector2(0, h), c + new Vector2(-w, 0) };
    }
}
