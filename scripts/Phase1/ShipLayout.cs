using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase1;

/// <summary>The Nostromo-inspired ship deck: hypersleep bay, mess, bridge nook, briefing, grated spine, cargo alcoves, drop hatch.</summary>
public static class ShipLayout
{
    public static readonly string[] Rows =
    {
        "##############################",
        "#..........#......#..........#",
        "#.PP.PP.PP.#..AA..#.cc.cc.cc.#",
        "#..........#..AA..#..........#",
        "#.PP.PP.PP.#......#.cc.cc.cc.#",
        "#..........#......#..........#",
        "#####.######......######.#####",
        "#,,,,,,,,,,,,,,,,,,,,,,,,,,HH#",
        "#,,,,,,,,,,,,,,,,,,,,,,,,,,HH#",
        "#,,,,,,,,,,,,,,,,,,,,,,,,,,HH#",
        "#####.######......######.#####",
        "#..........#......#..........#",
        "#..TTTTTT..#..BB..#.cc.cc.cc.#",
        "#..TTTTTT..#..BB..#..........#",
        "#..........#......#.cc.cc.cc.#",
        "#..........#......#..........#",
        "##############################",
    };

    public static DeckGrid Build() => new("Ship Deck", Rows);

    public static readonly Vector2I CommanderSpawn = new(13, 14);

    public static readonly Vector2I[] HatchSlots = { new(27, 7), new(28, 7), new(27, 9), new(28, 9), new(28, 8), new(27, 8) };

    public static readonly (string label, Vector2 at)[] Rooms =
    {
        ("HYPERSLEEP BAY", new(5.5f, 0.6f)), ("MESS / GALLEY", new(5.5f, 15.6f)),
        ("BRIDGE NOOK", new(14.5f, 0.6f)), ("BRIEFING", new(14.5f, 15.6f)),
        ("CARGO ALCOVE A", new(23.5f, 0.6f)), ("CARGO ALCOVE B", new(23.5f, 15.6f)),
        ("GRATED SPINE", new(12f, 8f)),
    };

    /// <summary>Prop chars -> (label, colour, height).</summary>
    public static (string label, Color color, float height) Prop(char ch) => ch switch
    {
        'P' => ("POD", new Color(0.55f, 0.62f, 0.58f), 18f),
        'T' => ("MESS TABLE", new Color(0.45f, 0.40f, 0.32f), 14f),
        'A' => ("COMMS", new Color(0.30f, 0.42f, 0.36f), 26f),
        'B' => ("HOLO TABLE", new Color(0.32f, 0.38f, 0.40f), 16f),
        'c' => ("", new Color(0.50f, 0.44f, 0.30f), 20f),
        _ => ("", new Color(0.4f, 0.4f, 0.4f), 16f),
    };

    public static readonly (string id, Vector2I cell)[] Loot =
    {
        // hypersleep bay
        ("medstrip", new(1, 1)), ("tape", new(10, 3)), ("water", new(4, 5)), ("battery", new(7, 3)),
        // mess / galley
        ("ration", new(2, 11)), ("ration", new(9, 13)), ("ration", new(5, 15)), ("water", new(1, 14)),
        ("water", new(10, 11)), ("pucks", new(8, 15)),
        // bridge nook
        ("radarcoil", new(12, 1)), ("ammo", new(17, 4)), ("rifle", new(16, 1)),
        // briefing
        ("ammo", new(12, 15)), ("tape", new(17, 15)), ("medstrip", new(13, 11)),
        // cargo alcove A
        ("puckcrate", new(28, 1)), ("coolant", new(19, 3)), ("battery", new(25, 5)), ("shells", new(22, 3)),
        // cargo alcove B
        ("shells", new(28, 15)), ("traumakit", new(19, 13)), ("coolant", new(24, 11)), ("pucks", new(27, 13)),
        // corridor
        ("ration", new(6, 8)),
    };

    /// <summary>Crew spawn cells, matched by roster id.</summary>
    public static Vector2I CrewSpawn(string id) => id switch
    {
        "okafor" => new(2, 3),
        "brandt" => new(8, 5),
        "reyes" => new(2, 13),
        "tanaka" => new(9, 12),
        "volkova" => new(21, 1),
        _ => new(14, 8),
    };
}
