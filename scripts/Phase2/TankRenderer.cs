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
                string tile = TankArt.PropTile(d, cell);
                bool dead = ch is 'G' or 'Q' && t.Sim.Story.Stage == StewardStage.Offline; // no power in the bays until the Stewards wake
                list.Add((x + y, () => Art.Block(t, cell, tile, 0f, dead ? new Color(0.5f, 0.52f, 0.55f) : null)));
            }
        }

        var tags = new List<Rect2>();
        foreach (var st in stations)
        {
            var s = st;
            var (min, max) = g.PropBounds(s.Prop);
            var top = Iso.ToScreen(new Vector2((min.X + max.X) / 2f, (min.Y + max.Y) / 2f)) + new Vector2(0, -TankArt.PropHeight(s) - 10);
            int staffed = t.Sim.StaffCount(s.Id);
            int users = t.Crew.Count(c => c.IsHuman && !c.IsDead && !c.IsMoving && s.Deck == c.Deck && s.Access.Contains(c.Cell));
            var lamp = staffed > 0 || (s.Living && users > 0) ? Ok : s.Living ? Free : Bad.Lerp(Bad.Darkened(0.5f), pulse);
            string status = s.Living ? (users > 0 ? $"IN USE x{users}" : "FREE") : staffed > 0 ? $"MANNED x{staffed}" : "UNMANNED";
            if (s.StewardDock && t.Sim.Story.Stage == StewardStage.Offline) (status, lamp) = (t.Sim.StewardsKnown ? "SWITCHED OFF" : "NO RECORD", Free);
            if (s.Id == "hullhatch" && staffed == 0) (status, lamp) = ("FORBIDDEN", Bad);
            if (t.Sim.Story.Locked.Contains(s.Id)) (status, lamp) = ("SEALED BY STEWARD", Bad.Lerp(Bad.Darkened(0.5f), pulse));
            string name = t.StationName(s);
            tags.Add(TagPlate(top, name, status));
            list.Add((max.X + max.Y + 0.6f, () => StationTag(t, top, name, status, lamp)));
        }

        foreach (var c in t.Crew.Where(c => c.Deck == d && t.Shown(c)))
        {
            var cm = c;
            list.Add((cm.Pos.X + cm.Pos.Y + 0.05f, () => DrawCrew(t, cm, cm == t.Selected)));
        }

        list.Sort((p, q) => p.depth.CompareTo(q.depth));
        foreach (var (_, draw) in list) draw();

        // x-ray pass: faint silhouettes so crew hidden behind tall machinery stay readable, then their names.
        // A name goes under the feet; if a station tag or another name is already there it moves above the head instead.
        var font = UI.CrtSkin.Mono;
        foreach (var c in t.Crew.Where(c => c.Deck == d && t.Shown(c)))
        {
            IsoDraw.DrawEllipseRing(t, Iso.ToScreen(c.Pos), 11f, 5.5f, new Color(c.Color, 0.6f), 1.5f);
            if (Asleep(t, c)) continue;
            string name = c.IsCommander ? "CMDR" : c.Name.Split(' ').Last().ToUpper();
            float w = font.GetStringSize(name, HorizontalAlignment.Left, -1, 10).X;
            var feet = Iso.ToScreen(c.Pos).Round();
            Rect2 Box(Vector2 at) => new Rect2(at.X - w / 2f, at.Y - 10f, w, 13f).Grow(6f);
            var spots = new[] { feet + new Vector2(0, 21), feet + new Vector2(0, -64), feet + new Vector2(0, 35), feet + new Vector2(0, -78) };
            var spot = spots.FirstOrDefault(p => !tags.Any(r => r.Intersects(Box(p))), spots[0]);
            tags.Add(Box(spot));
            IsoDraw.Label(t, spot, name, c == t.Selected ? new Color(1f, 0.85f, 0.3f) : new Color(0.85f, 0.85f, 0.8f), 10);
        }

        if (t.Selected is { IsMoving: true } sel && sel.Destination is { } dest)
        {
            var from = Iso.ToScreen(sel.Pos);
            if (sel.Deck == d && dest.Deck == d)
                t.DrawDashedLine(from, Iso.ToScreen(dest.Cell), new Color(1f, 0.85f, 0.3f, 0.7f), 2f, 6f);
        }
    }

    /// <summary>A station's floating tag: its name on one line, a lamp and its state on the line below, on a dark plate
    /// sized to the longer of the two so neither line can run into the other.</summary>
    static Rect2 TagPlate(Vector2 at, string name, string status)
    {
        var font = UI.CrtSkin.Mono;
        float w1 = font.GetStringSize(name, HorizontalAlignment.Left, -1, 11).X;
        float w2 = font.GetStringSize(status, HorizontalAlignment.Left, -1, 10).X + 12f;
        float w = Mathf.Ceil(Mathf.Max(w1, w2)) + 12f;
        return new Rect2(Mathf.Round(at.X - w / 2f), Mathf.Round(at.Y - 34f), w, 31f);
    }

    static void StationTag(TankScene t, Vector2 at, string name, string status, Color lamp)
    {
        var font = UI.CrtSkin.Mono;
        float w1 = font.GetStringSize(name, HorizontalAlignment.Left, -1, 11).X;
        float w2 = font.GetStringSize(status, HorizontalAlignment.Left, -1, 10).X + 12f;
        var plate = TagPlate(at, name, status);
        t.DrawRect(plate, new Color(0.02f, 0.03f, 0.025f, 0.82f));
        t.DrawRect(plate, new Color(lamp, 0.55f), false, 1f);
        t.DrawString(font, new Vector2(Mathf.Round(at.X - w1 / 2f), plate.Position.Y + 12f), name, HorizontalAlignment.Left, -1, 11, new Color(0.9f, 0.9f, 0.8f));
        float x = Mathf.Round(at.X - w2 / 2f);
        t.DrawCircle(new Vector2(x + 4f, plate.Position.Y + 22f), 3.5f, lamp);
        t.DrawString(font, new Vector2(x + 12f, plate.Position.Y + 26f), status, HorizontalAlignment.Left, -1, 10, lamp);
    }

    static bool Asleep(TankScene t, CrewMember c) =>
        c.IsHuman && c.Activity == Activity.Sleeping && !c.IsMoving && t.StationById("bunks").Access.Contains(c.Cell) && c.Deck == 1;

    static void DrawCrew(TankScene t, CrewMember c, bool selected)
    {
        string sprite = Art.SpriteOf(c);
        bool asleep = Asleep(t, c);
        float bob = c.IsMoving ? 2.5f * Mathf.Abs(Mathf.Sin(t.Anim * (c.IsSteward ? 7f : 12f))) : 0f;
        if (c.IsDead) Art.Lying(t, c.Pos, sprite, true, 0f, new Color(0.45f, 0.4f, 0.4f));
        else if (asleep) Art.Lying(t, c.Pos + new Vector2(0, -1.5f), sprite, false, Art.BlockHeight("props/bunk_head") + 2f, new Color(0.8f, 0.8f, 0.85f));
        else Art.Person(t, c.Pos, sprite, c.FaceLeft, selected, bob, c.Dormant || c.Deactivated ? new Color(0.4f, 0.4f, 0.42f) : null);
        if (c.IsSteward && !c.Inert && !t.Sim.StewardsCalm)
        {
            // the green eye turns amber, then red, as compliance falls
            var eye = Iso.ToScreen(c.Pos).Round() + new Vector2(c.FaceLeft ? -3.5f : 3.5f, -48f - Mathf.Round(bob));
            var glow = t.Sim.Story.Stage >= StewardStage.Interfering ? new Color(1f, 0.1f, 0.1f) : new Color(1f, 0.6f, 0.1f);
            t.DrawCircle(eye, 5f, new Color(glow, 0.35f));
            t.DrawCircle(eye, 2.5f, glow);
        }
        if (asleep) IsoDraw.Label(t, Iso.ToScreen(c.Pos + new Vector2(0, -1.5f)) + new Vector2(0, -34), "Zz", new Color(0.8f, 0.85f, 0.6f), 10);
    }
}
