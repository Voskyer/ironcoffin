using Godot;

namespace IronCoffin.Core;

/// <summary>Greybox drawing primitives: flat diamonds, extruded iso blocks, capsule crew, glowing markers.</summary>
public static class IsoDraw
{
    public static readonly Color Ink = new(0.02f, 0.02f, 0.02f);

    public static void Tile(CanvasItem ci, Vector2I cell, Color fill, bool grate = false)
    {
        var c = Iso.ToScreen(cell);
        var d = Iso.Diamond(c);
        ci.DrawColoredPolygon(d, fill);
        if (grate)
        {
            var line = fill.Darkened(0.35f);
            for (int i = 1; i < 4; i++)
            {
                float t = i / 4f;
                ci.DrawLine(d[0].Lerp(d[3], t), d[1].Lerp(d[2], t), line, 1f);
            }
        }
        ci.DrawPolyline(new[] { d[0], d[1], d[2], d[3], d[0] }, fill.Darkened(0.55f), 1f);
    }

    /// <summary>Extruded block over a rectangle of cells (x0..x1, y0..y1 inclusive), drawn as one iso prism.</summary>
    public static void Block(CanvasItem ci, Vector2I min, Vector2I max, float height, Color top, float inset = 0f)
    {
        var a = Iso.ToScreen(new Vector2(min.X - 0.5f + inset, min.Y - 0.5f + inset)); // back
        var b = Iso.ToScreen(new Vector2(max.X + 0.5f - inset, min.Y - 0.5f + inset)); // right
        var c = Iso.ToScreen(new Vector2(max.X + 0.5f - inset, max.Y + 0.5f - inset)); // front
        var d = Iso.ToScreen(new Vector2(min.X - 0.5f + inset, max.Y + 0.5f - inset)); // left
        var up = new Vector2(0, -height);
        var left = new[] { d, c, c + up, d + up };
        var right = new[] { c, b, b + up, c + up };
        var lid = new[] { a + up, b + up, c + up, d + up };
        ci.DrawColoredPolygon(left, top.Darkened(0.45f));
        ci.DrawColoredPolygon(right, top.Darkened(0.25f));
        ci.DrawColoredPolygon(lid, top);
        ci.DrawPolyline(new[] { d, c, b, b + up, a + up, d + up, d }, Ink, 2f);
        ci.DrawLine(c, c + up, Ink, 2f);
        ci.DrawLine(c + up, b + up, Ink, 1.5f);
        ci.DrawLine(c + up, d + up, Ink, 1.5f);
    }

    public static void Block(CanvasItem ci, Vector2I cell, float height, Color top, float inset = 0f) =>
        Block(ci, cell, cell, height, top, inset);

    /// <summary>Capsule/silhouette crew figure standing at continuous grid position g.</summary>
    public static void Capsule(CanvasItem ci, Vector2 g, Color body, float height = 34f, bool selected = false,
        bool slumped = false)
    {
        var feet = Iso.ToScreen(g);
        ci.DrawSetTransform(Vector2.Zero);
        DrawEllipse(ci, feet, 12f, 6f, new Color(0, 0, 0, 0.45f));
        if (selected)
            DrawEllipseRing(ci, feet, 17f, 8.5f, new Color(1f, 0.8f, 0.2f), 2.5f);
        if (slumped) height *= 0.55f;
        float r = 8f;
        var top = feet + new Vector2(0, -height + r);
        var bottom = feet + new Vector2(0, -r);
        ci.DrawRect(new Rect2(top.X - r, top.Y, 2 * r, bottom.Y - top.Y), body);
        ci.DrawCircle(top, r, body);
        ci.DrawCircle(bottom, r, body);
        // ink outline
        ci.DrawArc(top, r, Mathf.Pi, Mathf.Tau, 12, Ink, 2f);
        ci.DrawArc(bottom, r, 0, Mathf.Pi, 12, Ink, 2f);
        ci.DrawLine(top + new Vector2(-r, 0), bottom + new Vector2(-r, 0), Ink, 2f);
        ci.DrawLine(top + new Vector2(r, 0), bottom + new Vector2(r, 0), Ink, 2f);
        // visor stripe
        ci.DrawLine(top + new Vector2(-r + 2, 2), top + new Vector2(r - 2, 2), body.Lightened(0.5f), 3f);
    }

    public static void Marker(CanvasItem ci, Vector2 g, Color color, float pulse, float lift = 46f)
    {
        var p = Iso.ToScreen(g) + new Vector2(0, -lift - 4f * pulse);
        ci.DrawColoredPolygon(new[] { p + new Vector2(-6, -10), p + new Vector2(6, -10), p }, color);
        ci.DrawPolyline(new[] { p + new Vector2(-6, -10), p + new Vector2(6, -10), p, p + new Vector2(-6, -10) }, Ink, 1.5f);
    }

    public static void Glow(CanvasItem ci, Vector2 g, Color color, float radius)
    {
        var c = Iso.ToScreen(g);
        for (int i = 3; i >= 1; i--)
            DrawEllipse(ci, c, radius * i / 3f, radius * i / 6f, new Color(color, 0.12f * (4 - i)));
    }

    public static void Label(CanvasItem ci, Vector2 screen, string text, Color color, int size = 12)
    {
        var font = UI.CrtSkin.Mono;
        var w = font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
        var pos = screen - new Vector2(w / 2f, 0);
        ci.DrawString(font, pos + new Vector2(1, 1), text, HorizontalAlignment.Left, -1, size, Ink);
        ci.DrawString(font, pos, text, HorizontalAlignment.Left, -1, size, color);
    }

    public static void DrawEllipse(CanvasItem ci, Vector2 c, float rx, float ry, Color color)
    {
        var pts = new Vector2[20];
        for (int i = 0; i < pts.Length; i++)
        {
            float a = Mathf.Tau * i / pts.Length;
            pts[i] = c + new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry);
        }
        ci.DrawColoredPolygon(pts, color);
    }

    public static void DrawEllipseRing(CanvasItem ci, Vector2 c, float rx, float ry, Color color, float width)
    {
        var pts = new Vector2[25];
        for (int i = 0; i < pts.Length; i++)
        {
            float a = Mathf.Tau * i / (pts.Length - 1);
            pts[i] = c + new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry);
        }
        ci.DrawPolyline(pts, color, width);
    }

    /// <summary>Lettering painted on the deck plates along the x axis, worn like the paint round it.</summary>
    public static void Stencil(CanvasItem ci, Vector2 grid, string text, Color ink, int size = 12)
    {
        var plane = new Transform2D(new Vector2(0.5f, 0.25f), new Vector2(-0.5f, 0.25f), Iso.ToScreen(grid));
        ci.DrawSetTransformMatrix(plane);
        ci.DrawString(UI.CrtSkin.Mono, new Vector2(-UI.CrtSkin.Mono.GetStringSize(text, HorizontalAlignment.Left, -1, size * 2).X / 2f, size * 0.7f), text, HorizontalAlignment.Left, -1, size * 2, ink);
        ci.DrawSetTransformMatrix(Transform2D.Identity);
    }
}
