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
    static readonly Dictionary<(int deck, int x, int y), string> Grates = new()
    {
        [(0, 2, 6)] = "grate", [(2, 5, 4)] = "grate_amber", [(2, 7, 4)] = "grate", [(2, 5, 6)] = "grate", [(2, 7, 6)] = "grate_amber", [(2, 13, 5)] = "drain",
    };

    /// <summary>Tall fixtures on the two back walls, low kerbs in front so the room stays open to the camera.</summary>
    public static string WallTile(int deck, Vector2I cell)
    {
        if (cell.X != 0 && cell.Y != 0) return "tank_wall/low";
        char ch = cell.Y == 0 ? TankLayout.BackWall[deck][cell.X] : TankLayout.LeftWall[deck][cell.Y];
        return "tank_wall/" + ch switch
        {
            'L' => "lockers", 'F' => "fuse_panel", 'V' => "coolant_valves", 'P' => "vents", 'C' => "crt", 'A' => "amber_lamp",
            'G' => "gauges", 'H' => "ribs_heavy", 'S' => "shell_rack", 'T' => "tapes_radio", 'K' => "galley", 'W' => "shower", 'M' => "med_cabinet",
            _ => "ribbed",
        };
    }

    /// <summary>STATION LAYOUT RULE (CLAUDE.md): each station is one hero block among DIFFERENT supporting fixtures; no tile is used twice in
    /// a station and no two neighbours match. Listed cell by cell so that is a choice, never a fill. Tests/LayoutTests.cs enforces it.</summary>
    static readonly Dictionary<(int deck, int x, int y), string> Props = Lay(
        // Deck 1: periscope housing with its shell hoist, relays, gauges and shell locker
        (0, 1, 4, "cab_relay gunnery"), (0, 1, 5, "cab_gauges periscope"), (0, 1, 6, "cab_shells"),
        (0, 3, 1, "cab_relay sonar cab_gauges"), (0, 9, 1, "cab_vent terminal cab_tape"), (0, 13, 1, "comms tapes"),
        (0, 6, 4, "war_map holo tapes"), (0, 6, 5, "mess_manuals war_tokens table_lamp"),
        // Deck 2: a bunk each, one galley line, one table
        (1, 1, 1, "bunk_head_hale bunk_head_okafor"), (1, 1, 2, "bunk_foot_hale bunk_foot_okafor"),
        (1, 4, 1, "bunk_head_brandt bunk_head_reyes"), (1, 4, 2, "bunk_foot_brandt bunk_foot_reyes"),
        (1, 7, 1, "bunk_head_tanaka bunk_head_volkova"), (1, 7, 2, "bunk_foot_tanaka bunk_foot_volkova"),
        (1, 10, 1, "bunk_head_pereira bunk_head_novak bunk_head_kessler"), (1, 10, 2, "bunk_foot_pereira bunk_foot_novak bunk_foot_kessler"),
        (1, 14, 1, "cab_galley replicator stove sink"),
        (1, 1, 4, "cab_vent shower_tray"), (1, 1, 5, "cab_valves basin"),
        (1, 1, 7, "cab_med cot"), (1, 1, 8, "cab_gauges cot_tools"),
        (1, 17, 4, "tapes cab_tape"), (1, 17, 5, "table_cards couch"), (1, 17, 6, "mess_mugs cab_tools"),
        (1, 8, 5, "dining_mugs dining_trays_b table_lamp mess_mugs_b"), (1, 8, 6, "dining_trays mess_mugs dining_mugs_b mess_manuals_b"),
        (1, 1, 10, "pantry crate_rust crate_steel"),
        // Deck 3: one reactor tower with four different feeds, coolant plant, hatch and its tool locker, two bays
        (2, 1, 1, "cab_tools hatch"), (2, 6, 1, "steward_bay_a cab_relay"), (2, 9, 1, "steward_bay_b cab_valves"),
        (2, 6, 4, "cab_vent"), (2, 5, 5, "cab_gauges reactor_tower coolant_pipes"), (2, 6, 6, "cab_valves"),
        (2, 13, 3, "cab_vent coolant_pipes"), (2, 13, 4, "coolant_tank cab_valves"), (2, 14, 5, "cab_lamp"));

    static Dictionary<(int, int, int), string> Lay(params (int deck, int x, int y, string tiles)[] rows)
    {
        var map = new Dictionary<(int, int, int), string>();
        foreach (var (deck, x, y, tiles) in rows)
        {
            var row = tiles.Split(' ');
            for (int i = 0; i < row.Length; i++) map[(deck, x + i, y)] = "props/" + row[i];
        }
        return map;
    }

    public static bool HasProp(int deck, Vector2I cell) => Props.ContainsKey((deck, cell.X, cell.Y));
    public static string PropTile(int deck, Vector2I cell) => Props[(deck, cell.X, cell.Y)];

    /// <summary>The tile to draw now: a Steward bay keeps its door shut until somebody has opened it.</summary>
    public static string PropTile(int deck, Vector2I cell, bool baysOpen)
    {
        string tile = PropTile(deck, cell);
        return !baysOpen && tile.StartsWith("props/steward_bay_") ? tile + "_sealed" : tile;
    }

    public static float PropHeight(Station s) => s.Id switch
    {
        "scope" => 92f, "bay1" or "bay2" => 72f, "reactor" => 60f, "dining" or "entertainment" or "washroom" or "coolant" => 74f, // clear of the heads of the people behind or in them
        "wartable" or "bunks" or "medbay" or "hullhatch" => 20f, _ => 32f,
    };
}
