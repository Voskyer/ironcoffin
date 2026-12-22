using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>What a room has that a deck has not: its own slab of armour with the hull's chamfered port side, the lit strip of deck beyond the door,
/// lamplight on the floor, standing water, and the few things in there that move.</summary>
public static class RoomArt
{
    static readonly Color Plate = new("1b1e20"), High = new("24282a"), Seam = new("0e1011"), Edge = new("4b5152"), Glint = new("666c6a"), Rust = new("5e2f1c");
    const float FarLift = 64f, NearLift = 12f, Skirt = 30f;

    static Vector2 At(Vector2 g, float lift) => Iso.ToScreen(g) - new Vector2(0, lift);

    /// <summary>The direction out of the room, through its gap in the kerb.</summary>
    public static Vector2I WayOut(int room)
    {
        var p = Rooms.Plan(room);
        return p.Exit.Y == p.Rows.Length - 1 ? Vector2I.Down : Vector2I.Right;
    }

    /// <summary>The armour round a room, port side cut back at both ends like the hull's. Starts at the far end of the chamfer and runs down the port side.</summary>
    public static Vector2[] Outline(int room)
    {
        var rows = Rooms.Plan(room).Rows;
        float w = rows.Max(r => r.Length) - 1, h = rows.Length - 1;
        int cut = rows[0].IndexOf('#'), low = System.Array.FindIndex(rows, r => r[0] == '#'), foot = rows[^1].IndexOf('#');
        return new Vector2[]
        {
            new(cut - 0.7f, -1.3f), new(-1.3f, low - 0.7f), new(-1.3f, h - foot * 0.7f + 0.3f), new(foot * 0.7f - 0.3f, h + 1.1f), new(w + 1.1f, h + 1.1f), new(w + 1.1f, -1.3f),
        };
    }

    public static void Hull(TankScene t, int room)
    {
        var ring = Outline(room);
        for (int i = 2; i < 5; i++) // the sides that face the camera
        {
            var (a, b) = i < 4 ? (ring[i], ring[i + 1]) : (ring[4], ring[5]);
            t.DrawColoredPolygon(new[] { At(a, NearLift), At(b, NearLift), At(b, -Skirt), At(a, -Skirt) }, i < 4 ? new Color("121416") : new Color("191c1e"));
            int ribs = Mathf.Max(1, (int)(a.DistanceTo(b) / 1.2f));
            for (int k = 0; k <= ribs; k++)
            {
                var g = a.Lerp(b, k / (float)ribs);
                t.DrawLine(At(g, NearLift - 3f), At(g, -Skirt), Seam, 3f);
                t.DrawCircle(At(a.Lerp(b, Mathf.Min(1f, (k + 0.5f) / ribs)), -4f), 1.5f, Rust);
            }
        }
        t.DrawColoredPolygon(ring.Select(p => At(p, NearLift)).ToArray(), Plate);
        t.DrawPolyline(ring.Append(ring[0]).Select(p => At(p, NearLift)).ToArray(), UI.CrtSkin.Ink, 6f);
        t.DrawPolyline(ring.Append(ring[0]).Select(p => At(p, NearLift + 1.5f)).ToArray(), Edge, 2f);

        // the port side and the far side stand as high as the walls inside them
        var far = new[] { ring[2], ring[1], ring[0], ring[5] };
        var middle = (ring[2] + ring[5]) / 2f;
        t.DrawColoredPolygon(far.Select(p => At(p, FarLift)).Append(At(far[^1], NearLift)).Append(At(middle, 0f)).Append(At(far[0], NearLift)).ToArray(), High);
        for (int i = 1; i < far.Length; i++)
        {
            int n = Mathf.Max(1, (int)(far[i - 1].DistanceTo(far[i]) / 1.1f));
            for (int k = 0; k <= n; k++)
            {
                var g = far[i - 1].Lerp(far[i], k / (float)n);
                var inward = (middle - g).Normalized();
                t.DrawLine(At(g, FarLift), At(g + inward * 1.2f, FarLift), Seam, 2f);
                t.DrawCircle(At(g + inward * 0.35f, FarLift), 1.8f, (i + k) % 4 == 0 ? Rust : Glint);
            }
        }
        var rim = far.Select(p => At(p, FarLift)).Prepend(At(far[0], NearLift)).Append(At(far[^1], NearLift)).ToArray();
        t.DrawPolyline(rim, UI.CrtSkin.Ink, 6f);
        t.DrawPolyline(rim, Edge, 2f);

        // the deck you came from, going away into the dark
        var way = WayOut(room);
        var exit = Rooms.Plan(room).Exit;
        for (int i = 3; i >= 1; i--) Art.Floor(t, exit + way * i, "tank_floor/" + (i == 1 ? "hazard" : "tread"), new Color(1f, 0.92f, 0.78f, 1.15f - i * 0.32f));
    }

    public static void Floor(TankScene t, int room)
    {
        var plan = Rooms.Plan(room);
        for (int y = 0; y < plan.Rows.Length; y++)
        for (int x = 0; x < plan.Rows[y].Length; x++)
            if (plan.Rows[y][x] == '~' || plan.Rows[y][x] == 'o' && Wet(plan, x, y)) Water(t, new Vector2I(x, y), plan);
        float power = t.Sim.SilentRunning ? 0.35f : 1f;
        foreach (var (at, colour, radius) in plan.Lamps) Pool(t, at, new Color(colour), radius * 1.9f, 0.5f * power);
        var way = (Vector2)WayOut(room);
        Pool(t, plan.Exit + way * 0.6f, new Color("d9952e"), 62f, 0.5f);
    }

    /// <summary>Lamplight on the plates, falling off smoothly.</summary>
    static void Pool(CanvasItem ci, Vector2 g, Color colour, float radius, float strength)
    {
        const int rings = 14;
        for (int i = rings; i >= 1; i--) IsoDraw.DrawEllipse(ci, Iso.ToScreen(g), radius * i / rings, radius * i / rings / 2f, new Color(colour, strength / rings));
    }

    /// <summary>A machine with water on two sides stands in it.</summary>
    static bool Wet(RoomPlan p, int x, int y) => new[] { p.Rows[y][x - 1], p.Rows[y][x + 1] }.Contains('~');

    static void Water(TankScene t, Vector2I cell, RoomPlan plan)
    {
        var c = Iso.ToScreen(cell);
        t.DrawColoredPolygon(Iso.Diamond(c, 0, 1.03f), new Color("0b100f"));
        // the lip of the tank along the walkways: whatever is not water beyond this edge is higher than it
        bool Dry(int dx, int dy) => plan.Rows[cell.Y + dy][cell.X + dx] != '~' && !(plan.Rows[cell.Y + dy][cell.X + dx] == 'o' && Wet(plan, cell.X + dx, cell.Y + dy));
        var d = Iso.Diamond(c);
        void Lip(Vector2 a, Vector2 b)
        {
            t.DrawColoredPolygon(new[] { a, b, b + new Vector2(0, 7), a + new Vector2(0, 7) }, new Color("16181a"));
            t.DrawLine(a, b, new Color("5e2f1c"), 2f);
            t.DrawLine(a + new Vector2(0, 7), b + new Vector2(0, 7), new Color("2f3423"), 1f);
        }
        if (Dry(0, -1)) Lip(d[0], d[1]);
        if (Dry(-1, 0)) Lip(d[3], d[0]);
        if (Dry(1, 0)) t.DrawLine(d[1], d[2], new Color("666c6a"), 2f);
        if (Dry(0, 1)) t.DrawLine(d[2], d[3], new Color("4b5152"), 2f);
        // slow light on it, never in step with the hull
        for (int i = 0; i < 2; i++)
        {
            float drift = Mathf.Sin(t.Anim * 0.35f + Art.Hash(cell, i) % 7) * 9f, y = c.Y - 3f + i * 7f;
            float half = 6f + Art.Hash(cell, i + 5) % 7;
            t.DrawLine(new Vector2(c.X + drift - half, y), new Vector2(c.X + drift + half, y), new Color(0.35f, 0.5f, 0.42f, 0.22f + 0.1f * Mathf.Sin(t.Anim * 0.8f + i * 2f + cell.X)), 1f);
        }
    }

    /// <summary>What still works in there.</summary>
    public static void Live(TankScene t, int room, List<(float, System.Action)> list)
    {
        float a = t.Anim;
        void On(Vector2I cell, System.Action<Vector2> draw) => list.Add((cell.X + cell.Y + 0.02f, () => draw(Iso.ToScreen(cell))));
        switch (Rooms.Plan(room).Door)
        {
            case "1a": // relays closing behind the dials
                On(new(5, 4), c => { for (int i = 0; i < 6; i++) if (Mathf.PosMod(a * 1.3f + i * 0.61f, 2.4f) < 0.5f) t.DrawCircle(c + new Vector2(10 + i * 8, -62 - i * 4 + (i % 2) * 14), 1.6f, new Color(1f, 0.8f, 0.35f)); });
                break;
            case "1b" when !t.Sim.Story.Has("lung_off"): // four seconds in, six seconds out
                On(new(4, 3), c =>
                {
                    float at = Mathf.PosMod(a, 10f), full = at < 4f ? Mathf.SmoothStep(0f, 1f, at / 4f) : 1f - Mathf.SmoothStep(0f, 1f, (at - 4f) / 6f);
                    for (int i = 3; i > 0; i--) IsoDraw.DrawEllipse(t, c + new Vector2(-15, -16), (3f + 3f * full) * i, (2f + 2f * full) * i, new Color(0.7f, 1f, 0.8f, 0.05f + 0.1f * full));
                });
                break;
            case "2a" or "2b" or "3b": // a flame, or an amber lamp on a bad supply
                float flicker = 0.75f + 0.25f * Mathf.Sin(a * 5.1f) * Mathf.Sin(a * 3.3f);
                var (spot, up) = Rooms.Plan(room).Door switch { "2a" => (new Vector2I(3, 8), new Vector2(16, -35)), "2b" => (new Vector2I(3, 1), new Vector2(6, -14)), _ => (new Vector2I(6, 6), new Vector2(0, -34)) };
                On(spot, c => { for (int i = 4; i > 0; i--) IsoDraw.DrawEllipse(t, c + up, 6f * i, 5f * i, new Color(1f, 0.7f, 0.25f, 0.07f * flicker)); });
                break;
            case "3c": // whoever had shut themselves in there, if they still are
                foreach (var (cell, tile) in Hideout.Shown(t.Sim)) On(cell, _ => Art.Block(t, cell, tile, tile.EndsWith("nest") ? 2f : tile.EndsWith("hound") ? 5f : 11f));
                break;
            case "1c": // the box the wires run to: a red lamp that is never quite off, until somebody cuts the cable
                if (t.Sim.Story.Has("vault_safe")) break;
                On(new(7, 4), c => { for (int i = 3; i > 0; i--) IsoDraw.DrawEllipse(t, c + new Vector2(9, -38), 5f * i, 5f * i, new Color(0.8f, 0.12f, 0.1f, 0.1f + 0.07f * Mathf.Sin(a * 1.1f))); });
                break;
            case "3a": // the lamp behind the faceplate, and its reflection
                On(new(1, 6), c => { for (int i = 3; i > 0; i--) IsoDraw.DrawEllipse(t, c + new Vector2(-1, -46), 6f * i, 6f * i, new Color(1f, 0.75f, 0.3f, 0.09f + 0.03f * Mathf.Sin(a * 0.9f))); });
                break;
        }
    }
}
