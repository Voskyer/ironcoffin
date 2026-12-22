using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>The Pale Anchor: three stacked, windowless iso decks linked by a lift shaft ('L', same cells on every deck).
/// No deck is a rectangle and nothing stands in a plain row: stations are L, U and J shaped clusters pulled into the room, with loose
/// gear between them (lower-case letters: clutter nobody mans). What people do at each is in TankStations.cs, what it looks like in TankArt.cs.</summary>
public static class TankLayout
{
    public static readonly string[] DeckNames = { "DECK 1 - COMMAND & GUNNERY", "DECK 2 - HABITAT & GALLEY", "DECK 3 - ENGINEERING & CONTAINMENT" };

    // sonar alcove and terminal at the back, one main gun on each side of the war table with its own fire control, radio nook beside the
    // second gun, the magazine and the mortar in the right-hand corner, bolter bays port and starboard
    static readonly string[] Deck1 =
    {
        "###########",
        "#RRR.MMM.K#",
        "#R........########",
        "#..........CCC.GG#",
        "#............C.GG#",
        "###AA..........G.#",
        "  #AA..SS.WWW....#",
        "  #A....S..WW..NN#",
        "  #.............N#",
        "  #P...........JJ#",
        "  #PP...........J#",
        "  ###.....LL....g#",
        "    #c....LL....##",
        "    #dZZZ..bot.h#",
        "    #############",
    };

    // nine beds and two double bunks in two rooms, every one of them two cells long; wash stalls down the left, a staggered table,
    // a U-shaped galley you can walk into
    static readonly string[] Deck2 =
    {
        "############",
        "#BB.BB.BB.Y#",
        "#BB.BB.BB.Y#######",
        "#...........BB.BY#",
        "#S..........BB.BY#",
        "#S...............#",
        "#S.....TTTT......###",
        "#S......TTTT..FFFFF#",
        "#SS...............F#",
        "#k..............FFF#",
        "####.............###",
        "   #DD....LL...EE#",
        "   #D.....LL...EE#",
        "   #D.c.g..PP..E#",
        "   ##############",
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
        "#N....K..K.......#",
        "#NN.............##",
        "####.........TT.#",
        "   #......LL.TT.#",
        "   #m.....LL....#",
        "   #mmt..c.b.####",
        "   ###########",
    };

    /// <summary>Wall-built fixtures per deck: walls that face the camera down the grid (by x) and walls on the left (by y).
    /// See TankArt.WallTile for the letters. No letter may sit next to itself (station layout rule, CLAUDE.md).</summary>
    public static readonly string[] BackWall = { "RPFJQCHTDZRRFTRR4R", "RLAQPTELADZRRPLATRRR", "RHP2UFJGRRFJGURRVR" };
    public static readonly string[] LeftWall = { "RGA1L2VFN3RRSEAR", "RHLAPWVWPELRRMGR", "RDHEZPFL2URR3NJR" };

    /// <summary>Bulkhead doors that do not open: (deck, wall cell). They are wall, so nobody can path through one. What each says is in data/lore/doors.json.</summary>
    public static readonly (int deck, Vector2I cell, string id)[] Doors =
    {
        (0, new(8, 0), "1a"), (0, new(14, 2), "1b"), (0, new(2, 8), "1c"),
        (1, new(9, 0), "2a"), (1, new(14, 2), "2b"),
        (2, new(3, 0), "3a"), (2, new(12, 2), "3b"), (2, new(0, 4), "3c"),
    };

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
