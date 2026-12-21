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

    public static string FloorTile(int deck, Vector2I cell) => Floors[deck][Art.Hash(cell, deck) % Floors[deck].Length];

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

    public static string PropTile(int deck, char ch, Vector2I cell, DeckGrid g)
    {
        bool alt = (cell.X + cell.Y) % 2 == 0;
        bool left = g.At(cell.X - 1, cell.Y) != ch, right = g.At(cell.X + 1, cell.Y) != ch, top = g.At(cell.X, cell.Y - 1) != ch;
        return "props/" + (deck, ch) switch
        {
            (0, 'W') => alt ? "war_map" : "war_tokens",
            (0, 'R') => left || right ? "comms" : "sonar",
            (0, 'M') => left || right ? "comms" : "terminal",
            (0, 'S') => "gunnery",
            (0, 'C') => left ? "comms" : "tapes",
            (1, 'B') => top ? "bunk_head" : "bunk_foot",
            (1, 'F') => left ? "replicator" : right ? "sink" : "stove",
            (1, 'S') => top ? "shower" : "basin",
            (1, 'T') => alt ? "dining_mugs" : "dining_trays",
            (1, 'D') => left ? "cot" : "cot_tools",
            (1, 'E') => right ? "couch" : "tapes",
            (1, _) => "pantry",
            (2, 'X') => "hatch",
            (2, 'K') => "reactor",
            (2, 'V') => alt ? "coolant_tank" : "coolant_pipes",
            _ => "steward_bay",
        };
    }

    public static float PropHeight(Station s) => s.Prop is 'W' or 'B' or 'T' or 'D' or 'E' or 'X' ? 20f : s.Id == "reactor" ? 60f : 32f;
}
