using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>The armour round each deck: a tapered bow, sponsons amidships, a stern. The deck plans in TankLayout say where the rooms are;
/// this says what the hull looks like in section. Drawn under the deck, and as the wireframe on the main menu. It blocks nothing.</summary>
public static class HullForm
{
    /// <summary>The keel line. Port is the low-x side; the starboard half of every deck is its mirror.</summary>
    public const float Keel = 8.5f;
    const float FarLift = 64f, NearLift = 12f, Skirt = 34f;

    // port half, bow to stern
    static readonly Vector2[][] Port =
    {
        new Vector2[] { new(5.6f, -2.4f), new(0.4f, 2.8f), new(0.4f, 4.2f), new(-1.3f, 5.6f), new(-1.3f, 11.4f), new(0.4f, 12.8f), new(0.4f, 16f), new(2f, 17.6f) },
        new Vector2[] { new(4.4f, -2.2f), new(0.4f, 1.8f), new(0.4f, 4.2f), new(-1.3f, 5.6f), new(-1.3f, 13.4f), new(0.4f, 14.8f), new(0.4f, 16.6f), new(1.4f, 17.6f) },
        new Vector2[] { new(5.6f, -2.4f), new(0.4f, 2.8f), new(0.4f, 3.4f), new(-1.9f, 4.6f), new(-1.9f, 14.2f), new(-0.4f, 15.7f), new(0.4f, 17.2f), new(1.6f, 18.2f) },
    };
    /// <summary>How many of the port points stand at the full height of the walls: the camera looks at the inside of those.</summary>
    const int Tall = 5;

    static Vector2 Mirror(Vector2 p) => new(2f * Keel - p.X, p.Y);

    /// <summary>The whole outline in grid units: port side from bow to stern, then starboard from stern to bow.</summary>
    public static Vector2[] Outline(int deck) => Port[deck].Concat(Port[deck].Reverse().Select(Mirror)).ToArray();

    /// <summary>How wide the hull is at a station along the keel (0 outside it).</summary>
    public static float Beam(int deck, float y)
    {
        var p = Port[deck];
        for (int i = 1; i < p.Length; i++)
            if (y >= p[i - 1].Y && y <= p[i].Y && p[i].Y > p[i - 1].Y)
                return 2f * (Keel - Mathf.Lerp(p[i - 1].X, p[i].X, (y - p[i - 1].Y) / (p[i].Y - p[i - 1].Y)));
        return 0f;
    }

    /// <summary>Port gun first, then starboard: from the breech end to the muzzle, in grid units. Deck 1 only.</summary>
    public static readonly (Vector2 from, Vector2 to)[] Barrels = { (new(-0.4f, 5.4f), new(-0.4f, -1.6f)), (new(17.4f, 5.4f), new(17.4f, -1.6f)) };

    static readonly Color Plate = new("1b1e20"), PlateHigh = new("24282a"), Seam = new("0e1011"), Edge = new("4b5152"), Glint = new("666c6a"), Rust = new("5e2f1c"),
        SideLeft = new("121416"), SideRight = new("191c1e"), Amber = new("d9952e");

    static Vector2 At(Vector2 g, float lift) => Iso.ToScreen(g) - new Vector2(0, lift);
    static Vector2[] Loop(IEnumerable<Vector2> p) { var l = p.ToList(); l.Add(l[0]); return l.ToArray(); }

    public static void Draw(CanvasItem ci, int deck)
    {
        var port = Port[deck];
        var ring = Outline(deck);
        if (deck == 0) foreach (var (from, to) in Barrels) Barrel(ci, from, to);

        // the sides that face the camera, dropping away into the dark
        for (int i = port.Length - 3; i < ring.Length - 1; i++)
        {
            Vector2 a = ring[i], b = ring[i + 1];
            if (Iso.ToScreen(a).X >= Iso.ToScreen(b).X) continue; // turned away
            var face = new[] { At(a, NearLift), At(b, NearLift), At(b, -Skirt), At(a, -Skirt) };
            ci.DrawColoredPolygon(face, Mathf.Abs(b.X - a.X) > Mathf.Abs(b.Y - a.Y) ? SideLeft : SideRight);
            int ribs = Mathf.Max(1, (int)(a.DistanceTo(b) / 1.2f));
            for (int k = 0; k <= ribs; k++)
            {
                var g = a.Lerp(b, k / (float)ribs);
                ci.DrawLine(At(g, NearLift - 3f), At(g, -Skirt), Seam, 3f);
                ci.DrawCircle(At(a.Lerp(b, Mathf.Min(1f, (k + 0.5f) / ribs)), -4f), 1.5f, Rust);
            }
            ci.DrawLine(At(a, -Skirt * 0.55f), At(b, -Skirt * 0.55f), Seam, 2f);
        }

        // the deck-level armour, then the bow and the port side standing as high as the walls inside them
        ci.DrawColoredPolygon(ring.Select(p => At(p, NearLift)).ToArray(), Plate);
        Seams(ci, deck, port.Length - 3, ring);
        ci.DrawPolyline(Loop(ring.Select(p => At(p, NearLift))), UI.CrtSkin.Ink, 6f);
        ci.DrawPolyline(Loop(ring.Select(p => At(p, NearLift + 1.5f))), Edge, 2f);

        var far = port.Take(Tall).Reverse().Append(Mirror(port[0])).ToArray(); // amidships to the bow, and across it
        var middle = new Vector2(Keel, port[Tall - 1].Y);
        ci.DrawColoredPolygon(far.Select(p => At(p, FarLift)).Append(At(far[^1], NearLift)).Append(At(middle, 0f)).Append(At(far[0], NearLift)).ToArray(), PlateHigh);
        var rim = far.Select(p => At(p, FarLift)).ToArray();
        for (int i = 1; i < far.Length; i++)
        {
            int n = Mathf.Max(1, (int)(far[i - 1].DistanceTo(far[i]) / 1.1f));
            for (int k = 0; k <= n; k++)
            {
                var g = far[i - 1].Lerp(far[i], k / (float)n);
                ci.DrawLine(At(g, FarLift), At(g + (middle - g).Normalized() * 1.7f, FarLift), Seam, 2f);
                ci.DrawCircle(At(g + (middle - g).Normalized() * 0.35f, FarLift), 1.8f, Glint);
            }
        }
        var ends = new[] { At(far[0], NearLift) }.Concat(rim).Append(At(far[^1], NearLift)).ToArray();
        ci.DrawPolyline(ends, UI.CrtSkin.Ink, 6f);
        ci.DrawPolyline(ends, Edge, 2f);
        if (deck == 2) foreach (float x in new[] { 3.2f, 5.6f, 11.4f, 13.8f }) Vent(ci, new Vector2(x, 17.3f));
        foreach (var lamp in new[] { port[^1], Mirror(port[^1]), Mirror(port[3]) })
        {
            ci.DrawCircle(At(lamp, NearLift + 3f), 7f, new Color(Amber, 0.16f));
            ci.DrawCircle(At(lamp, NearLift + 3f), 2.5f, Amber);
        }
    }

    /// <summary>Plate joints and bolts on the part of the armour the camera looks down on.</summary>
    static void Seams(CanvasItem ci, int deck, int from, Vector2[] ring)
    {
        var middle = new Vector2(Keel, 9f);
        for (int i = from; i < ring.Length - 1; i++)
        {
            int n = Mathf.Max(1, (int)(ring[i].DistanceTo(ring[i + 1]) / 1.1f));
            for (int k = 0; k <= n; k++)
            {
                var g = ring[i].Lerp(ring[i + 1], k / (float)n);
                var inward = (middle - g).Normalized();
                ci.DrawLine(At(g, NearLift), At(g + inward * 1.6f, NearLift), Seam, 2f);
                ci.DrawCircle(At(g + inward * 0.4f, NearLift), 1.8f, (i + k + deck) % 4 == 0 ? Rust : Glint);
            }
        }
    }

    static void Vent(CanvasItem ci, Vector2 g)
    {
        Vector2 P(float x, float y) => At(g + new Vector2(x, y), NearLift);
        ci.DrawColoredPolygon(new[] { P(-0.8f, -0.32f), P(0.8f, -0.32f), P(0.8f, 0.32f), P(-0.8f, 0.32f) }, UI.CrtSkin.Ink);
        for (int i = 0; i < 6; i++) ci.DrawLine(P(-0.62f + i * 0.25f, -0.24f), P(-0.62f + i * 0.25f, 0.24f), Edge, 2f);
    }

    static void Barrel(CanvasItem ci, Vector2 from, Vector2 to)
    {
        Vector2 a = At(from, 30f), b = At(to, 30f), along = (b - a).Normalized();
        ci.DrawLine(a, b, UI.CrtSkin.Ink, 20f);
        ci.DrawLine(a, b, PlateHigh, 15f);
        ci.DrawLine(a + new Vector2(0, -3f), b + new Vector2(0, -3f), Edge, 3f);
        foreach (float at in new[] { 40f, 96f }) ci.DrawLine(a + along * at, a + along * (at + 10f), new Color("363b3d"), 20f);
        ci.DrawLine(b - along * 26f, b, UI.CrtSkin.Ink, 28f); // muzzle brake
        ci.DrawLine(b - along * 23f, b - along * 3f, new Color("363b3d"), 22f);
        ci.DrawLine(b - along * 14f, b - along * 11f, UI.CrtSkin.Ink, 22f);
    }
}
