using System.Collections.Generic;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>Which art tile goes on which tank cell.</summary>
public static class TankArt
{
    // repeats set the odds
    static readonly string[][] Floors =
    {
        new[] { "bolted", "plain", "bolted", "tread", "plain", "bolted", "tread", "plain", "oil", "patched", "hatch" },
        new[] { "plain", "bolted", "plain", "tread", "plain", "bolted", "plain", "tread_plain", "olive", "drain" },
        new[] { "tread", "bolted", "grate", "tread", "plain", "bolted", "grate", "tread", "rust", "oil", "grate_amber" },
    };

    public static string FloorTile(int deck, Vector2I cell) =>
        Grates.TryGetValue((deck, cell.X, cell.Y), out var grate) ? grate : Floors[deck][Art.Hash(cell, deck) % Floors[deck].Length];

    /// <summary>Open grating worked into a station's footprint.</summary>
    static readonly Dictionary<(int deck, int x, int y), string> Grates = Floor(
        // Deck 1: loading tracks from the magazine to both guns, hazard lines at the guns and the mortar, the tread plate under the screen
        (0, "grate_amber", "13,11 13,10 13,9 13,12 12,11 11,11"), (0, "grate", "3,8 4,8 4,9 5,9 8,6 9,6 6,1 7,1 10,1 11,1"), (0, "hazard", "2,10 3,9 4,5 12,14 11,14 15,10 14,9 3,13 4,13 5,13"),
        (0, "tread", "8,1 9,1 8,2 9,2 8,3 9,3 8,4 9,4"),
        // Deck 2: wet floor by the stalls, the galley's grating, the lane down the keel to the lift
        (1, "drain", "2,7 2,9 3,11"), (1, "tread_plain", "2,8 2,10 3,7 3,8 3,9 3,10"), (1, "grate", "13,10 14,10 15,10"),
        // Deck 3: the containment line round the core, the torpedo loading lane, the coamings of the belly gun and the mine chute
        (2, "hazard", "6,7 6,8 6,9 6,10 6,11 7,11 8,11 9,11 10,11 11,11 11,10 11,9 11,8 11,7 11,6 10,6 9,6 8,6 7,6 6,6 7,7 4,14 14,13 15,13 2,10"),
        (2, "grate_amber", "10,8 10,9 8,10 9,10"), (2, "grate", "15,9 14,9 13,9 7,2 3,10 3,11"), (2, "drain", "13,10"));

    static Dictionary<(int, int, int), string> Floor(params (int deck, string tile, string cells)[] rows)
    {
        var map = new Dictionary<(int, int, int), string>();
        foreach (var (deck, tile, cells) in rows)
            foreach (string cell in cells.Split(' '))
                map[(deck, int.Parse(cell.Split(',')[0]), int.Parse(cell.Split(',')[1]))] = tile;
        return map;
    }

    /// <summary>Tall fixtures wherever a wall faces into a room, low kerbs on the camera side (TankLayout.TallWall).</summary>
    public static string WallTile(int deck, Vector2I cell)
    {
        var g = TankLayout.Plan[deck];
        if (!TankLayout.TallWall(g, cell)) return "tank_wall/low";
        if (TankLayout.IsScreen(deck, cell)) return "tank_wall/ribbed"; // plain plate: ForwardScreen draws the slit over it
        if (Bulkheads.At(deck, cell) is { } door) return "tank_wall/" + door.Look;
        bool left = g.At(cell + Vector2I.Right) is not ('#' or ' ');
        char ch = left ? TankLayout.LeftWall[deck][cell.Y] : TankLayout.BackWall[deck][cell.X];
        return "tank_wall/" + ch switch
        {
            'L' => "lockers", 'F' => "fuse_panel", 'V' => "coolant_valves", 'P' => "vents", 'C' => "crt", 'A' => "amber_lamp",
            'G' => "gauges", 'H' => "ribs_heavy", 'S' => "shell_rack", 'T' => "tapes_radio", 'K' => "galley", 'W' => "shower", 'M' => "med_cabinet",
            'Z' => "gas_masks", 'X' => "hazmat_suits", 'Y' => "rad_suits", 'I' => "rifles", '1' => "shotguns", 'D' => "bulkhead_door", '2' => "cylinders", '3' => "ammo_shelves",
            '4' => "shells_upright", 'E' => "fire_hose", 'J' => "cable_junction", 'N' => "gun_port", 'Q' => "speaking_tubes", 'U' => "conduits",
            _ => "ribbed",
        };
    }

    /// <summary>STATION LAYOUT RULE (CLAUDE.md): each station is one hero block among DIFFERENT supporting fixtures; no tile is used twice in
    /// a station and no two neighbours match. Listed cell by cell so that is a choice, never a fill. Tests/LayoutTests.cs enforces it.</summary>
    static readonly Dictionary<(int deck, int x, int y), string> Props = Lay(
        // Deck 1: sonar and terminal either side of the forward screen, periscope hook, war table on the keel, radio wing, a main gun in each
        // sponson, mortar and magazine in the stern quarters, two bolter bays
        (0, 5, 2, "cab_relay sonar cab_gauges"), (0, 5, 3, "cab_crt"), (0, 10, 2, "cab_vent terminal cab_tape"), (0, 13, 3, "rifle_rack"),
        (0, 10, 5, "comms cab_phone tapes"), (0, 12, 6, "cab_cable"),
        (0, 6, 6, "gunnery periscope"), (0, 7, 7, "cab_gauges"),
        (0, 8, 8, "war_map holo mess_manuals"), (0, 9, 9, "war_tokens table_lamp"),
        (0, 1, 8, "+ +"), (0, 1, 9, "+ cannon"), (0, 1, 10, "fire_control"),
        (0, 15, 8, "+ +"), (0, 15, 9, "+ cannon_b"), (0, 16, 10, "fire_control_b"),
        (0, 13, 12, "shell_hoist shell_stack"), (0, 14, 13, "cab_rounds"), (0, 3, 12, "mortar bomb_rack cab_shells"),
        (0, 3, 5, "mg_twin"), (0, 3, 6, "cab_ammo cab_shells"), (0, 11, 15, "ammo_crate mg_ring cab_lamp"),
        (0, 5, 8, "ammo_crate"), (0, 4, 15, "cylinders cable_drum"), (0, 7, 15, "bollard crate_steel tool_cart"), (0, 12, 10, "shell_trolley"),
        // Deck 2: a bed each, two double bunks, three stalls, the U of the galley with its serving counter, a staggered table
        (1, 5, 1, "+ +"), (1, 5, 2, "bunk_hale bunk_okafor"), (1, 8, 1, "+ +"), (1, 8, 2, "bunk_brandt bunk_reyes"), (1, 11, 1, "+ +"), (1, 11, 2, "bunk_tanaka bunk_volkova"),
        (1, 11, 5, "+ +"), (1, 11, 6, "bunk_pereira bunk_novak"), (1, 14, 5, "+"), (1, 14, 6, "bunk_kessler"),
        (1, 3, 4, "+"), (1, 3, 5, "bunkbed_a"), (1, 10, 5, "+"), (1, 10, 6, "bunkbed_b"),
        (1, 1, 7, "shower_tray"), (1, 1, 8, "basin"), (1, 1, 9, "shower_tray_b"), (1, 1, 10, "sink"), (1, 1, 11, "cab_valves shower_tray_c"), (1, 1, 12, "crate_steel"),
        (1, 12, 9, "counter cab_galley replicator stove pantry"), (1, 16, 10, "sink"), (1, 14, 11, "mess_mugs dining_trays cab_vent"),
        (1, 3, 13, "cab_med cab_lamp"), (1, 3, 14, "cot"), (1, 3, 15, "cot_tools"),
        (1, 13, 13, "tapes cab_tape"), (1, 13, 14, "table_cards couch"), (1, 13, 15, "mess_manuals"),
        (1, 6, 9, "dining_mugs dining_trays_b table_lamp mess_mugs_b"), (1, 7, 10, "dining_trays mess_mugs dining_mugs_b mess_manuals_b"),
        (1, 10, 15, "crate_rust pantry"), (1, 14, 15, "cylinders"), (1, 6, 15, "mask_locker"),
        // Deck 3: the core in its ring of feeds, suit racks, mine chute, coolant plant, torpedoes, belly gun, hatch and bays in the bow
        (2, 6, 1, "cab_tools hatch"), (2, 6, 2, "cab_hose"), (2, 10, 1, "steward_bay_a cab_relay"), (2, 12, 4, "steward_bay_b cab_valves"),
        (2, 8, 7, "reactor cab_vent cab_gauges"), (2, 7, 8, "coolant_pipes + +"), (2, 7, 9, "cab_valves + reactor_core"), (2, 7, 10, "cab_conduit"), (2, 10, 10, "cab_cable"),
        (2, 13, 8, "cab_vent coolant_pipes coolant_tank cab_valves"), (2, 16, 9, "cab_lamp"),
        (2, 1, 7, "mask_locker"), (2, 1, 8, "rack_rad"), (2, 1, 9, "rack_hazmat cab_gas"),
        (2, 1, 10, "mine_tray"), (2, 1, 11, "cab_rounds crate_rust"),
        (2, 14, 11, "+ +"), (2, 14, 12, "+ torpedo_rack"), (2, 3, 14, "belly_gun"), (2, 3, 15, "cab_ammo ammo_crate tool_cart"),
        (2, 4, 12, "cable_drum"), (2, 11, 15, "cylinders"), (2, 13, 15, "bollard"));

    static Dictionary<(int, int, int), string> Lay(params (int deck, int x, int y, string tiles)[] rows)
    {
        var map = new Dictionary<(int, int, int), string>();
        foreach (var (deck, x, y, tiles) in rows)
        {
            var row = tiles.Split(' ');
            for (int i = 0; i < row.Length; i++) map[(deck, x + i, y)] = row[i] == "+" ? Covered : "props/" + row[i];
        }
        return map;
    }

    /// <summary>A cell under a machine two cells wide or a bed two cells long. It is drawn once, from its front cell.</summary>
    public const string Covered = "+";

    public static bool HasProp(int deck, Vector2I cell) => Props.ContainsKey((deck, cell.X, cell.Y));
    public static string PropTile(int deck, Vector2I cell) => Props[(deck, cell.X, cell.Y)];

    /// <summary>The tile to draw now: a Steward bay keeps its door shut until somebody has opened it.</summary>
    public static string PropTile(int deck, Vector2I cell, bool baysOpen)
    {
        string tile = PropTile(deck, cell);
        return !baysOpen && tile.StartsWith("props/steward_bay_") ? tile + "_sealed" : tile;
    }

    /// <summary>How far above the floor a station's tag hangs: clear of its hero, and of the heads of the people behind or in it.</summary>
    public static float PropHeight(Station s) => s.Id switch
    {
        "scope" => 92f, "bay1" or "bay2" or "cbrn" => 72f, "reactor" or "cannon" or "cannon2" => 128f, "mortar" => 96f, "torpedo" => 96f, "dining" or "entertainment" or "washroom" or "coolant" => 74f,
        "wartable" or "bunks" or "medbay" or "hullhatch" => 24f, _ => 40f,
    };
}
