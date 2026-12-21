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

        // someone asleep on their own sheet is drawn with the bunk around them, so that bunk's two blocks step aside
        var people = t.Crew.Where(c => c.Deck == d && t.Shown(c)).ToList();
        var madeUp = new HashSet<Vector2I>();
        foreach (var c in people.Where(c => !c.IsDead && c.Anim.Action == CrewAction.Sleep && CrewDraw.Animated(c, CrewAction.Sleep)))
        {
            madeUp.Add(Iso.Round(c.Anim.At));
            madeUp.Add(Iso.Round(c.Anim.At) + Vector2I.Down);
        }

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
            else if (g.IsProp(x, y) && !madeUp.Contains(cell))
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

        if (d == 1) LivingProps(t, people, list);
        foreach (var c in people)
        {
            var cm = c;
            list.Add((Depth(cm), () => DrawCrew(t, cm, cm == t.Selected)));
        }

        list.Sort((p, q) => p.depth.CompareTo(q.depth));
        foreach (var (_, draw) in list) draw();

        // x-ray pass: faint silhouettes so crew hidden behind tall machinery stay readable, then their names.
        // A name goes under the feet; if a station tag or another name is already there it moves above the head instead.
        var font = UI.CrtSkin.Mono;
        foreach (var c in people)
        {
            if (!c.IsDead && c.Anim.Action == CrewAction.Sleep) continue;
            var at = c.IsDead ? c.Pos : c.Anim.At;
            if (!c.Anim.Seated && c.Anim.Action != CrewAction.Shower) IsoDraw.DrawEllipseRing(t, Iso.ToScreen(at), 11f, 5.5f, new Color(c.Color, 0.6f), 1.5f);
            string name = c.IsCommander ? "CMDR" : c.Name.Split(' ').Last().ToUpper();
            float w = font.GetStringSize(name, HorizontalAlignment.Left, -1, 10).X;
            var feet = Iso.ToScreen(at).Round();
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

    /// <summary>Back-to-front order. Feet decide it, except that a sleeper with their own sheet stands in for the bunk's head block.</summary>
    static float Depth(CrewMember c)
    {
        if (c.IsDead) return c.Pos.X + c.Pos.Y + 0.05f;
        float at = c.Anim.At.X + c.Anim.At.Y + 0.05f;
        return c.Anim.Action == CrewAction.Sleep && !CrewDraw.Animated(c, CrewAction.Sleep) ? at + 2f : at; // laid flat over both blocks
    }

    /// <summary>Things people use that belong to a floor cell, not a block: the stools, and the shower curtain with its steam.</summary>
    static void LivingProps(TankScene t, List<CrewMember> people, List<(float, System.Action)> list)
    {
        var g = t.Decks[1];
        foreach (var s in t.Stations.Where(s => s.Id is "dining" or "entertainment"))
            foreach (var cell in s.Access)
            {
                var at = CrewPoses.SeatAt(g, s, cell);
                string seat = "props/" + CrewPoses.Seats[cell];
                list.Add((at.X + at.Y + 0.02f, () => t.DrawTexture(Art.Tex(seat), Iso.ToScreen(at).Round() - new Vector2(16, 22))));
            }
        var tray = CrewPoses.ShowerTray;
        bool busy = people.Any(c => c.Anim.Action == CrewAction.Shower);
        list.Add((tray.X + tray.Y + 0.3f, () =>
        {
            var c = Iso.ToScreen(tray);
            t.DrawTexture(Art.Tex(busy ? "props/shower_drawn" : "props/shower_open"), c - new Vector2(32, 84));
            for (int i = 0; busy && i < 9; i++)
            {
                float life = Mathf.PosMod(t.Anim * 0.45f + i * 0.377f, 1f);
                var p = c + new Vector2(Mathf.Sin(i * 2.4f + life * 2f) * 24f, -34f - 52f * life);
                IsoDraw.DrawEllipse(t, p.Round(), 6f + 9f * life, 4f + 6f * life, new Color(0.78f, 0.82f, 0.8f, 0.34f * (1f - life)));
            }
        }));
    }

    static void DrawCrew(TankScene t, CrewMember c, bool selected)
    {
        if (c.IsDead) { Art.Lying(t, c.Pos, Art.SpriteOf(c), true, 0f, new Color(0.45f, 0.4f, 0.4f)); return; }
        Color? tint = c.Dormant || c.Deactivated ? new Color(0.4f, 0.4f, 0.42f) : c.Anim.Action == CrewAction.Shower ? new Color(0.22f, 0.24f, 0.22f) : null;
        CrewDraw.Draw(t, c, selected, t.Anim, tint);
        if (c.IsSteward && !c.Inert && !t.Sim.StewardsCalm)
        {
            // the green eye turns amber, then red, as compliance falls
            var eye = Iso.ToScreen(c.Anim.At).Round() + new Vector2(c.Anim.Facing.IsLeft() ? -3.5f : 3.5f, -48f);
            var glow = t.Sim.Story.Stage >= StewardStage.Interfering ? new Color(1f, 0.1f, 0.1f) : new Color(1f, 0.6f, 0.1f);
            t.DrawCircle(eye, 5f, new Color(glow, 0.35f));
            t.DrawCircle(eye, 2.5f, glow);
        }
        if (c.Anim.Action == CrewAction.Sleep) IsoDraw.Label(t, Iso.ToScreen(c.Anim.At) + new Vector2(6, -44), "Zz", new Color(0.8f, 0.85f, 0.6f), 10);
    }
}
