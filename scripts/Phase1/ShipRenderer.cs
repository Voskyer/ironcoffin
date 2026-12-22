using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase1;

/// <summary>Draws the ship deck in strict 2:1 iso: floors first, then depth-sorted walls, props, loot and crew.</summary>
public static class ShipRenderer
{
    static readonly Color HatchA = new(1f, 0.85f, 0.5f), HatchB = new(1f, 0.4f, 0.3f);

    // repeats set the odds: mostly clean, with ten years of mess here and there
    static readonly string[] Grates = { "grate", "grate_clean", "grate", "grate_clean", "grate", "grate_clean", "grate_bright", "grate_rust", "grate_cable", "grate_note", "grate_amber", "grate_pipes" };
    static readonly string[] Plates = { "plate_clean", "plate_scuffed", "plate_clean", "plate_worn", "plate_clean", "plate_scuffed", "plate_clean", "plate_oil", "plate_hatch", "plate_drain", "plate_litter" };
    static readonly string[] Walls = { "padded_rolls", "ribbed", "octagon_panel", "locker_open", "crt", "ribbed", "pipes_vent", "notes_photos", "padded_rolls", "lockers", "fuse_cables", "galley_shelf", "amber_lamp", "cassette_drawers", "crates", "intercom", "valves" };

    static string Pick(string[] set, Vector2I cell, int salt = 0) => set[Art.Hash(cell, salt) % set.Length];

    // one hero block among different neighbours, read left to right, top row first (see the Station layout rule in CLAUDE.md)
    static readonly Dictionary<char, string[]> Stations = new()
    {
        ['A'] = new[] { "cab_crt", "cab_tape", "terminal", "comms" },
        ['B'] = new[] { "war_map", "mess_manuals", "holo", "tapes" },
        ['T'] = new[] { "mess_mugs", "table_cards", "dining_trays", "mess_manuals_b", "table_lamp", "dining_mugs",
                        "mess_manuals", "dining_mugs_b", "mess_mugs_b", "table_lamp_b", "dining_trays_b", "table_cards_b" },
    };

    /// <summary>Tall fixtures on the two back walls, walking the list so neighbours never repeat; low kerbs elsewhere.</summary>
    public static string WallTile(Vector2I cell) =>
        cell.X == 0 || cell.Y == 0 ? "ship_wall/" + Walls[(cell.X + cell.Y * 5 + 3) % Walls.Length] : "ship_wall/low";

    public static string PropTile(char ch, Vector2I cell, DeckGrid g)
    {
        if (ch == 'V') return g.At(cell.X - 1, cell.Y) == 'V' ? "simpod_c" : "simpod_b"; // two drill pods, wired to the holo table
        if (ch == 'P') return g.At(cell.X - 1, cell.Y) == 'P' ? "props/pod_" + ShipLayout.PodOwner(cell + Vector2I.Left) : Phase2.TankArt.Covered; // one 1x2 picture, drawn from the foot
        if (!Stations.TryGetValue(ch, out var tiles)) return "props/" + (g.At(cell.X - 1, cell.Y) == ch ? "crate_rust" : "crate_steel");
        var (min, max) = g.PropBounds(ch);
        return "props/" + tiles[(cell.Y - min.Y) * (max.X - min.X + 1) + cell.X - min.X];
    }

    /// <summary>A hypersleep pod, with its owner breathing in it until somebody wakes them.</summary>
    static void Pod(ShipScene s, GameState st, Vector2I foot, string tile, float t)
    {
        var who = s.Opening is { Staged: true, Beat.Sleepers: false } ? null : st.Crew.FirstOrDefault(c => c.Status == CrewStatus.Asleep && ShipLayout.PodOf(c.Id) == foot + Vector2I.Left);
        if (who == null) { Art.Block(s, foot, tile); return; }
        var sheet = Art.Tex($"people/{who.Id}/sleep_pod");
        int frames = sheet.GetWidth() / 128, step = (int)(t * 2.5f) % (2 * frames - 2);
        s.DrawTextureRectRegion(sheet, new Rect2(Iso.ToScreen(foot) - new Vector2(64, 68), 128, 84), new Rect2((step < frames ? step : 2 * frames - 2 - step) * 128, 0, 128, 84));
    }

    public static void Draw(ShipScene s, GameState st, float t)
    {
        var g = s.Grid;
        float pulse = AlertGlow.Breath(t);

        for (int y = 0; y < g.Height; y++)
        for (int x = 0; x < g.Width; x++)
        {
            char ch = g.At(x, y);
            if (ch == ' ' || ch == '#') continue;
            var cell = new Vector2I(x, y);
            if (ch == 'H') Art.Floor(s, cell, "ship_floor/plate_hazard", HatchA.Lerp(HatchB, pulse));
            else Art.Floor(s, cell, "ship_floor/" + Pick(ch == ',' ? Grates : Plates, cell));
        }
        foreach (var (label, at) in ShipLayout.Rooms)
            IsoDraw.Stencil(s, at, label, new Color(0.8f, 0.78f, 0.66f, 0.5f), 14);
        IsoDraw.Glow(s, new Vector2(27.5f, 8f), new Color(1f, 0.45f, 0.1f), 70f + 10f * pulse);

        // depth-sorted drawables
        var list = new List<(float depth, System.Action draw)>();
        for (int y = 0; y < g.Height; y++)
        for (int x = 0; x < g.Width; x++)
        {
            char ch = g.At(x, y);
            var cell = new Vector2I(x, y);
            if (ch == '#')
            {
                string tile = WallTile(cell);
                list.Add((x + y - 0.01f, () => Art.Block(s, cell, tile)));
            }
            else if (g.IsProp(x, y))
            {
                // per-cell blocks keep depth sorting correct against crew; seams read as bolted panels
                string tile = PropTile(ch, cell, g);
                if (tile == Phase2.TankArt.Covered) continue;
                if (ch == 'P') { list.Add((x + y, () => Pod(s, st, cell, tile, t))); continue; }
                if (ch != 'V') { list.Add((x + y, () => Art.Block(s, cell, tile))); continue; }
                var rider = st.Crew.FirstOrDefault(c => c.Anim.Action == CrewAction.Simulate && c.Cell == cell);
                Phase2.SimBay.Pod(s, cell, tile, Facing.SW, rider, 1f, t, list);
            }
        }

        foreach (var it in s.Loot)
        {
            var item = it;
            // the sprite's footprint is a diamond half as deep as the sprite is wide; its front corner is the bottom row
            var tex = Art.Tex(item.Def.Sprite);
            float front = Mathf.Min(tex.GetWidth() * 0.25f, 14f);
            list.Add((item.Cell.X + item.Cell.Y + 0.02f, () =>
            {
                var at = Iso.ToScreen(item.Cell);
                IsoDraw.Glow(s, item.Cell, item.Def.Color, 26f + 3f * pulse);
                IsoDraw.DrawEllipse(s, at + new Vector2(0, 1), tex.GetWidth() * 0.5f, front, new Color(0, 0, 0, 0.45f));
                s.DrawTexture(tex, (at + new Vector2(-tex.GetWidth() / 2f, front - tex.GetHeight())).Round());
            }));
        }

        foreach (var c in st.Crew)
        {
            if (c.Status == CrewStatus.Boarded || s.Opening?.Hidden(c) == true) continue;
            var cm = c;
            bool staged = s.Opening is { Staged: true }; // the cold open: awake and about their chores
            bool slumped = !staged && cm.Status is CrewStatus.Asleep or CrewStatus.Lax, inPod = !staged && cm.Status == CrewStatus.Asleep;
            list.Add((cm.Pos.X + cm.Pos.Y + 0.05f, () =>
            {
                if (!inPod) CrewDraw.Draw(s, cm, false, t); // a sleeper is part of their pod's picture
                if (slumped)
                {
                    IsoDraw.Marker(s, cm.Pos, new Color(1f, 0.85f, 0.2f), Mathf.Sin(t * 5f), inPod ? 34f : 62f);
                    IsoDraw.Label(s, Iso.ToScreen(cm.Pos) + new Vector2(0, inPod ? -52 : -80), "Zz " + cm.Name.Split(' ')[0], new Color(1f, 0.9f, 0.5f), 11);
                }
                else if (cm.Status == CrewStatus.Abandoned)
                    IsoDraw.Label(s, Iso.ToScreen(cm.Pos) + new Vector2(0, -64), "ABANDONED", new Color(1f, 0.3f, 0.3f), 11);
            }));
        }

        var cmdr = st.Commander;
        if (s.Opening?.Hidden(cmdr) != true) list.Add((cmdr.Pos.X + cmdr.Pos.Y + 0.06f, () =>
        {
            CrewDraw.Draw(s, cmdr, true, t);
            IsoDraw.Label(s, Iso.ToScreen(cmdr.Pos) + new Vector2(0, -66), cmdr.Surname, new Color(1f, 0.85f, 0.4f), 11);
        }));

        list.Sort((a, b) => a.depth.CompareTo(b.depth));
        foreach (var (_, draw) in list) draw();

        IsoDraw.Label(s, Iso.ToScreen(new Vector2(27.5f, 8f)) + new Vector2(0, -60), "DROP HATCH", new Color(1f, 0.6f, 0.2f), 14);
    }
}
