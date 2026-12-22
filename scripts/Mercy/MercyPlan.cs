using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;

namespace IronCoffin.Mercy;

/// <summary>The inside of STRIDER-VII // SMALL MERCY after she has been stood on: one narrow deck, bow at the top, our people at the hatch in the
/// stern, and across the middle a bulkhead with the lift door in it. Pure layout; what happens in it is MercyRun's.</summary>
public static class MercyPlan
{
    static readonly string[] Rows =
    {
        "   #######   ",
        "  ##l.h.c##  ",
        " ##.......## ",
        " #r.......i# ",
        "##....g....##",
        "#m.........k#",
        "#t..f.....p.#",
        "#...........#",
        "######D######",
        "#k.........t#",
        "#l...gi....m#",
        "#...........#",
        "##.f...g...##",
        " #....e...b# ",
        " ##.......## ",
        "  #c.....k#  ",
        "  ##.HHH.##  ",
        "   #######   ",
    };

    static readonly Dictionary<char, string> Pieces = new()
    {
        ['l'] = "locker", ['h'] = "helm", ['c'] = "chest", ['r'] = "radio", ['i'] = "pipes", ['g'] = "girders", ['m'] = "hammock", ['k'] = "kitbags",
        ['t'] = "table", ['f'] = "fire", ['p'] = "pen", ['e'] = "engine", ['b'] = "breech",
    };

    // walked in order along the walls, so no two neighbours are the same
    static readonly string[] Walls = { "plates", "tins", "pipes", "photos", "tools", "lamp", "bedrolls", "fuses", "hole", "belts", "ladder", "curtain" };

    public const int Bulkhead = 8;
    public static readonly Vector2I Door = new(6, 8), Start = new(6, 15);
    /// <summary>Where the two who came along stand to cut, and where Hask joins them.</summary>
    public static readonly Vector2I[] Cutters = { new(5, 9), new(7, 9), new(8, 9) };
    public static readonly Vector2I[] Hatch = { new(5, 16), new(6, 16), new(7, 16), new(4, 16), new(8, 16) };

    /// <summary>Where each of them is held, and what holds them.</summary>
    public static readonly Dictionary<string, (Vector2I at, Vector2I by)> Places = new()
    {
        ["hask"] = (new(9, 13), new(10, 13)), ["renn"] = (new(3, 3), new(2, 3)), ["marrow"] = (new(6, 2), new(6, 1)), ["wick"] = (new(9, 3), new(10, 3)),
        ["goat"] = (new(11, 6), new(10, 6)), ["log"] = (new(2, 4), new(2, 3)), ["ledger"] = (new(7, 1), new(8, 1)),
    };

    /// <summary>Where her stores can have ended up: on our side of the lift door, and behind it. Never where wreckage falls or where somebody has to stand.</summary>
    public static readonly Vector2I[] LootNear = { new(2, 9), new(10, 9), new(2, 11), new(10, 11), new(2, 12), new(9, 12), new(2, 13), new(4, 15) };
    public static readonly Vector2I[] LootFar = { new(2, 6), new(3, 7), new(8, 6), new(9, 7), new(10, 5), new(3, 5), new(7, 4), new(4, 2), new(8, 2), new(5, 4), new(1, 7) };

    /// <summary>What comes down when the hull settles: (seconds left, cells).</summary>
    public static readonly (float at, (Vector2I cell, char piece)[] falls)[] Lurches =
    {
        (56f, new[] { (new Vector2I(7, 10), 'g'), (new Vector2I(8, 10), 'l') }),
        (28f, new[] { (new Vector2I(5, 6), 'g'), (new Vector2I(4, 12), 'g'), (new Vector2I(5, 12), 'l') }),
    };

    /// <summary>The plan as it is now. The lift door is wall until it has been cut through.</summary>
    public static DeckGrid Build(bool doorOpen, IReadOnlyDictionary<Vector2I, char> fallen = null)
    {
        var rows = Rows.Select(r => r.ToCharArray()).ToArray();
        rows[Door.Y][Door.X] = doorOpen ? '.' : '#';
        if (fallen != null) foreach (var (c, piece) in fallen) rows[c.Y][c.X] = piece;
        return new DeckGrid("SMALL MERCY", rows.Select(r => new string(r)).ToArray());
    }

    public static string Prop(DeckGrid g, Vector2I c) => "mercy/" + Pieces[g.At(c)];

    /// <summary>The two back walls and the bulkhead stand full height; the camera's side stays a kerb.</summary>
    public static bool Tall(DeckGrid g, Vector2I c) => c.Y == Bulkhead && c.X is > 0 and < 12 || TankLayout.TallWall(g, c);

    public static string Wall(DeckGrid g, Vector2I c) => "mercy/wall_" + (!Tall(g, c) ? "low" : c == Door ? "lift" : Walls[(c.X * 5 + c.Y * 7) % Walls.Length]);
}
