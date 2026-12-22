using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>Turns the living-tank routine (where someone is, what they are doing) into a pose on a real anchor:
/// a stool at the table, the edge of the cot, a bunk, the shower tray, or standing up against the console they work.</summary>
public static class CrewPoses
{
    public const int Command = 0, Habitat = 1;
    public const float SeatHeight = 10f, CotHeight = 19f, TrayHeight = 7f, BunkHeight = 22f;
    /// <summary>How far from the middle of the access cell the body moves toward the thing it uses, in tiles.</summary>
    public const float LeanIn = 0.16f, SeatIn = 0.12f;

    /// <summary>The three shower stalls: which cell you step in from, the tray you stand on, and the ending of its curtain's art.</summary>
    public static readonly Dictionary<Vector2I, (Vector2I tray, string look)> Showers = new()
    {
        [new(2, 4)] = (new(1, 4), ""), [new(2, 6)] = (new(1, 6), "_b"), [new(3, 8)] = (new(2, 8), "_c"),
    };

    /// <summary>The stool standing on each seat cell of Deck 2. Nine of those at the table belong to someone; every one is different (no clone blocks).</summary>
    public static readonly Dictionary<Vector2I, string> Seats = new()
    {
        [new(8, 5)] = "seat_hale", [new(7, 5)] = "seat_okafor", [new(9, 5)] = "seat_brandt", [new(10, 5)] = "seat_kessler", [new(6, 6)] = "seat_reyes",
        [new(11, 6)] = "seat_tanaka", [new(7, 7)] = "seat_novak", [new(12, 7)] = "seat_pereira", [new(9, 8)] = "seat_volkova", [new(10, 8)] = "seat_spare_a", [new(8, 8)] = "seat_spare_b",
        [new(14, 11)] = "seat_down_a", [new(14, 12)] = "seat_down_b", [new(14, 13)] = "seat_down_c",
    };

    /// <summary>The swivel chairs of Deck 1, bolted to the floor at the war table, the sonar, the terminal and the radio.</summary>
    public static readonly Dictionary<Vector2I, string> Chairs = new()
    {
        [new(2, 2)] = "chair_radar", [new(6, 2)] = "chair_terminal", [new(12, 4)] = "chair_radio", [new(11, 5)] = "chair_war_a", [new(10, 7)] = "chair_war_b", [new(11, 8)] = "chair_war_c",
    };

    /// <summary>Access cells in the order the bunks are laid out in TankArt.</summary>
    static readonly string[] BunkOrder = { "hale", "okafor", "brandt", "reyes", "tanaka", "volkova", "pereira", "novak", "kessler" };

    /// <summary>The place at a station this person goes to first: their own bunk or stool.</summary>
    public static Vector2I? OwnPlace(string id, Station s)
    {
        if (s.Id == "bunks") return System.Array.IndexOf(BunkOrder, id) is var i and >= 0 ? s.Access[i] : null;
        if (s.Id != "dining") return null;
        foreach (var (cell, seat) in Seats)
            if (seat == "seat_" + id) return cell;
        return null;
    }

    /// <summary>The way to look from an access cell to be facing the station it belongs to.</summary>
    public static Facing Toward(DeckGrid g, Station s, Vector2I cell, Facing otherwise)
    {
        foreach (var f in Facings.All)
            if (s.Hero.Contains(cell + (Vector2I)f.Grid())) return f;
        foreach (var f in Facings.All)
            if (g.At(cell + (Vector2I)f.Grid()) == s.Prop) return f;
        return otherwise;
    }

    public static Vector2 SeatAt(DeckGrid g, Station s, Vector2I cell) => (Vector2)cell + Toward(g, s, cell, Facing.SE).Grid() * SeatIn;

    public static CrewPose For(TankScene t, CrewMember c)
    {
        if (c.IsSteward) return StewardLook.Pose(t, c);
        if (c.IsMoving) return new(CrewAction.Walk, c.Facing, c.Pos);
        var cell = c.Cell;
        if (c.Checking is { } look) return new(look.Act, look.Look, c.Pos + (look.Act == CrewAction.OperateStation ? look.Look.Grid() * LeanIn : Vector2.Zero));
        var s = t.Stations.FirstOrDefault(s => s.Deck == c.Deck && s.Access.Contains(cell));
        if (s == null || c.Pos.DistanceTo(cell) > 0.05f) return new(CrewAction.Idle, c.Facing, c.Pos);
        var g = t.Decks[c.Deck];
        var facing = Toward(g, s, cell, c.Facing);
        // planning: arriving at the post you were given counts as using it. During the watches the shift schedule decides.
        bool posted = c.AssignedStation == s.Id && c.Post?.Cell == cell && (t.Planning || t.Cycle.Phase == DayPhase.Event || c.Activity != Activity.Idle);
        if (c.Deck == Habitat)
            switch (s.Id)
            {
                case "bunks" when c.Activity == Activity.Sleeping || posted || c.Fatigue >= 85f:
                    return new(CrewAction.Sleep, Facing.SE, new Vector2(cell.X, cell.Y - 2), BunkHeight);
                case "dining" or "entertainment":
                    bool meal = s.Id == "dining" && (c.Activity == Activity.Eating || posted || t.Cycle.Phase == DayPhase.Briefing);
                    return new(meal ? CrewAction.EatDrink : CrewAction.Sit, facing, SeatAt(g, s, cell), SeatHeight);
                case "washroom" when c.Activity == Activity.Showering || posted:
                    if (Showers.TryGetValue(cell, out var stall)) return new(CrewAction.Shower, Facing.SE, stall.tray, TrayHeight);
                    return new(CrewAction.OperateStation, facing, cell + facing.Grid() * LeanIn); // the basin
                case "medbay" when c.Activity == Activity.Treatment: // the patient sits on the edge of the cot, facing out
                    return new(CrewAction.Sit, facing.Opposite(), cell + facing.Grid() * 0.62f, CotHeight);
            }
        if (posted && c.Deck == Command && Chairs.ContainsKey(cell)) return new(CrewAction.Console, facing, SeatAt(g, s, cell), SeatHeight);
        if (posted && !s.Living) return new(CrewAction.OperateStation, facing, cell + facing.Grid() * LeanIn);
        return new(CrewAction.Idle, facing, c.Pos);
    }
}
