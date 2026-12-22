using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>Everything between the machines: cable runs, blast coamings and the core's glowing conduits on the floor; stools, console chairs
/// and shower curtains that belong to a floor cell and sort with the people using them.</summary>
public static class TankDressing
{
    /// <summary>Loose cables on the floor, as grid points. They lead from one machine to another, never nowhere.</summary>
    static readonly (int deck, float[] xy)[] Cables =
    {
        (0, new[] { 7.4f, 2.6f, 7.4f, 4.6f, 6.6f, 5.6f }), (0, new[] { 12f, 2.6f, 12f, 4.4f, 11.4f, 4.4f, 11.4f, 4.7f }), (0, new[] { 3.4f, 9.4f, 5.4f, 9.4f, 5.4f, 11.6f, 4.4f, 11.6f }),
        (0, new[] { 14.6f, 10.4f, 13.4f, 10.4f, 13.4f, 11.6f }), (1, new[] { 10f, 15f, 10f, 14.4f, 12.6f, 14.4f }), (1, new[] { 4.6f, 13.6f, 7f, 13.6f, 7f, 14.6f }),
        (2, new[] { 12.6f, 5.6f, 12.6f, 7f, 13.4f, 7.6f }), (2, new[] { 3.4f, 14f, 3.4f, 11.4f, 5.7f, 11.4f }),
    };

    /// <summary>Raised steel lips a boot has to step over.</summary>
    static readonly (int deck, float[] xy)[] Coamings =
    {
        (0, new[] { 5.5f, 4.5f, 5.5f, 1.5f }), (0, new[] { 2.5f, 4.5f, 4.5f, 4.5f, 4.5f, 6.5f }), (0, new[] { 10.5f, 15.5f, 10.5f, 13.5f, 13.5f, 13.5f }),
        (0, new[] { 13.5f, 7.5f, 13.5f, 10.5f, 16.5f, 10.5f }), (0, new[] { 3.5f, 7.5f, 3.5f, 10.5f, 0.5f, 10.5f }),
        (1, new[] { 3.5f, 6.5f, 3.5f, 10.5f, 4.5f, 10.5f, 4.5f, 11.5f }), (1, new[] { 11.5f, 8.5f, 11.5f, 11.5f, 13.5f, 11.5f }),
        (2, new[] { 5.5f, 5.5f, 5.5f, 11.5f, 11.5f, 11.5f, 11.5f, 6.5f }), (2, new[] { 5.5f, 5.5f, 11.5f, 5.5f }), (2, new[] { 13.5f, 10.5f, 13.5f, 13.5f, 15.5f, 13.5f }), (2, new[] { 0.5f, 9.5f, 2.5f, 9.5f, 2.5f, 10.5f }),
    };

    /// <summary>Pipes under glass from the core to what it feeds. They glow, and run from green to red with the heat.</summary>
    static readonly float[][] Conduits =
    {
        new[] { 10.6f, 9.5f, 12.4f, 9.5f, 12.4f, 9f, 13f, 9f }, new[] { 8.5f, 10.6f, 8.5f, 12.6f }, new[] { 6.6f, 8.5f, 4.6f, 8.5f, 4.6f, 5f }, new[] { 10.6f, 7.5f, 10.6f, 6f },
    };

    static Vector2[] Path(float[] xy) => Enumerable.Range(0, xy.Length / 2).Select(i => Iso.ToScreen(new Vector2(xy[i * 2], xy[i * 2 + 1]))).ToArray();

    public static Color CoreColour(TankScene t)
    {
        float hot = Mathf.Clamp((t.Sim.GaugeHeat - 30f) / 60f, 0f, 1f);
        return new Color(0.3f, 1f, 0.35f).Lerp(new Color(1f, 0.65f, 0.15f), Mathf.Min(1f, hot * 1.6f)).Lerp(new Color(1f, 0.2f, 0.1f), Mathf.Max(0f, hot * 2f - 1f));
    }

    public static void Floor(TankScene t, int deck)
    {
        if (deck == 2) Core(t);
        foreach (var (_, xy) in Coamings.Where(c => c.deck == deck))
        {
            var p = Path(xy);
            var up = p.Select(v => v - new Vector2(0, 3)).ToArray();
            t.DrawPolyline(p, UI.CrtSkin.Ink, 6f);
            t.DrawPolyline(up, new Color("4b5152"), 4f);
            t.DrawPolyline(up.Select(v => v - new Vector2(0, 1.5f)).ToArray(), new Color("858a84"), 1f);
        }
        foreach (var (_, xy) in Cables.Where(c => c.deck == deck))
        {
            var p = Path(xy);
            t.DrawPolyline(p.Select(v => v + new Vector2(0, 1.5f)).ToArray(), new Color(0, 0, 0, 0.45f), 6f);
            t.DrawPolyline(p, UI.CrtSkin.Ink, 4.5f);
            t.DrawPolyline(p.Select(v => v - new Vector2(0, 1f)).ToArray(), new Color("363b3d"), 1.5f);
            for (int i = 1; i < p.Length; i++) // clamps
                t.DrawCircle(p[i - 1].Lerp(p[i], 0.5f).Round(), 3f, new Color("6b4414"));
        }
    }

    static void Core(TankScene t)
    {
        var colour = CoreColour(t);
        float heat = Mathf.Clamp((t.Sim.GaugeHeat - 20f) / 80f, 0f, 1f), pulse = 0.5f + 0.5f * Mathf.Sin(t.Anim * (2f + 5f * heat));
        var middle = Iso.ToScreen(new Vector2(8.5f, 8.5f));
        foreach (var xy in Conduits)
        {
            var p = Path(xy);
            t.DrawPolyline(p, UI.CrtSkin.Ink, 9f);
            t.DrawPolyline(p, new Color("363b3d"), 7f);
            t.DrawPolyline(p, colour.Darkened(0.55f), 4f);
            float length = 0f;
            for (int i = 1; i < p.Length; i++) length += p[i - 1].DistanceTo(p[i]);
            for (int k = 0; k < 4; k++) // slugs of light travelling out from the core
                t.DrawCircle(Along(p, Mathf.PosMod(t.Anim * (20f + 60f * heat) + k * length / 4f, length)).Round(), 2.5f, colour);
        }
        foreach (var (r, w) in new[] { (150f, 2f), (138f, 1f) }) IsoDraw.DrawEllipseRing(t, middle, r, r / 2f, new Color(colour, 0.25f + 0.35f * pulse), w);
        IsoDraw.Glow(t, new Vector2(8.5f, 8.5f), colour, 150f + 50f * pulse * heat);
    }

    static Vector2 Along(Vector2[] p, float at)
    {
        for (int i = 1; i < p.Length; i++)
        {
            float d = p[i - 1].DistanceTo(p[i]);
            if (at <= d) return p[i - 1].Lerp(p[i], at / d);
            at -= d;
        }
        return p[^1];
    }

    /// <summary>Light thrown by the core over its own housing, and the four beacons round it when it runs hot.</summary>
    public static void CoreLight(TankScene t)
    {
        var colour = CoreColour(t);
        bool hot = t.Sim.GaugeHeat >= AutoDuty.CoolantHeat;
        float pulse = 0.5f + 0.5f * Mathf.Sin(t.Anim * (hot ? 7f : 2f));
        var foot = Iso.ToScreen(new Vector2(9, 9)) + new Vector2(0, 16);
        var glass = foot - new Vector2(0, 78);
        for (int i = 4; i > 0; i--) IsoDraw.DrawEllipse(t, glass, 16f + 10f * i, 12f + 8f * i, new Color(colour, 0.05f + 0.04f * pulse));
        if (!hot) return;
        foreach (var lamp in new[] { new Vector2(0, -38), new Vector2(-56, -65), new Vector2(56, -65) })
            for (int i = 3; i > 0; i--) IsoDraw.DrawEllipse(t, foot + lamp, 5f * i, 5f * i, new Color(1f, 0.25f, 0.1f, 0.16f * pulse));
    }

    // ---------- Furniture that sorts with people ----------
    public static void Seats(TankScene t, int deck, List<CrewMember> people, List<(float, System.Action)> list)
    {
        var g = t.Decks[deck];
        foreach (var s in t.Stations.Where(s => s.Deck == deck))
            foreach (var cell in s.Access)
            {
                if (deck == CrewPoses.Habitat && CrewPoses.Seats.TryGetValue(cell, out var stool))
                {
                    var at = CrewPoses.SeatAt(g, s, cell);
                    list.Add((at.X + at.Y + 0.02f, () => t.DrawTexture(Art.Tex("props/" + stool), Iso.ToScreen(at).Round() - new Vector2(16, 22))));
                }
                else if (deck == CrewPoses.Command && CrewPoses.Chairs.TryGetValue(cell, out var chair)) Chair(t, g, s, cell, chair, people, list);
            }
        if (deck != CrewPoses.Habitat) return;
        foreach (var (door, stall) in CrewPoses.Showers) Curtain(t, door, stall, people, list);
    }

    /// <summary>A console chair: seat under the sitter, backrest over them when they have their back to us. A Steward cannot sit: the chair is pushed out of its way.</summary>
    static void Chair(TankScene t, DeckGrid g, Station s, Vector2I cell, string chair, List<CrewMember> people, List<(float, System.Action)> list)
    {
        var look = CrewPoses.Toward(g, s, cell, Facing.SE);
        bool pushed = people.Any(c => c.IsSteward && !c.IsMoving && c.Cell == cell);
        var at = CrewPoses.SeatAt(g, s, cell) - look.Grid() * (pushed ? 0.75f : 0f);
        var back = at - look.Grid() * 0.17f;
        float depth = at.X + at.Y;
        list.Add((depth + 0.02f, () => t.DrawTexture(Art.Tex("props/" + chair), Iso.ToScreen(at).Round() - new Vector2(16, 38))));
        list.Add((depth + (look.IsBack() ? 0.09f : 0.01f), () => t.DrawTexture(Art.Tex("props/" + chair + "_back"), Iso.ToScreen(back).Round() - new Vector2(16, 38))));
    }

    static void Curtain(TankScene t, Vector2I door, (Vector2I tray, string look) stall, List<CrewMember> people, List<(float, System.Action)> list)
    {
        bool busy = people.Any(c => c.Anim.Action == CrewAction.Shower && c.Anim.At.DistanceTo(stall.tray) < 0.5f);
        list.Add((stall.tray.X + stall.tray.Y + 0.3f, () =>
        {
            var c = Iso.ToScreen(stall.tray);
            t.DrawTexture(Art.Tex((busy ? "props/shower_drawn" : "props/shower_open") + stall.look), c - new Vector2(32, 84));
            for (int i = 0; busy && i < 9; i++)
            {
                float life = Mathf.PosMod(t.Anim * 0.45f + i * 0.377f, 1f);
                var p = c + new Vector2(Mathf.Sin(i * 2.4f + life * 2f) * 24f, -34f - 52f * life);
                IsoDraw.DrawEllipse(t, p.Round(), 6f + 9f * life, 4f + 6f * life, new Color(0.78f, 0.82f, 0.8f, 0.34f * (1f - life)));
            }
        }));
    }
}
