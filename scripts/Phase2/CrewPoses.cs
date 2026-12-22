using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>Turns the living-tank routine (where someone is, what they are doing) into a pose on a real anchor:
/// a stool at the table, the edge of the cot, a bunk, the shower tray, or standing up against the console they work.</summary>
public static class CrewPoses
{
    const int Habitat = 1;
    public const float SeatHeight = 10f, CotHeight = 19f, TrayHeight = 7f, BunkHeight = 22f;
    /// <summary>How far from the middle of the access cell the body moves toward the thing it uses, in tiles.</summary>
    public const float LeanIn = 0.16f, SeatIn = 0.12f;
    static readonly Vector2I ShowerDoor = new(3, 4);
    public static readonly Vector2I ShowerTray = new(2, 4);

    /// <summary>The stool standing on each seat cell. Nine of the ten at the table belong to someone; every one is different (no clone blocks).</summary>
    public static readonly Dictionary<Vector2I, string> Seats = new()
    {
        [new(8, 4)] = "seat_okafor", [new(9, 4)] = "seat_hale", [new(10, 4)] = "seat_brandt", [new(11, 4)] = "seat_kessler", [new(7, 5)] = "seat_reyes",
        [new(12, 5)] = "seat_tanaka", [new(7, 6)] = "seat_novak", [new(12, 6)] = "seat_pereira", [new(9, 7)] = "seat_volkova", [new(10, 7)] = "seat_spare_a",
        [new(16, 4)] = "seat_down_a", [new(16, 5)] = "seat_down_b", [new(16, 6)] = "seat_down_c",
    };

    /// <summary>Access cells in the order the bunks are laid out in TankArt.</summary>
    static readonly string[] BunkOrder = { "hale", "okafor", "brandt", "reyes", "tanaka", "volkova", "pereira", "novak", "kessler" };

    /// <summary>The place at a station this person goes to first: their own bunk or stool; in the washroom the shower before the basin.</summary>
    public static Vector2I? OwnPlace(string id, Station s)
    {
        if (s.Id == "washroom") return ShowerDoor;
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
            if (g.At(cell + (Vector2I)f.Grid()) == s.Prop) return f;
        return otherwise;
    }

    public static Vector2 SeatAt(DeckGrid g, Station s, Vector2I cell) => (Vector2)cell + Toward(g, s, cell, Facing.SE).Grid() * SeatIn;

    public static CrewPose For(TankScene t, CrewMember c)
    {
        if (c.IsSteward) return StewardLook.Pose(t, c);
        if (c.IsMoving) return new(CrewAction.Walk, c.Facing, c.Pos);
        var cell = c.Cell;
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
                    if (cell == ShowerDoor) return new(CrewAction.Shower, Facing.SE, ShowerTray, TrayHeight);
                    return new(CrewAction.OperateStation, facing, cell + facing.Grid() * LeanIn); // the basin
                case "medbay" when c.Activity == Activity.Treatment: // the patient sits on the edge of the cot, facing out
                    return new(CrewAction.Sit, facing.Opposite(), cell + facing.Grid() * 0.62f, CotHeight);
            }
        if (posted && !s.Living) return new(CrewAction.OperateStation, facing, cell + facing.Grid() * LeanIn);
        return new(CrewAction.Idle, facing, c.Pos);
    }
}
