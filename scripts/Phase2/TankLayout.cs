using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

public sealed class Station
{
    public string Id, Name, Effect;
    public int Deck;
    public char Prop;
    public Vector2I[] Access;
    public Color Color;
    public float Height = 22f;
    public bool StewardDock;
    public bool Living; // a facility people live in, not a post that must be manned
}

/// <summary>The Iron Coffin: three stacked, windowless iso decks linked by a lift shaft ('L', same cells on every deck).</summary>
public static class TankLayout
{
    public static readonly string[] DeckNames = { "DECK 1 - COMMAND & GUNNERY", "DECK 2 - HABITAT & GALLEY", "DECK 3 - ENGINEERING & CONTAINMENT" };

    // Stations are built INTO the back (y=0) and left (x=0) bulkheads. Only the war table, dining table and core are islands.
    static readonly string[] Deck1 =
    {
        "################",
        "#..RRR...MMM.CC#",
        "#..............#",
        "#..............#",
        "#SS...WWW......#",
        "#SS...WWW......#",
        "#S.............#",
        "#..............#",
        "#..............#",
        "#..........LL..#",
        "#..........LL..#",
        "################",
    };

    // Wider than the other two: nine bunks along the back wall, and a table with room for everybody.
    static readonly string[] Deck2 =
    {
        "####################",
        "#BB.BB.BB.BBB.FFFF.#",
        "#BB.BB.BB.BBB......#",
        "#..................#",
        "#SS..............EE#",
        "#SS.....TTTT.....EE#",
        "#.......TTTT.....EE#",
        "#DD................#",
        "#DD................#",
        "#..........LL......#",
        "#PPP.......LL......#",
        "####################",
    };

    static readonly string[] Deck3 =
    {
        "################",
        "#XX...GG.QQ....#",
        "#..............#",
        "#............VV#",
        "#.....K......VV#",
        "#....KKK......V#",
        "#.....K........#",
        "#..............#",
        "#..............#",
        "#..........LL..#",
        "#..........LL..#",
        "################",
    };

    /// <summary>Wall-built fixtures per deck: back wall by x (the deck's width), left wall by y (12). See TankArt.WallTile for the letters.
    /// No letter may sit next to itself (station layout rule, CLAUDE.md).</summary>
    public static readonly string[] BackWall = { "RLPCFCHGPCHCFTGR", "RLAHLVHLATFAHLKFKGPR", "RVHPAFCPCFCPVGPR" };
    public static readonly string[] LeftWall = { "RHLFSGSCLHAR", "RLFHWPAMGCLR", "RVHFCVHFGVHR" };

    static List<Station> _named;
    public static string NameOf(string id) => (_named ??= BuildStations()).FirstOrDefault(s => s.Id == id)?.Name ?? id;

    public static List<DeckGrid> BuildDecks() => new()
    {
        new DeckGrid(DeckNames[0], Deck1), new DeckGrid(DeckNames[1], Deck2), new DeckGrid(DeckNames[2], Deck3),
    };

    public static List<Station> BuildStations() => new()
    {
        // Deck 1 - Command & Gunnery
        new() { Id = "wartable", Name = "WAR TABLE", Deck = 0, Prop = 'W', Access = new[] { new Vector2I(7, 6) },
            Color = new(0.38f, 0.40f, 0.30f), Height = 14f, Effect = "Plans engagements: better firing odds" },
        new() { Id = "radar", Name = "RADAR / SONAR", Deck = 0, Prop = 'R', Access = new[] { new Vector2I(4, 2) },
            Color = new(0.25f, 0.45f, 0.32f), Height = 26f, Effect = "Unmanned = blind (no blips, only hull thuds)" },
        new() { Id = "scope", Name = "PERISCOPE / SCOPE", Deck = 0, Prop = 'S', Access = new[] { new Vector2I(3, 5) },
            Color = new(0.45f, 0.36f, 0.28f), Height = 24f, Effect = "The only eye outside [V]. Unmanned = cannot fire" },
        new() { Id = "terminal", Name = "A.E.G.I.S. TERMINAL", Deck = 0, Prop = 'M', Access = new[] { new Vector2I(10, 2) },
            Color = new(0.20f, 0.36f, 0.24f), Height = 30f, Effect = "Command terminal: orders & dilemmas" },
        new() { Id = "radio", Name = "RADIO / COMMS", Deck = 0, Prop = 'C', Access = new[] { new Vector2I(13, 2), new Vector2I(14, 2) },
            Color = new(0.30f, 0.40f, 0.44f), Height = 26f, Effect = "Tune 88-148 MHz while planning [T]. Manned = weak signals lock" },
        // Deck 2 - Habitat & Galley
        new() { Id = "bunks", Name = "SLEEPING QUARTERS", Living = true, Deck = 1, Prop = 'B',
            Access = new[] { new Vector2I(1, 3), new Vector2I(2, 3), new Vector2I(4, 3), new Vector2I(5, 3), new Vector2I(7, 3), new Vector2I(8, 3), new Vector2I(10, 3), new Vector2I(11, 3), new Vector2I(12, 3) },
            Color = new(0.36f, 0.36f, 0.42f), Height = 16f, Effect = "Rest day: fatigue, stress and health recover" },
        new() { Id = "replicator", Name = "KITCHEN / REPLICATOR", Deck = 1, Prop = 'F', Access = new[] { new Vector2I(15, 2), new Vector2I(16, 2) },
            Color = new(0.55f, 0.45f, 0.25f), Height = 26f, Effect = "Unmanned = pucks don't convert to rations" },
        new() { Id = "medbay", Name = "MEDBAY", Deck = 1, Prop = 'D', Access = new[] { new Vector2I(3, 7), new Vector2I(3, 8) },
            Color = new(0.60f, 0.30f, 0.28f), Height = 14f, Effect = "Medic treats whoever is worst off (uses medkits)" },
        new() { Id = "entertainment", Name = "DOWNTIME CORNER", Living = true, Deck = 1, Prop = 'E',
            Access = new[] { new Vector2I(16, 4), new Vector2I(16, 5), new Vector2I(16, 6) },
            Color = new(0.50f, 0.35f, 0.55f), Height = 18f, Effect = "Tapes: lowers stress, adds noise" },
        new() { Id = "washroom", Name = "SHOWER / WASHROOM", Deck = 1, Prop = 'S', Living = true, Access = new[] { new Vector2I(3, 4), new Vector2I(3, 5) },
            Color = new(0.34f, 0.46f, 0.48f), Height = 30f, Effect = "Wash: +hygiene, uses 0.5 water each" },
        new() { Id = "dining", Name = "DINING TABLE", Deck = 1, Prop = 'T', Living = true,
            Access = new[] { new Vector2I(8, 4), new Vector2I(9, 4), new Vector2I(10, 4), new Vector2I(11, 4), new Vector2I(7, 5), new Vector2I(12, 5),
                new Vector2I(7, 6), new Vector2I(12, 6), new Vector2I(9, 7), new Vector2I(10, 7) },
            Color = new(0.46f, 0.38f, 0.28f), Height = 13f, Effect = "Eat and talk: lowers stress" },
        // Deck 3 - Engineering & Containment
        new() { Id = "hullhatch", Name = "HULL HATCH", Deck = 2, Prop = 'X', Access = new[] { new Vector2I(2, 2) },
            Color = new(0.42f, 0.40f, 0.36f), Height = 12f, Effect = "FORBIDDEN to open. Click it with nobody selected. Only an emergency order mans it: patches the hull" },
        new() { Id = "reactor", Name = "CONTAINMENT CORE", Deck = 2, Prop = 'K',
            Access = new[] { new Vector2I(8, 5), new Vector2I(6, 7) },
            Color = new(0.30f, 0.55f, 0.30f), Height = 40f, Effect = "Unmanned = heat/instability climbs" },
        new() { Id = "coolant", Name = "COOLANT / VENTING", Deck = 2, Prop = 'V', Access = new[] { new Vector2I(12, 4) },
            Color = new(0.30f, 0.48f, 0.58f), Height = 34f, Effect = "Bleeds reactor heat (uses coolant)" },
        new() { Id = "bay1", Name = "STEWARD BAY A", Deck = 2, Prop = 'G', Access = new[] { new Vector2I(6, 2) },
            Color = new(0.40f, 0.42f, 0.46f), Height = 36f, StewardDock = true, Effect = "Steward dock: recharge & oil" },
        new() { Id = "bay2", Name = "STEWARD BAY B", Deck = 2, Prop = 'Q', Access = new[] { new Vector2I(9, 2) },
            Color = new(0.40f, 0.42f, 0.46f), Height = 36f, StewardDock = true, Effect = "Steward dock: recharge & oil" },
    };

    /// <summary>Arrival cells on Deck 3 next to the hull hatch, where the boarding party drops in.</summary>
    public static readonly Vector2I[] ArrivalCells =
    {
        new(3, 2), new(4, 2), new(3, 3), new(4, 3), new(5, 3), new(3, 4), new(3, 5), new(4, 4), new(5, 2),
    };

    public static Station StationAt(IEnumerable<Station> stations, int deck, Vector2I cell, DeckGrid grid) =>
        stations.FirstOrDefault(s => s.Deck == deck && grid.At(cell) == s.Prop);
}
