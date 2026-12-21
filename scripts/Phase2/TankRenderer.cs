using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>Draws ONLY the current deck in 2:1 iso (no lower-deck occlusion). Bolted bulkheads, no windows.</summary>
public static class TankRenderer
{
    static readonly Color[] DeckFloor =
    {
        new(0.20f, 0.22f, 0.19f), new(0.23f, 0.21f, 0.18f), new(0.19f, 0.20f, 0.21f),
    };
    static readonly Color Wall = new(0.28f, 0.28f, 0.25f);
    static readonly Color Lift = new(0.25f, 0.40f, 0.42f);
    static readonly Color Ok = new(0.4f, 1f, 0.5f), Bad = new(1f, 0.3f, 0.25f), Free = new(0.6f, 0.6f, 0.5f);

    public static void Draw(TankScene t)
    {
        int d = t.CurrentDeck;
        var g = t.Decks[d];
        float a = t.Anim;
        float pulse = 0.5f + 0.5f * Mathf.Sin(a * 4f);
        var stations = t.Stations.Where(s => s.Deck == d).ToList();
        var access = new HashSet<Vector2I>(stations.SelectMany(s => s.Access));

        for (int y = 0; y < g.Height; y++)
        for (int x = 0; x < g.Width; x++)
        {
            char ch = g.At(x, y);
            if (!DeckGrid.IsWalkableChar(ch)) continue;
            var cell = new Vector2I(x, y);
            IsoDraw.Tile(t, cell, ch == 'L' ? Lift.Lerp(Lift.Lightened(0.3f), pulse) : DeckFloor[d], ch == 'L' || (x + y) % 5 == 0);
            if (access.Contains(cell))
            {
                var dm = Iso.Diamond(Iso.ToScreen(cell), 0, 0.7f);
                t.DrawPolyline(new[] { dm[0], dm[1], dm[2], dm[3], dm[0] }, new Color(0.9f, 0.8f, 0.3f, 0.35f), 1.5f);
            }
        }
        if (stations.Any(s => s.Id == "reactor"))
        {
            float heat = Mathf.Clamp((t.Sim.Heat - 20f) / 80f, 0f, 1f);
            IsoDraw.Glow(t, new Vector2(6, 5), new Color(0.3f, 1f, 0.3f).Lerp(new Color(1f, 0.25f, 0.1f), heat), 110f + 30f * pulse * heat);
        }
        var (lmin, lmax) = g.PropBounds('L');
        IsoDraw.Label(t, Iso.ToScreen(new Vector2((lmin.X + lmax.X) / 2f, (lmin.Y + lmax.Y) / 2f)) + new Vector2(0, -4), "LIFT", new Color(0.6f, 1f, 1f, 0.8f), 11);

        var list = new List<(float depth, System.Action draw)>();
        for (int y = 0; y < g.Height; y++)
        for (int x = 0; x < g.Width; x++)
        {
            char ch = g.At(x, y);
            var cell = new Vector2I(x, y);
            if (ch == '#')
            {
                bool back = x == 0 || y == 0;
                list.Add((x + y - 0.01f, () =>
                {
                    IsoDraw.Block(t, cell, back ? 56f : 10f, Wall);
                    if (back) WallFixtures.Draw(t, d, cell, 56f, a, t.Sim.SilentRunning);
                }));
            }
            else if (g.IsProp(x, y))
            {
                var st = stations.FirstOrDefault(s => s.Prop == ch);
                var col = st?.Color ?? new Color(0.4f, 0.4f, 0.4f);
                float h = st?.Height ?? 16f;
                list.Add((x + y, () =>
                {
                    IsoDraw.Block(t, cell, h, col);
                    if (d == 1) WallFixtures.PropDetail(t, ch, cell, h, a, t.Sim.SilentRunning);
                }));
            }
        }

        foreach (var st in stations)
        {
            var s = st;
            var (min, max) = g.PropBounds(s.Prop);
            var top = Iso.ToScreen(new Vector2((min.X + max.X) / 2f, (min.Y + max.Y) / 2f)) + new Vector2(0, -s.Height - 10);
            int staffed = t.Sim.StaffCount(s.Id);
            list.Add((max.X + max.Y + 0.6f, () =>
            {
                IsoDraw.Label(t, top, s.Name, new Color(0.9f, 0.9f, 0.8f), 11);
                int users = t.Crew.Count(c => c.IsHuman && !c.IsDead && !c.IsMoving && s.Deck == c.Deck && s.Access.Contains(c.Cell));
                var lamp = staffed > 0 || (s.Living && users > 0) ? Ok : s.Living ? Free : Bad.Lerp(Bad.Darkened(0.5f), pulse);
                t.DrawCircle(top + new Vector2(0, -16), 4f, lamp);
                IsoDraw.Label(t, top + new Vector2(0, 14), s.Living ? (users > 0 ? $"IN USE x{users}" : "FREE") : staffed > 0 ? $"MANNED x{staffed}" : "UNMANNED", lamp, 9);
            }));
        }

        foreach (var c in t.Crew.Where(c => c.Deck == d))
        {
            var cm = c;
            list.Add((cm.Pos.X + cm.Pos.Y + 0.05f, () => DrawCrew(t, cm, cm == t.Selected)));
        }

        list.Sort((p, q) => p.depth.CompareTo(q.depth));
        foreach (var (_, draw) in list) draw();

        // x-ray pass: faint silhouettes so crew hidden behind tall machinery stay readable
        foreach (var c in t.Crew.Where(c => c.Deck == d))
            IsoDraw.DrawEllipseRing(t, Iso.ToScreen(c.Pos), 11f, 5.5f, new Color(c.Color, 0.6f), 1.5f);

        if (t.Selected is { IsMoving: true } sel && sel.Destination is { } dest)
        {
            var from = Iso.ToScreen(sel.Pos);
            if (sel.Deck == d && dest.Deck == d)
                t.DrawDashedLine(from, Iso.ToScreen(dest.Cell), new Color(1f, 0.85f, 0.3f, 0.7f), 2f, 6f);
        }
    }

    static void DrawCrew(TankScene t, CrewMember c, bool selected)
    {
        var body = c.Dormant ? c.Color.Darkened(0.6f) : c.Color;
        if (c.IsSteward)
        {
            // Stewards: taller, boxy silhouette with a red optic
            var feet = Iso.ToScreen(c.Pos);
            IsoDraw.DrawEllipse(t, feet, 13f, 6.5f, new Color(0, 0, 0, 0.45f));
            if (selected) IsoDraw.DrawEllipseRing(t, feet, 18f, 9f, new Color(1f, 0.8f, 0.2f), 2.5f);
            var r = new Rect2(feet.X - 9, feet.Y - 44, 18, 42);
            t.DrawRect(r, body);
            t.DrawRect(r, IsoDraw.Ink, false, 2f);
            var optic = t.Sim.StewardState == "ROGUE" ? new Color(1f, 0.1f, 0.1f) : t.Sim.StewardState == "WATCHFUL" ? new Color(1f, 0.6f, 0.1f) : new Color(0.5f, 0.9f, 1f);
            if (!c.Dormant) t.DrawRect(new Rect2(feet.X - 6, feet.Y - 38, 12, 4), optic);
        }
        else
            IsoDraw.Capsule(t, c.Pos, c.IsDead ? body.Darkened(0.7f) : body, c.IsCommander ? 38f : 34f, selected,
                slumped: c.IsDead || (c.Activity == Activity.Sleeping && !c.IsMoving));
        string name = c.IsCommander ? "CMDR" : c.Name.Split(' ').Last().ToUpper();
        IsoDraw.Label(t, Iso.ToScreen(c.Pos) + new Vector2(0, c.IsSteward ? -52 : -46), name,
            selected ? new Color(1f, 0.85f, 0.3f) : new Color(0.85f, 0.85f, 0.8f), 10);
    }
}
