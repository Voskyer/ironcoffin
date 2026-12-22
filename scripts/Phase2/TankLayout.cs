using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>The Iron Coffin: three stacked, windowless iso decks linked by a lift shaft ('L', same cells on every deck).
/// No deck is a rectangle and nothing stands in a plain row: stations are L, U and J shaped clusters pulled into the room, with loose
/// gear between them (lower-case letters: clutter nobody mans). What people do at each is in TankStations.cs, what it looks like in TankArt.cs.</summary>
public static class TankLayout
{
    public static readonly string[] DeckNames = { "DECK 1 - COMMAND & GUNNERY", "DECK 2 - HABITAT & GALLEY", "DECK 3 - ENGINEERING & CONTAINMENT" };

    // sonar alcove and terminal at the back, radio nook on the right, gun deck in front of the war table, bolter bays port and starboard
    static readonly string[] Deck1 =
    {
        "###########",
        "#RRR.MMM.K#",
        "#R........#####",
        "#..........CCC#",
        "#............C#",
        "#.............####",
        "#..SS...WWW...NNN#",
        "#...S....WW.....N#",
        "#P..S..........d.#",
        "#PP..........AA..#",
        "####e........AAA.#",
        "   #......LL.....#",
        "   #......LL....t#",
        "   #........b.####",
        "   #cZZZ...oog#",
        "   ############",
    };

    // nine bunks and two spare towers in two rooms, wash stalls down the left, a staggered table, a U-shaped galley you can walk into
    static readonly string[] Deck2 =
    {
        "############",
        "#BB.BB.BB.Y#",
        "#BB.BB.BB..#######",
        "#...........BB.BY#",
        "#...........BB.B.#",
        "#S...............#",
        "#S...............###",
        "#S.....TTTT...FFFFF#",
        "#S......TTTT......F#",
        "#SS.............FFF#",
        "#k.................#",
        "####DD....LL.....EE#",
        "   #D.....LL.....EE#",
        "   #D............EE#",
        "   #D.c.g..PPP#####",
        "   ############",
    };

    // the core stands in the middle of the room inside its own ring of pipework
    static readonly string[] Deck3 =
    {
        "#########",
        "#XX..GG.#",
        "#X......#######",
        "#.........QQ..#",
        "#............e#",
        "#U.....KKK....####",
        "#U....KKK....VVVV#",
        "#UU...KKK.......V#",
        "#.....K..K.......#",
        "#................#",
        "####..........TT.#",
        "   #......LL..TT.#",
        "   #m.....LL.....#",
        "   #mm........####",
        "   #mt...c.b..#",
        "   ############",
    };

    /// <summary>Wall-built fixtures per deck: walls that face the camera down the grid (by x) and walls on the left (by y).
    /// See TankArt.WallTile for the letters. No letter may sit next to itself (station layout rule, CLAUDE.md).</summary>
    public static readonly string[] BackWall = { "RPFJQCHTDZRRFTRR4R", "RLAQPTELADZRRPLATRRR", "RHP2UFJGRRFJGURRVR" };
    public static readonly string[] LeftWall = { "RGA1L2VFN3RRSEAR", "RHLAPWVWPELRRMGR", "RDHEZPFL2URR3NJR" };

    static List<Station> _named;
    static List<DeckGrid> _decks;
    public static string NameOf(string id) => (_named ??= BuildStations()).FirstOrDefault(s => s.Id == id)?.Name ?? id;
    /// <summary>The decks as drawn above, for code that only needs to look at the plan.</summary>
    public static List<DeckGrid> Plan => _decks ??= BuildDecks();

    public static List<DeckGrid> BuildDecks() => new()
    {
        new DeckGrid(DeckNames[0], Deck1), new DeckGrid(DeckNames[1], Deck2), new DeckGrid(DeckNames[2], Deck3),
    };

    public static List<Station> BuildStations() => TankStations.Build();

    /// <summary>A wall rises to full height only where it has a room in front of it and none behind: anything else would hide people from the camera, so it stays a kerb.</summary>
    public static bool TallWall(DeckGrid g, Vector2I c)
    {
        bool Room(int dx, int dy) => g.At(c.X + dx, c.Y + dy) is not ('#' or ' ');
        if (!Room(1, 0) && !Room(0, 1) && !Room(1, 1)) return false;
        return !Room(-1, 0) && !Room(0, -1) && !Room(-1, -1) && !Room(-2, -1) && !Room(-1, -2) && !Room(-2, -2);
    }

    /// <summary>Arrival cells on Deck 3 next to the hull hatch, where the boarding party drops in.</summary>
    public static readonly Vector2I[] ArrivalCells =
    {
        new(3, 2), new(4, 2), new(3, 3), new(4, 3), new(5, 3), new(2, 3), new(3, 4), new(4, 4), new(2, 4),
    };

    public static Station StationAt(IEnumerable<Station> stations, int deck, Vector2I cell, DeckGrid grid) =>
        stations.FirstOrDefault(s => s.Deck == deck && grid.At(cell) == s.Prop);
}
