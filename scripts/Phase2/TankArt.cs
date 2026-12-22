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
        // Deck 1: loading track from the magazine to the breech, hazard lines at the guns
        (0, "grate_amber", "15,7 16,8 16,9 14,8 13,8"), (0, "grate", "3,7 5,6 5,7 12,9 12,10"), (0, "hazard", "2,8 6,13 5,13 7,13 14,11 15,11 13,11"),
        // Deck 2: wet floor by the stalls, the galley's grating, the lane to the lift
        (1, "drain", "2,5 2,7 3,9"), (1, "tread_plain", "2,6 2,8 3,5 3,6 3,7 3,8"), (1, "grate", "15,8 16,8 17,8"),
        // Deck 3: the containment line round the core, the torpedo loading lane, the belly gun's coaming
        (2, "hazard", "5,5 5,6 5,7 5,8 5,9 6,9 7,9 8,9 9,9 10,9 10,8 10,7 10,6 10,5 10,4 9,4 8,4 7,4 6,4 5,4 6,5 5,12 14,12 15,12"),
        (2, "grate_amber", "9,6 9,7 7,8 8,8"), (2, "grate", "15,7 14,7 13,7 2,2"), (2, "drain", "13,8"));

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
        // Deck 1: U-shaped sonar alcove, terminal, radio nook, periscope hook, war table, gun deck, two bolter bays
        (0, 1, 1, "cab_relay sonar cab_gauges"), (0, 1, 2, "cab_crt"), (0, 5, 1, "cab_vent terminal cab_tape"), (0, 9, 1, "rifle_rack"),
        (0, 11, 3, "cab_phone comms tapes"), (0, 13, 4, "cab_cable"),
        (0, 3, 6, "gunnery periscope"), (0, 4, 7, "cab_gauges"), (0, 4, 8, "cab_shells"),
        (0, 8, 6, "war_map holo mess_manuals"), (0, 9, 7, "war_tokens table_lamp"),
        (0, 14, 6, "cab_rounds shell_stack shell_hoist"), (0, 16, 7, "ammo_crate"), (0, 13, 9, "+ +"), (0, 13, 10, "+ cannon fire_control"),
        (0, 1, 8, "mg_twin"), (0, 1, 9, "cab_ammo cab_shells"), (0, 5, 14, "ammo_crate mg_ring cab_lamp"),
        (0, 15, 8, "shell_trolley"), (0, 4, 10, "cable_drum"), (0, 16, 12, "tool_cart"), (0, 12, 13, "bollard"), (0, 4, 14, "cylinders"), (0, 11, 14, "bomb_rack crate_steel"), (0, 13, 14, "mask_locker"),
        // Deck 2: a bunk each and two spare towers, three stalls, the U of the galley with its serving counter, a staggered table
        (1, 1, 1, "bunk_head_hale bunk_head_okafor"), (1, 1, 2, "bunk_foot_hale bunk_foot_okafor"),
        (1, 4, 1, "bunk_head_brandt bunk_head_reyes"), (1, 4, 2, "bunk_foot_brandt bunk_foot_reyes"),
        (1, 7, 1, "bunk_head_tanaka bunk_head_volkova"), (1, 7, 2, "bunk_foot_tanaka bunk_foot_volkova"),
        (1, 12, 3, "bunk_head_pereira bunk_head_novak"), (1, 12, 4, "bunk_foot_pereira bunk_foot_novak"), (1, 15, 3, "bunk_head_kessler bunk_tower_b"), (1, 15, 4, "bunk_foot_kessler"),
        (1, 10, 1, "bunk_tower_a"),
        (1, 1, 5, "shower_tray"), (1, 1, 6, "basin"), (1, 1, 7, "shower_tray_b"), (1, 1, 8, "sink"), (1, 1, 9, "cab_valves shower_tray_c"), (1, 1, 10, "crate_steel"),
        (1, 14, 7, "counter cab_galley replicator stove pantry"), (1, 18, 8, "sink"), (1, 16, 9, "mess_mugs dining_trays cab_vent"),
        (1, 4, 11, "cab_med cab_lamp"), (1, 4, 12, "cab_gauges"), (1, 4, 13, "cot"), (1, 4, 14, "cot_tools"),
        (1, 17, 11, "tapes cab_tape"), (1, 17, 12, "table_cards couch"), (1, 17, 13, "mess_manuals cab_lamp"),
        (1, 7, 7, "dining_mugs dining_trays_b table_lamp mess_mugs_b"), (1, 8, 8, "dining_trays mess_mugs dining_mugs_b mess_manuals_b"),
        (1, 11, 14, "pantry crate_rust crate_steel"), (1, 6, 14, "cylinders"), (1, 8, 14, "mask_locker"),
        // Deck 3: the core in its ring of feeds, suit racks, coolant plant, torpedoes, belly gun, hatch corner, two bays
        (2, 1, 1, "cab_tools hatch"), (2, 1, 2, "cab_hose"), (2, 5, 1, "steward_bay_a cab_relay"), (2, 10, 3, "steward_bay_b cab_valves"),
        (2, 7, 5, "reactor cab_vent cab_gauges"), (2, 6, 6, "coolant_pipes + +"), (2, 6, 7, "cab_valves + reactor_core"), (2, 6, 8, "cab_conduit"), (2, 9, 8, "cab_cable"),
        (2, 13, 6, "cab_vent coolant_pipes coolant_tank cab_valves"), (2, 16, 7, "cab_lamp"),
        (2, 1, 5, "mask_locker"), (2, 1, 6, "rack_rad"), (2, 1, 7, "rack_hazmat cab_gas"),
        (2, 14, 10, "+ +"), (2, 14, 11, "+ torpedo_rack"), (2, 4, 12, "belly_gun"), (2, 4, 13, "cab_ammo ammo_crate"),
        (2, 13, 4, "cable_drum"), (2, 4, 14, "crate_steel tool_cart"), (2, 9, 14, "cylinders"), (2, 11, 14, "bollard"));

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

    /// <summary>A cell under a machine two cells wide. The machine is drawn once, from its front cell.</summary>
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
        "scope" => 92f, "bay1" or "bay2" or "cbrn" => 72f, "reactor" or "cannon" => 128f, "torpedo" => 96f, "dining" or "entertainment" or "washroom" or "coolant" => 74f,
        "wartable" or "bunks" or "medbay" or "hullhatch" => 24f, _ => 40f,
    };
}
