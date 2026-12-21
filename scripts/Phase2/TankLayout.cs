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
}

/// <summary>The Iron Coffin: three stacked, windowless iso decks linked by a lift shaft ('L', same cells on every deck).</summary>
public static class TankLayout
{
    public static readonly string[] DeckNames = { "DECK 1 - COMMAND & GUNNERY", "DECK 2 - HABITAT & GALLEY", "DECK 3 - ENGINEERING & CONTAINMENT" };

    static readonly string[] Deck1 =
    {
        "################",
        "#..............#",
        "#.WWW....RR....#",
        "#.WWW....RR....#",
        "#..............#",
        "#...........MM.#",
        "#.SS........MM.#",
        "#.SS...........#",
        "#..............#",
        "#..........LL..#",
        "#..........LL..#",
        "################",
    };

    static readonly string[] Deck2 =
    {
        "################",
        "#..............#",
        "#.BB.BB...FF...#",
        "#.BB.BB...FF...#",
        "#..............#",
        "#..............#",
        "#.DD.......EE..#",
        "#.DD.......EE..#",
        "#..............#",
        "#..........LL..#",
        "#..........LL..#",
        "################",
    };

    static readonly string[] Deck3 =
    {
        "################",
        "#..............#",
        "#.XX....KKK....#",
        "#.XX....KKK..VV#",
        "#.......KKK..VV#",
        "#............VV#",
        "#..............#",
        "#.GG..QQ.......#",
        "#.GG..QQ.......#",
        "#..........LL..#",
        "#..........LL..#",
        "################",
    };

    public static List<DeckGrid> BuildDecks() => new()
    {
        new DeckGrid(DeckNames[0], Deck1), new DeckGrid(DeckNames[1], Deck2), new DeckGrid(DeckNames[2], Deck3),
    };

    public static List<Station> BuildStations() => new()
    {
        // Deck 1 - Command & Gunnery
        new() { Id = "wartable", Name = "WAR TABLE", Deck = 0, Prop = 'W', Access = new[] { new Vector2I(3, 4) },
            Color = new(0.38f, 0.40f, 0.30f), Height = 14f, Effect = "Plans engagements: better firing odds" },
        new() { Id = "radar", Name = "RADAR / SONAR", Deck = 0, Prop = 'R', Access = new[] { new Vector2I(9, 4) },
            Color = new(0.25f, 0.45f, 0.32f), Height = 26f, Effect = "Unmanned = blind (no blips, only hull thuds)" },
        new() { Id = "scope", Name = "GUNNER'S SCOPE", Deck = 0, Prop = 'S', Access = new[] { new Vector2I(4, 7) },
            Color = new(0.45f, 0.36f, 0.28f), Height = 24f, Effect = "Unmanned = cannot fire" },
        new() { Id = "terminal", Name = "A.E.G.I.S. TERMINAL", Deck = 0, Prop = 'M', Access = new[] { new Vector2I(11, 6) },
            Color = new(0.20f, 0.36f, 0.24f), Height = 30f, Effect = "Command terminal: orders & dilemmas" },
        // Deck 2 - Habitat & Galley
        new() { Id = "bunks", Name = "BUNKS", Deck = 1, Prop = 'B',
            Access = new[] { new Vector2I(2, 4), new Vector2I(3, 4), new Vector2I(5, 4), new Vector2I(6, 4) },
            Color = new(0.36f, 0.36f, 0.42f), Height = 16f, Effect = "Rest: stress and health recover" },
        new() { Id = "replicator", Name = "FOOD REPLICATOR", Deck = 1, Prop = 'F', Access = new[] { new Vector2I(10, 4) },
            Color = new(0.55f, 0.45f, 0.25f), Height = 26f, Effect = "Unmanned = pucks don't convert to rations" },
        new() { Id = "medbay", Name = "MEDBAY", Deck = 1, Prop = 'D', Access = new[] { new Vector2I(4, 6) },
            Color = new(0.60f, 0.30f, 0.28f), Height = 14f, Effect = "Heals crew on this deck (uses medkits)" },
        new() { Id = "entertainment", Name = "ENTERTAINMENT", Deck = 1, Prop = 'E',
            Access = new[] { new Vector2I(10, 6), new Vector2I(11, 8) },
            Color = new(0.50f, 0.35f, 0.55f), Height = 18f, Effect = "Tapes: lowers stress, adds noise" },
        // Deck 3 - Engineering & Containment
        new() { Id = "hullhatch", Name = "HULL HATCH", Deck = 2, Prop = 'X', Access = new[] { new Vector2I(4, 2) },
            Color = new(0.42f, 0.40f, 0.36f), Height = 12f, Effect = "Patch the hull from inside" },
        new() { Id = "reactor", Name = "CONTAINMENT CORE", Deck = 2, Prop = 'K',
            Access = new[] { new Vector2I(9, 5), new Vector2I(7, 3) },
            Color = new(0.30f, 0.55f, 0.30f), Height = 40f, Effect = "Unmanned = heat/instability climbs" },
        new() { Id = "coolant", Name = "COOLANT / VENTING", Deck = 2, Prop = 'V', Access = new[] { new Vector2I(12, 4) },
            Color = new(0.30f, 0.48f, 0.58f), Height = 34f, Effect = "Bleeds reactor heat (uses coolant)" },
        new() { Id = "bay1", Name = "STEWARD BAY A", Deck = 2, Prop = 'G', Access = new[] { new Vector2I(4, 8) },
            Color = new(0.40f, 0.42f, 0.46f), Height = 36f, StewardDock = true, Effect = "Steward dock: recharge & oil" },
        new() { Id = "bay2", Name = "STEWARD BAY B", Deck = 2, Prop = 'Q', Access = new[] { new Vector2I(8, 8) },
            Color = new(0.40f, 0.42f, 0.46f), Height = 36f, StewardDock = true, Effect = "Steward dock: recharge & oil" },
    };

    /// <summary>Arrival cells on Deck 3 next to the hull hatch, where the boarding party drops in.</summary>
    public static readonly Vector2I[] ArrivalCells =
    {
        new(4, 1), new(5, 1), new(5, 2), new(6, 1), new(6, 2), new(5, 3), new(6, 3),
    };

    public static Station StationAt(IEnumerable<Station> stations, int deck, Vector2I cell, DeckGrid grid) =>
        stations.FirstOrDefault(s => s.Deck == deck && grid.At(cell) == s.Prop);
}
