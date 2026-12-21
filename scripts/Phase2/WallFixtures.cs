using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>Greybox fixtures drawn ON the bulkhead faces (lockers, fuse panels, valves, pipes, CRT sub-screens, lamps), so no perimeter wall is bare.</summary>
public static class WallFixtures
{
    static readonly Color Metal = new(0.33f, 0.34f, 0.31f), Dark = new(0.09f, 0.10f, 0.09f), Rust = new(0.45f, 0.26f, 0.15f),
        Amber = new(0.85f, 0.55f, 0.18f), Crt = new(0.25f, 0.75f, 0.35f), Cold = new(0.32f, 0.44f, 0.50f), Red = new(0.55f, 0.14f, 0.12f);

    /// <summary>One wall face in screen space; u runs along the wall (0-1), v up it (0-1).</summary>
    readonly struct Face
    {
        readonly CanvasItem _ci;
        readonly Vector2 _a, _b;
        readonly float _h;
        public Face(CanvasItem ci, Vector2 a, Vector2 b, float h) { _ci = ci; _a = a; _b = b; _h = h; }
        public Vector2 P(float u, float v) => _a.Lerp(_b, u) - new Vector2(0, v * _h);
        public void Rect(float u0, float v0, float u1, float v1, Color c, float ink = 1.5f)
        {
            var q = new[] { P(u0, v0), P(u1, v0), P(u1, v1), P(u0, v1) };
            _ci.DrawColoredPolygon(q, c);
            if (ink > 0) _ci.DrawPolyline(new[] { q[0], q[1], q[2], q[3], q[0] }, IsoDraw.Ink, ink);
        }
        public void Line(float u0, float v0, float u1, float v1, Color c, float w) => _ci.DrawLine(P(u0, v0), P(u1, v1), c, w);
        public void Dot(float u, float v, float r, Color c) { _ci.DrawCircle(P(u, v), r + 1f, IsoDraw.Ink); _ci.DrawCircle(P(u, v), r, c); }
    }

    /// <summary>Back wall cell (y = 0): the visible face looks down-left. Left wall cell (x = 0): it looks down-right.</summary>
    public static void Draw(CanvasItem ci, int deck, Vector2I cell, float height, float anim, bool dark)
    {
        bool back = cell.Y == 0;
        if (cell == Vector2I.Zero) return;
        var kinds = back ? TankLayout.BackWall[deck] : TankLayout.LeftWall[deck];
        int i = back ? cell.X : cell.Y;
        if (i <= 0 || i >= kinds.Length - 1) return;
        var f = back
            ? new Face(ci, Iso.ToScreen(new Vector2(cell.X - 0.5f, 0.5f)), Iso.ToScreen(new Vector2(cell.X + 0.5f, 0.5f)), height)
            : new Face(ci, Iso.ToScreen(new Vector2(0.5f, cell.Y + 0.5f)), Iso.ToScreen(new Vector2(0.5f, cell.Y - 0.5f)), height);
        float blink = 0.5f + 0.5f * Mathf.Sin(anim * 3f + i * 1.7f);

        // every panel gets a kick rail and a top rail
        f.Line(0, 0.10f, 1, 0.10f, Dark, 2f);
        f.Line(0, 0.94f, 1, 0.94f, Metal.Lightened(0.15f), 1.5f);
        switch (kinds[i])
        {
            case 'L': // recessed double locker
                f.Rect(0.12f, 0.12f, 0.88f, 0.90f, Dark);
                f.Rect(0.16f, 0.15f, 0.49f, 0.87f, Metal);
                f.Rect(0.52f, 0.15f, 0.84f, 0.87f, Metal);
                for (int k = 0; k < 3; k++) { f.Line(0.22f, 0.80f - k * 0.05f, 0.43f, 0.80f - k * 0.05f, Dark, 1f); f.Line(0.58f, 0.80f - k * 0.05f, 0.78f, 0.80f - k * 0.05f, Dark, 1f); }
                f.Dot(0.44f, 0.5f, 1.2f, Amber); f.Dot(0.57f, 0.5f, 1.2f, Amber);
                break;
            case 'F': // fuse / maintenance panel
                f.Rect(0.18f, 0.42f, 0.82f, 0.90f, Metal.Darkened(0.2f));
                for (int r = 0; r < 3; r++)
                for (int c = 0; c < 4; c++)
                    f.Rect(0.25f + c * 0.14f, 0.50f + r * 0.13f, 0.33f + c * 0.14f, 0.58f + r * 0.13f, (r + c + i) % 5 == 0 ? Red : (r * c + i) % 3 == 0 ? Amber.Darkened(0.2f) : Dark, 0);
                f.Line(0.35f, 0.42f, 0.30f, 0.10f, Dark, 2f); f.Line(0.60f, 0.42f, 0.68f, 0.10f, Rust, 2f);
                break;
            case 'V': // coolant valve
                f.Line(0.5f, 0.10f, 0.5f, 0.94f, IsoDraw.Ink, 8f); f.Line(0.5f, 0.10f, 0.5f, 0.94f, Cold, 5f);
                f.Dot(0.5f, 0.62f, 6.5f, Red); f.Dot(0.5f, 0.62f, 2f, Dark);
                break;
            case 'P': // pipe run
                foreach (var (u, c) in new[] { (0.22f, Rust), (0.42f, Metal.Lightened(0.1f)), (0.74f, Cold.Darkened(0.2f)) })
                { f.Line(u, 0.10f, u, 0.94f, IsoDraw.Ink, 6f); f.Line(u, 0.10f, u, 0.94f, c, 3.5f); }
                f.Line(0.05f, 0.70f, 0.95f, 0.70f, IsoDraw.Ink, 3f);
                break;
            case 'C': // CRT sub-screen
                f.Rect(0.14f, 0.45f, 0.86f, 0.92f, Metal.Darkened(0.35f));
                f.Rect(0.22f, 0.55f, 0.78f, 0.87f, dark ? Dark : Crt.Darkened(0.55f - 0.15f * blink));
                if (!dark) for (int k = 0; k < 3; k++) f.Line(0.28f, 0.80f - k * 0.08f, 0.45f + 0.09f * ((i + k) % 4), 0.80f - k * 0.08f, Crt, 1.2f);
                f.Dot(0.30f, 0.49f, 0.8f, Amber); f.Dot(0.45f, 0.49f, 0.8f, Red);
                break;
            case 'A': // caged amber lamp
                // round, on a conduit: anything square and lit reads as a window, and the tank has none
                f.Line(0.5f, 0.10f, 0.5f, 0.66f, Dark, 2.5f);
                f.Dot(0.5f, 0.72f, 5.5f, Metal);
                f.Dot(0.5f, 0.72f, 3.2f, dark ? Dark : Amber.Darkened(0.1f + 0.15f * blink));
                break;
        }
    }

    /// <summary>Small greybox details that make a facility readable: pillows, mugs, screens, spray.</summary>
    public static void PropDetail(CanvasItem ci, char prop, Vector2I cell, float height, float anim, bool dark)
    {
        var top = Iso.ToScreen(cell) - new Vector2(0, height);
        switch (prop)
        {
            case 'B': // upper bunk bolted over the lower one, blanket and pillow
                ci.DrawColoredPolygon(Iso.Diamond(top, 0, 0.80f), new Color(0.42f, 0.44f, 0.32f));
                if (cell.X % 3 == 1) { var p = Iso.Diamond(top + new Vector2(-6, -3), 0, 0.38f); ci.DrawColoredPolygon(p, new Color(0.75f, 0.72f, 0.62f)); }
                break;
            case 'T': // mugs and trays
                var tray = Iso.Diamond(top + new Vector2(-6, 0), 0, 0.42f);
                ci.DrawColoredPolygon(tray, new Color(0.30f, 0.32f, 0.31f));
                ci.DrawCircle(top + new Vector2(11, -1), 3.6f, IsoDraw.Ink);
                ci.DrawCircle(top + new Vector2(11, -1), 2.4f, new Color(0.78f, 0.72f, 0.58f));
                break;
            case 'S': // shower grille
                for (int k = -2; k <= 2; k++) ci.DrawLine(top + new Vector2(k * 7 - 6, k * 3.5f + 3), top + new Vector2(k * 7 + 6, k * 3.5f - 3), new Color(0.15f, 0.25f, 0.28f), 1.5f);
                break;
            case 'D': // cot with a red cross
                ci.DrawColoredPolygon(Iso.Diamond(top, 0, 0.75f), new Color(0.72f, 0.70f, 0.64f));
                ci.DrawLine(top + new Vector2(-7, -3.5f), top + new Vector2(7, 3.5f), new Color(0.6f, 0.12f, 0.1f), 3f);
                ci.DrawLine(top + new Vector2(-7, 3.5f), top + new Vector2(7, -3.5f), new Color(0.6f, 0.12f, 0.1f), 3f);
                break;
            case 'F': // hob ring or dispenser light
                ci.DrawArc(top, 6f, 0, Mathf.Tau, 14, dark ? IsoDraw.Ink : new Color(0.95f, 0.45f, 0.15f), 2f);
                break;
            case 'E': // tape deck
                ci.DrawCircle(top + new Vector2(-6, -2), 3.5f, IsoDraw.Ink); ci.DrawCircle(top + new Vector2(6, 2), 3.5f, IsoDraw.Ink);
                break;
            case 'P':
                ci.DrawLine(top + new Vector2(-14, 0), top + new Vector2(14, 0), IsoDraw.Ink, 1.5f);
                break;
        }
    }
}
