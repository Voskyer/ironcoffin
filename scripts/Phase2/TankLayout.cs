using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>The Pale Anchor: three stacked, windowless iso decks linked by the crew lift ('L', the same four cells on every deck, entered only through its gate: CrewLift.cs).
/// No deck is a rectangle: each is a cross-section of the same war hull, bow at the far end (-y), tapered at the prow, swelling amidships and
/// narrowing again (HullForm.cs draws the armour round it). Nothing stands in a plain row: stations are L, U and J shaped clusters pulled into the room, with loose
/// gear between them (lower-case letters: clutter nobody mans). What people do at each is in TankStations.cs, what it looks like in TankArt.cs.</summary>
public static class TankLayout
{
    public static readonly string[] DeckNames = { "DECK 1 - COMMAND & GUNNERY", "DECK 2 - HABITAT & GALLEY", "DECK 3 - ENGINEERING & CONTAINMENT" };

    // the bridge in the bow under the forward screen (sonar to port, terminal to starboard), the scope and the war table on the keel line,
    // a main gun in each sponson, mortar and magazine in the stern quarters behind them, bolter bays port bow and starboard quarter,
    // the drill pods and their consoles amidships behind the war table
    static readonly string[] Deck1 =
    {
        "     ########",
        "    ##......##",
        "   ##RRR..MMM##",
        "  ##.R.......K##",
        "  #............#",
        "  #P......CCC..#",
        "###PP.SS....C..###",
        "#.....S..........#",
        "#AA..g..WWW....GG#",
        "#AA......WW....GG#",
        "#A..........h...G#",
        "###....II......###",
        "  #JJJ.......NN#",
        "  #...........N#",
        "  #.....LL.....#",
        "  ##cd.bLL.ZZZ##",
        "   ############",
    };

    // nine beds and two double bunks forward, wash stalls down the port side amidships, a staggered table on the keel line,
    // a U-shaped galley you can walk into to starboard, medbay and downtime corner in the stern
    static readonly string[] Deck2 =
    {
        "    ##########",
        "   ##BB.BB.BB##",
        "  ##.BB.BB.BB.##",
        "  #............#",
        "  #Y...........#",
        "  #Y..HHH.YBB.B#",
        "###.......YBB.B###",
        "#S...............#",
        "#S...............#",
        "#S....TTTT..FFFFF#",
        "#S.....TTTT.....F#",
        "#SS...........FFF#",
        "#k...............#",
        "###DD.O......EE###",
        "  #D..O.LL...EE#",
        "  #D..g.LLPP.Ec#",
        "  ##############",
    };

    // hatch and bays in the narrow bow; aft the hull swells into the reactor housing, with the core on the keel inside its ring of pipework
    static readonly string[] Deck3 =
    {
        "     ########",
        "    ##XX..GG##",
        "   ##.X......##",
        "  ##..........##",
        "  #.........QQ.#",
        "###............###",
        "#................#",
        "#U......KKK......#",
        "#U.....KKK...VVVV#",
        "#UU....KKK......V#",
        "#N.....K..K......#",
        "#NN...........TT.#",
        "#.............TT.#",
        "#................#",
        "###m....LL.....###",
        "  #mmt..LL.c.b.#",
        "  ##############",
    };

    /// <summary>Wall-built fixtures per deck: walls that face the camera down the grid (by x) and walls on the left (by y).
    /// See TankArt.WallTile for the letters. No letter may sit next to itself (station layout rule, CLAUDE.md).</summary>
    public static readonly string[] BackWall = { "HSVURHRRRRRRRRRRRR", "RUHQLTPRALETPRRRRR", "RRFURHPRFJGVRRRRRR" };
    public static readonly string[] LeftWall = { "RLGRCNR3HSFRRZRRR", "RALTPERWPWVWLRRMR", "REHRJZDXYZ2NRPRRR" };

    /// <summary>Bulkhead doors that are sealed at the start: (deck, wall cell). They are wall, so nobody can path through one; opening it joins the floor in front to the room behind (Rooms.cs). What each says is in data/lore/doors.json.</summary>
    public static readonly (int deck, Vector2I cell, string id)[] Doors =
    {
        (0, new(2, 6), "1a"), (0, new(3, 3), "1b"), (0, new(2, 14), "1c"),
        (1, new(7, 0), "2a"), (1, new(2, 6), "2b"),
        (2, new(1, 5), "3a"), (2, new(0, 12), "3b"), (2, new(3, 3), "3c"), (2, new(8, 0), CargoLift.Door),
    };

    /// <summary>The armoured viewing slit of the bridge: these wall cells of Deck 1, side by side, carry the forward screen (ForwardScreen.cs).
    /// It is an instrument, never a window: it shows what the hull's own sensors make of the dark.</summary>
    public const int ScreenDeck = 0, ScreenRow = 0, ScreenFrom = 6, ScreenTo = 11;
    public static bool IsScreen(int deck, Vector2I c) => deck == ScreenDeck && c.Y == ScreenRow && c.X is >= ScreenFrom and <= ScreenTo;

    static List<Station> _named;
    static List<DeckGrid> _decks;
    public static string NameOf(string id) => (_named ??= BuildStations()).FirstOrDefault(s => s.Id == id)?.Name ?? id;
    /// <summary>The decks as drawn above and the rooms after them, for code that only needs to look at the plan.</summary>
    public static List<DeckGrid> Plan => _decks ??= BuildAll();
    /// <summary>The three decks, then the nine rooms behind their sealed doors.</summary>
    public static List<DeckGrid> BuildAll() => BuildDecks().Concat(Rooms.Build()).ToList();

    public static List<DeckGrid> BuildDecks() => new()
    {
        new DeckGrid(DeckNames[0], Deck1) { Reserved = SimBay.Cells.ToHashSet(), Gate = CrewLift.Gate }, new DeckGrid(DeckNames[1], Deck2) { Level = 1, Gate = CrewLift.Gate }, new DeckGrid(DeckNames[2], Deck3) { Level = 2, Gate = CrewLift.Gate },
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
        new(7, 2), new(8, 2), new(7, 3), new(8, 3), new(9, 3), new(6, 3), new(7, 4), new(8, 4), new(6, 4), new(9, 4), new(5, 4),
    };

    public static Station StationAt(IEnumerable<Station> stations, int deck, Vector2I cell, DeckGrid grid) =>
        stations.FirstOrDefault(s => s.Deck == deck && grid.At(cell) == s.Prop);
}
