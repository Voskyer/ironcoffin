using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>Draws ONLY the current deck in 2:1 iso (no lower-deck occlusion). Bolted bulkheads, no windows.</summary>
public static class TankRenderer
{
    public static void Draw(TankScene t)
    {
        int d = t.CurrentDeck;
        var g = t.Decks[d];
        var stations = t.Stations.Where(s => s.Deck == d).ToList();
        var access = new HashSet<Vector2I>(stations.SelectMany(s => s.Access));

        if (Rooms.Is(d)) RoomArt.Hull(t, d); else HullForm.Draw(t, d);
        for (int y = 0; y < g.Height; y++)
        for (int x = 0; x < g.Width; x++)
        {
            char ch = g.At(x, y);
            if (!DeckGrid.IsWalkableChar(ch)) continue;
            var cell = new Vector2I(x, y);
            if (ch == 'L') Art.Floor(t, cell, "tank_floor/plain", new Color(0.25f, 0.25f, 0.27f)); // the cage of the crew lift stands on these (CrewLiftArt)
            else Art.Floor(t, cell, "tank_floor/" + TankArt.FloorTile(d, cell));
            if (access.Contains(cell))
            {
                var dm = Iso.Diamond(Iso.ToScreen(cell), 0, 0.7f);
                t.DrawPolyline(new[] { dm[0], dm[1], dm[2], dm[3], dm[0] }, new Color(0.9f, 0.8f, 0.3f, 0.35f), 1.5f);
            }
        }
        TankDressing.Floor(t, d);
        if (Rooms.Is(d)) RoomArt.Floor(t, d);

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
                string tile = Bulkheads.At(d, cell) is { } door && Rooms.Open(t.Sim, door.Id) ? "tank_wall/door_open" : TankArt.WallTile(d, cell);
                list.Add((x + y - 0.01f, () => Art.Block(t, cell, tile)));
            }
            else if (g.IsProp(x, y) && !madeUp.Contains(cell))
            {
                string tile = TankArt.PropTile(d, cell, t.Sim.StewardsKnown);
                if (tile == TankArt.Covered) continue;
                bool dead = ch is 'G' or 'Q' && t.Sim.Story.Stage == StewardStage.Offline; // no power in the bays until the Stewards wake
                if (tile == "props/cargo_lift")
                {
                    list.Add((x + y - 0.5f, () => { if (t.Outing is { } trip) trip.DrawLift(t); else Art.Block(t, cell, Outing.Picture(t.Sim)); }));
                    continue;
                }
                bool core = tile == "props/reactor_core";
                // a machine two cells wide hangs from its front cell, but people beside that cell are in front of the rest of it
                float depth = Art.Tex(tile).GetWidth() > 64 ? x + y - 0.5f : x + y;
                list.Add((depth, () => { Art.Block(t, cell, tile, 0f, dead ? new Color(0.72f, 0.76f, 0.82f) : null); if (core) TankDressing.CoreLight(t); }));
            }
        }

        // the slit is part of the bow wall: in front of its blocks, behind everything on the deck
        if (d == TankLayout.ScreenDeck) list.Add((TankLayout.ScreenTo + TankLayout.ScreenRow + 0.4f, () => ForwardScreen.Draw(t)));
        TankDressing.Seats(t, d, people, list);
        if (d == CrewPoses.Command) SimBay.Draw(t, people, list);
        TankSigns.Add(t, d, list);
        Passengers.Add(t, d, list);
        Newcomers.Add(t, d, list);
        CrewLiftArt.Add(t, d, people, list);
        if (Rooms.Is(d)) RoomArt.Live(t, d, list);
        if (d == Outing.Deck) t.Outing?.DrawPeople(t, list);
        foreach (var c in people)
        {
            var cm = c;
            if (CrewLift.Caged(c)) continue; // drawn inside the cage, behind its bars
            list.Add((Depth(cm), () => DrawCrew(t, cm, cm == t.Selected)));
        }

        list.Sort((p, q) => p.depth.CompareTo(q.depth));
        foreach (var (_, draw) in list) draw();

        t.HideNoise.Draw(t);

        // x-ray pass: faint silhouettes so crew hidden behind tall machinery stay readable, then their names.
        // A name goes under the feet; if the callout or another name is already there it moves above the head instead.
        var tags = new List<Rect2>();
        if (t.Outing is { } away) { TankSigns.Draw(t, TankSigns.Caption(away.Caption + "   [ENTER] SKIP", Iso.ToScreen(Outing.Middle) + new Vector2(0, 62))); }
        else if (TankSigns.Under(t, t.GetGlobalMousePosition()) is { } callout) { TankSigns.Draw(t, callout); tags.Add(callout.Plate); }
        var font = UI.CrtSkin.Mono;
        foreach (var c in people)
        {
            if (!c.IsDead && c.Anim.Action == CrewAction.Sleep) continue;
            var at = c.IsDead ? c.Pos : c.Anim.At;
            if (!c.Deactivated && !c.Anim.Seated && c.Anim.Action != CrewAction.Shower && !(t.Car.Has(c) && !Rooms.Is(d))) IsoDraw.DrawEllipseRing(t, Iso.ToScreen(at), 11f, 5.5f, new Color(c.Color, 0.6f), 1.5f);
            string name = c.Surname.ToUpper();
            float w = font.GetStringSize(name, HorizontalAlignment.Left, -1, 10).X;
            var feet = Iso.ToScreen(at).Round();
            Rect2 Box(Vector2 at, float room = 5f) => new Rect2(at.X - w / 2f, at.Y - 10f, w, 13f).Grow(room);
            var spots = new[] { feet + new Vector2(0, 21), feet + new Vector2(0, -64), feet + new Vector2(0, 35), feet + new Vector2(0, -78) };
            // a spot with room round it if there is one; in a crowd, the spot that covers least
            float Covered(Vector2 p) => tags.Sum(r => r.Intersection(Box(p, 0f)).Area);
            var spot = spots.Where(p => !tags.Any(r => r.Intersects(Box(p)))).DefaultIfEmpty(spots.MinBy(Covered)).First();
            tags.Add(Box(spot, 1f));
            IsoDraw.Label(t, spot, name, c == t.Selected ? new Color(1f, 0.85f, 0.3f) : new Color(0.85f, 0.85f, 0.8f), 10);
        }

        if (t.Selected is { IsMoving: true } sel && sel.Destination is { } dest)
        {
            var from = Iso.ToScreen(sel.Pos);
            if (sel.Deck == d && dest.Deck == d)
                t.DrawDashedLine(from, Iso.ToScreen(dest.Cell), new Color(1f, 0.85f, 0.3f, 0.7f), 2f, 6f);
        }
    }

    /// <summary>Back-to-front order. Feet decide it, except that a sleeper with their own sheet stands in for the bunk's head block.</summary>
    static float Depth(CrewMember c)
    {
        if (c.IsDead || c.IsSteward) return c.Pos.X + c.Pos.Y + 0.05f; // backed into a bay, a Steward still stands in front of the cabinet beside it
        float at = c.Anim.At.X + c.Anim.At.Y + 0.05f;
        return c.Anim.Action == CrewAction.Sleep && !CrewDraw.Animated(c, CrewAction.Sleep) ? at + 2f : at; // laid flat over both blocks
    }

    internal static void DrawCrew(TankScene t, CrewMember c, bool selected, Color? shade = null, int cut = 0)
    {
        if (c.IsDead) { Art.Lying(t, c.Pos, Art.SpriteOf(c), true, 0f, new Color(0.45f, 0.4f, 0.4f)); return; }
        Color? tint = c.IsSteward ? StewardLook.Tint(c) : c.Anim.Action == CrewAction.Shower ? new Color(0.22f, 0.24f, 0.22f) : null;
        CrewDraw.Draw(t, c, selected, t.Anim, shade ?? tint, cut);
        if (c.IsSteward && shade == null) StewardLook.Effects(t, c, t.Anim);
        if (c.Anim.Action == CrewAction.Sleep) IsoDraw.Label(t, Iso.ToScreen(c.Anim.At) + new Vector2(6, -44), "Zz", new Color(0.8f, 0.85f, 0.6f), 10);
    }
}
