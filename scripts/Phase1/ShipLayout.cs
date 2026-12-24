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
        "#..........#..VV..#..........#",
        "#..TTTTTT..#..BB..#.cc.cc.cc.#",
        "#..TTTTTT..#..BB..#..........#",
        "#..........#......#.cc.cc.cc.#",
        "#..........#......#..........#",
        "##############################",
    };

    public static DeckGrid Build() => new("Ship Deck", Rows);

    public static readonly Vector2I CommanderSpawn = new(13, 14);

    public static readonly Vector2I[] HatchSlots = { new(27, 7), new(28, 7), new(27, 9), new(28, 9), new(28, 8), new(27, 8), new(26, 7), new(26, 9), new(26, 8), new(25, 8), new(25, 7) };

    /// <summary>The names of the rooms, painted on their floors.</summary>
    public static readonly (string label, Vector2 at)[] Rooms =
    {
        ("HYPERSLEEP BAY", new(5.5f, 5f)), ("MESS / GALLEY", new(5.5f, 14.6f)),
        ("BRIDGE NOOK", new(14.5f, 5f)), ("BRIEFING", new(14.5f, 15f)),
        ("CARGO ALCOVE A", new(23.5f, 5f)), ("CARGO ALCOVE B", new(23.5f, 15f)),
        ("GRATED SPINE", new(12f, 8f)),
    };

    /// <summary>The hypersleep pods by the cell the head lies on; the foot is one cell further along x. Each is somebody's (props/pod_&lt;id&gt;).</summary>
    public static readonly (string id, Vector2I head)[] Pods =
    {
        ("okafor", new(2, 2)), ("hale", new(5, 2)), ("novak", new(8, 2)), ("kessler", new(2, 4)), ("tanaka", new(5, 4)), ("brandt", new(8, 4)),
    };
    public static string PodOwner(Vector2I head) => System.Array.Find(Pods, p => p.head == head).id;
    /// <summary>The head cell of somebody's pod, or (-1, -1) if they sleep elsewhere.</summary>
    public static Vector2I PodOf(string id) => System.Array.Find(Pods, p => p.id == id) is { id: not null } p ? p.head : new Vector2I(-1, -1);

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
        ("ration", new(20, 5)), ("water", new(27, 3)), ("puckcrate", new(28, 1)), ("coolant", new(19, 3)), ("battery", new(25, 5)), ("shells", new(22, 3)),
        // cargo alcove B
        ("shells", new(28, 15)), ("traumakit", new(19, 13)), ("coolant", new(24, 11)), ("pucks", new(27, 13)),
        // corridor
        ("ration", new(6, 8)), ("water", new(18, 8)), ("ration", new(11, 9)),
    };

    /// <summary>Crew spawn cells, matched by roster id.</summary>
    public static Vector2I CrewSpawn(string id) => id switch
    {
        "okafor" => new(2, 3),
        "brandt" => new(8, 5),
        "reyes" => new(2, 13),
        "tanaka" => new(9, 12),
        "volkova" => new(21, 1),
        "pereira" => new(6, 11),
        "novak" => new(24, 13),
        "kessler" => new(16, 3),
        "ashdown" => new(8, 14),
        "rook" => new(21, 11),
        _ => new(14, 8),
    };
}
