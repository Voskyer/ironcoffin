using System.Collections.Generic;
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

    static string PropTile(char ch, Vector2I cell, DeckGrid g) => "props/" + ch switch
    {
        'P' => g.At(cell.X - 1, cell.Y) == 'P' ? "pod_foot" : "pod_head",
        'T' => (cell.X + cell.Y) % 2 == 0 ? "mess_mugs" : "mess_manuals",
        'A' => "comms", 'B' => "holo", _ => Art.Hash(cell) % 2 == 0 ? "crate_rust" : "crate_steel",
    };

    public static void Draw(ShipScene s, GameState st, float t)
    {
        var g = s.Grid;
        float pulse = 0.5f + 0.5f * Mathf.Sin(t * 6f);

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
            IsoDraw.Label(s, Iso.ToScreen(at), label, new Color(0.7f, 0.7f, 0.6f, 0.55f), 11);
        IsoDraw.Glow(s, new Vector2(27.5f, 8f), new Color(1f, 0.45f, 0.1f), 70f + 10f * pulse);

        // depth-sorted drawables
        var list = new List<(float depth, System.Action draw)>();
        var propDone = new HashSet<char>();
        for (int y = 0; y < g.Height; y++)
        for (int x = 0; x < g.Width; x++)
        {
            char ch = g.At(x, y);
            var cell = new Vector2I(x, y);
            if (ch == '#')
            {
                bool back = x == 0 || y == 0;
                // walk the list along the wall so neighbours never repeat
                string tile = back ? "ship_wall/" + Walls[(x + y * 5 + 3) % Walls.Length] : "ship_wall/low";
                list.Add((x + y - 0.01f, () => Art.Block(s, cell, tile)));
            }
            else if (g.IsProp(x, y))
            {
                // per-cell blocks keep depth sorting correct against crew; seams read as bolted panels
                string lbl = ShipLayout.PropLabel(ch), tile = PropTile(ch, cell, g);
                float hgt = Art.BlockHeight(tile);
                list.Add((x + y, () => Art.Block(s, cell, tile)));
                if (lbl != "" && ch != 'P' && propDone.Add(ch))
                {
                    var (min, max) = g.PropBounds(ch);
                    var c = Iso.ToScreen(new Vector2((min.X + max.X) / 2f, (min.Y + max.Y) / 2f));
                    list.Add((max.X + max.Y + 0.5f, () => IsoDraw.Label(s, c + new Vector2(0, -hgt - 8), lbl, new Color(0.8f, 0.8f, 0.7f), 10)));
                }
            }
        }

        foreach (var it in s.Loot)
        {
            var item = it;
            float inset = item.Def.Size switch { ItemSize.Small => 0.33f, ItemSize.Medium => 0.24f, _ => 0.12f };
            float h = item.Def.Size switch { ItemSize.Small => 7f, ItemSize.Medium => 12f, _ => 18f };
            list.Add((item.Cell.X + item.Cell.Y + 0.02f, () =>
            {
                IsoDraw.Glow(s, item.Cell, item.Def.Color, 26f);
                IsoDraw.Block(s, item.Cell, h, item.Def.Color, inset);
            }));
        }

        foreach (var c in st.Crew)
        {
            if (c.Status == CrewStatus.Boarded) continue;
            var cm = c;
            bool slumped = cm.Status is CrewStatus.Asleep or CrewStatus.Lax, inPod = cm.Status == CrewStatus.Asleep;
            list.Add((cm.Pos.X + cm.Pos.Y + 0.05f, () =>
            {
                // sleepers lie in the pod just behind the cell they are woken from
                if (inPod) Art.Lying(s, cm.Pos + new Vector2(0.5f, -1f), Art.SpriteOf(cm), true, Art.BlockHeight("props/pod_head") + 2f);
                else Art.Person(s, cm.Pos, Art.SpriteOf(cm), cm.FaceLeft, bob: cm.IsMoving ? 3f * Mathf.Abs(Mathf.Sin(t * 14f)) : 0f);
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
        list.Add((cmdr.Pos.X + cmdr.Pos.Y + 0.06f, () =>
        {
            Art.Person(s, cmdr.Pos, Art.SpriteOf(cmdr), cmdr.FaceLeft, true, s.CommanderMoving ? 3f * Mathf.Abs(Mathf.Sin(t * 16f)) : 0f);
            IsoDraw.Label(s, Iso.ToScreen(cmdr.Pos) + new Vector2(0, -66), "CMDR", new Color(1f, 0.85f, 0.4f), 11);
        }));

        list.Sort((a, b) => a.depth.CompareTo(b.depth));
        foreach (var (_, draw) in list) draw();

        IsoDraw.Label(s, Iso.ToScreen(new Vector2(27.5f, 8f)) + new Vector2(0, -60), "DROP HATCH", new Color(1f, 0.6f, 0.2f), 14);
    }
}
