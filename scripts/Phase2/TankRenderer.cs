using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>Draws ONLY the current deck in 2:1 iso (no lower-deck occlusion). Bolted bulkheads, no windows.</summary>
public static class TankRenderer
{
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
            if (ch == 'L') Art.Floor(t, cell, "tank_floor/hazard", new Color(0.7f, 1f, 1f).Lerp(new Color(1.1f, 1.4f, 1.4f), pulse));
            else Art.Floor(t, cell, "tank_floor/" + TankArt.FloorTile(d, cell));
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
                string tile = TankArt.WallTile(d, cell);
                list.Add((x + y - 0.01f, () => Art.Block(t, cell, tile)));
            }
            else if (g.IsProp(x, y))
            {
                string tile = TankArt.PropTile(d, ch, cell, g);
                bool core = d == 2 && ch == 'K' && g.IsProp(x - 1, y - 1) && g.IsProp(x + 1, y + 1);
                list.Add((x + y, () =>
                {
                    Art.Block(t, cell, tile);
                    if (core) Art.Block(t, cell, tile, Art.BlockHeight(tile)); // the core stands a block taller than its housing
                }));
            }
        }

        foreach (var st in stations)
        {
            var s = st;
            var (min, max) = g.PropBounds(s.Prop);
            var top = Iso.ToScreen(new Vector2((min.X + max.X) / 2f, (min.Y + max.Y) / 2f)) + new Vector2(0, -TankArt.PropHeight(s) - 10);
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
        string sprite = Art.SpriteOf(c);
        bool asleep = c.IsHuman && c.Activity == Activity.Sleeping && !c.IsMoving && t.StationById("bunks").Access.Contains(c.Cell) && c.Deck == 1;
        float bob = c.IsMoving ? 2.5f * Mathf.Abs(Mathf.Sin(t.Anim * (c.IsSteward ? 7f : 12f))) : 0f;
        if (c.IsDead) Art.Lying(t, c.Pos, sprite, true, 0f, new Color(0.45f, 0.4f, 0.4f));
        else if (asleep) Art.Lying(t, c.Pos + new Vector2(0, -1.5f), sprite, false, Art.BlockHeight("props/bunk_head") + 2f, new Color(0.8f, 0.8f, 0.85f));
        else Art.Person(t, c.Pos, sprite, c.FaceLeft, selected, bob, c.Dormant ? new Color(0.4f, 0.4f, 0.42f) : null);
        if (c.IsSteward && !c.Dormant && t.Sim.StewardState != "DOCILE")
        {
            // the green eye turns amber, then red, as compliance falls
            var eye = Iso.ToScreen(c.Pos).Round() + new Vector2(c.FaceLeft ? -3.5f : 3.5f, -48f - Mathf.Round(bob));
            var glow = t.Sim.StewardState == "ROGUE" ? new Color(1f, 0.1f, 0.1f) : new Color(1f, 0.6f, 0.1f);
            t.DrawCircle(eye, 5f, new Color(glow, 0.35f));
            t.DrawCircle(eye, 2.5f, glow);
        }
        if (asleep) { IsoDraw.Label(t, Iso.ToScreen(c.Pos + new Vector2(0, -1.5f)) + new Vector2(0, -34), "Zz", new Color(0.8f, 0.85f, 0.6f), 10); return; }
        string name = c.IsCommander ? "CMDR" : c.Name.Split(' ').Last().ToUpper();
        IsoDraw.Label(t, Iso.ToScreen(c.Pos) + new Vector2(0, -64), name,
            selected ? new Color(1f, 0.85f, 0.3f) : new Color(0.85f, 0.85f, 0.8f), 10);
    }
}
