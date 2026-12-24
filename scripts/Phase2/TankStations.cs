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
    /// <summary>The block (or blocks) people turn to face when they can reach more than one.</summary>
    public Vector2I[] Hero = System.Array.Empty<Vector2I>();
    public bool StewardDock;
    public bool Living; // a facility people live in, not a post that must be manned
    public bool Optional; // worth doing on a quiet day, never missed when it is empty
    public bool Battle; // only matters in a fight: empty is normal, not an alarm
}

/// <summary>Every station: where people stand, what it is for. The cells are the ones drawn in TankLayout.</summary>
public static class TankStations
{
    static Vector2I[] At(params int[] xy) => Enumerable.Range(0, xy.Length / 2).Select(i => new Vector2I(xy[i * 2], xy[i * 2 + 1])).ToArray();

    public static List<Station> Build() => new()
    {
        // ---- Deck 1: command & gunnery ----
        new() { Id = "wartable", Name = "WAR TABLE", Deck = 0, Prop = 'W', Access = At(9, 7, 8, 9, 9, 10), Hero = At(9, 8), Effect = "Plans engagements: better firing odds" },
        new() { Id = "radar", Name = "RADAR / SONAR", Deck = 0, Prop = 'R', Access = At(6, 3), Hero = At(6, 2), Effect = "Unmanned = blind (no blips, only hull thuds)" },
        new() { Id = "scope", Name = "PERISCOPE / SCOPE", Deck = 0, Prop = 'S', Access = At(8, 6), Hero = At(7, 6),
            Effect = "The only eye outside [V]. Fires the main gun by eye, better with a gunner at the breech" },
        new() { Id = "terminal", Name = "A.E.G.I.S. TERMINAL", Deck = 0, Prop = 'M', Access = At(11, 3), Hero = At(11, 2), Effect = "Command terminal: orders & dilemmas" },
        new() { Id = "radio", Name = "RADIO / COMMS", Deck = 0, Prop = 'C', Access = At(10, 6, 11, 6), Hero = At(10, 5), Effect = "Tune 88-148 MHz while planning [T]. Manned = weak signals lock" },
        new() { Id = "cannon", Name = "MAIN CANNON I", Deck = 0, Prop = 'A', Battle = true, Access = At(3, 9, 2, 10), Hero = At(2, 9, 2, 8),
            Effect = "Port main gun: +20% to hit with the scope, and can fire without it" },
        new() { Id = "cannon2", Name = "MAIN CANNON II", Deck = 0, Prop = 'G', Battle = true, Access = At(15, 10, 14, 9), Hero = At(16, 9, 15, 9),
            Effect = "Starboard main gun. Either gun can fire; with both crewed you can fire both at once (2 SHELLS)" },
        new() { Id = "magazine", Name = "SHELL MAGAZINE", Deck = 0, Prop = 'N', Battle = true, Access = At(13, 13), Hero = At(13, 12),
            Effect = "Loader for both guns: +10% to hit. On a quiet watch, packs 4 AMMO into 1 SHELL, once a day" },
        new() { Id = "mortar", Name = "SIEGE MORTAR", Deck = 0, Prop = 'J', Battle = true, Access = At(3, 13), Hero = At(3, 12),
            Effect = "Lobs 1 SHELL over the horizon: range 40 and up, needs radar, half the noise of a main gun" },
        new() { Id = "mgport", Name = "PORT BOLTER", Deck = 0, Prop = 'P', Battle = true, Access = At(4, 5), Hero = At(3, 5),
            Effect = "Heavy bolter covering the left arc. Uses AMMO. Manned = hull impacts do half damage" },
        new() { Id = "mgstar", Name = "STARBOARD BOLTER", Deck = 0, Prop = 'Z', Battle = true, Access = At(12, 14), Hero = At(12, 15),
            Effect = "Heavy bolter covering the right arc. Uses AMMO. Manned = hull impacts do half damage" },
        new() { Id = SimBay.Id, Name = "SIMULATOR BAY", Deck = 0, Prop = 'I', Optional = true, Access = SimBay.Cells, Hero = At(7, 11),
            Effect = "Drill pods. A gun drill makes the main guns surer today and tomorrow. Empty while a contact is out there" },
        // ---- Deck 2: habitat & galley ----
        new() { Id = "bunks", Name = "SLEEPING QUARTERS", Living = true, Deck = 1, Prop = 'B', Access = At(5, 3, 6, 3, 8, 3, 9, 3, 11, 3, 12, 3, 11, 7, 12, 7, 14, 7, 3, 6, 10, 7),
            Hero = At(9, 1), Effect = "Rest day: fatigue, stress and health recover" },
        new() { Id = "replicator", Name = "KITCHEN / REPLICATOR", Deck = 1, Prop = 'F', Access = At(14, 10, 15, 10), Hero = At(14, 9, 16, 10), Effect = "Unmanned = pucks don't convert to rations" },
        new() { Id = "medbay", Name = "MEDBAY", Deck = 1, Prop = 'D', Access = At(4, 14, 4, 15), Hero = At(3, 14, 3, 15), Effect = "Medic treats whoever is worst off (uses medkits)" },
        new() { Id = Lab.Bench, Name = "SCIENCE BENCH", Deck = 1, Prop = 'H', Optional = true, Access = At(6, 6, 7, 6), Hero = At(6, 5), Effect = "Turns samples into pucks, slowly or fast [J]" },
        new() { Id = Vetting.Rig, Name = "BRAIN-SCAN RIG", Deck = 1, Prop = 'O', Optional = true, Access = At(6, 12, 5, 13), Hero = At(6, 13), Effect = "Reads newcomers: signs, never certainty [J]" },
        new() { Id = "entertainment", Name = "DOWNTIME CORNER", Living = true, Deck = 1, Prop = 'E', Access = At(12, 13, 12, 14, 12, 15), Effect = "Tapes: lowers stress, adds noise" },
        new() { Id = "washroom", Name = "SHOWERS / WASHROOM", Deck = 1, Prop = 'S', Living = true, Access = At(2, 7, 2, 9, 3, 11, 2, 8, 2, 10), Hero = At(1, 8, 1, 10),
            Effect = "Three stalls, two basins. Wash: +hygiene, uses 0.5 water each" },
        new() { Id = "dining", Name = "DINING TABLE", Deck = 1, Prop = 'T', Living = true, Access = At(7, 8, 6, 8, 8, 8, 9, 8, 5, 9, 10, 9, 6, 10, 11, 10, 8, 11, 9, 11, 7, 11), Hero = At(8, 9),
            Effect = "Eat and talk: lowers stress" },
        // ---- Deck 3: engineering & containment ----
        new() { Id = "hullhatch", Name = "HULL HATCH", Deck = 2, Prop = 'X', Access = At(7, 2), Hero = At(7, 1),
            Effect = "FORBIDDEN to open. Click it with nobody selected. Only an emergency order mans it: patches the hull" },
        new() { Id = "reactor", Name = "CONTAINMENT CORE", Deck = 2, Prop = 'K', Access = At(10, 9, 8, 10, 9, 10, 10, 8), Hero = At(9, 9, 8, 9, 9, 8, 8, 8), Effect = "Unmanned = heat/instability climbs" },
        new() { Id = "coolant", Name = "COOLANT / VENTING", Deck = 2, Prop = 'V', Access = At(15, 9), Hero = At(15, 8), Effect = "Bleeds reactor heat (uses coolant)" },
        new() { Id = "torpedo", Name = "TORPEDO RACK", Deck = 2, Prop = 'T', Battle = true, Access = At(14, 13, 15, 13), Hero = At(15, 12, 14, 12),
            Effect = "One heavy charge: 2 SHELLS, close range only, needs no scope or radar. Very loud" },
        new() { Id = "mgbelly", Name = "BELLY GUN", Deck = 2, Prop = 'm', Battle = true, Access = At(4, 14), Hero = At(3, 14),
            Effect = "Covers the ground under the hull. Uses AMMO. Manned = hull impacts do half damage" },
        new() { Id = "mines", Name = "MINE CHUTE", Deck = 2, Prop = 'N', Battle = true, Access = At(2, 10), Hero = At(1, 10),
            Effect = "Drops a contact mine behind the hull each watch something is close: 2 AMMO, quiet, works in the dark" },
        new() { Id = "cbrn", Name = "MASKS & SUITS", Deck = 2, Prop = 'U', Battle = true, Access = At(2, 8), Hero = At(1, 8),
            Effect = "Working filters halve radiation burns on this deck for 3 days. Servicing them takes a watch" },
        // in the cargo lock, behind bulkhead 3-D (RoomPlans)
        new() { Id = CargoLift.Id, Name = "CARGO LIFT", Deck = Rooms.IndexOf(CargoLift.Door), Prop = 'O', Optional = true, Access = At(6, 4, 5, 5), Hero = At(5, 4, 4, 4, 5, 3, 4, 3),
            Effect = "The only way down to the ground and back up. Until it is repaired nobody can leave the hull" },
        new() { Id = "bay1", Name = "STEWARD BAY A", Deck = 2, Prop = 'G', Access = At(10, 2), Hero = At(10, 1), StewardDock = true, Effect = "Steward dock: recharge & oil" },
        new() { Id = "bay2", Name = "STEWARD BAY B", Deck = 2, Prop = 'Q', Access = At(12, 5), Hero = At(12, 4), StewardDock = true, Effect = "Steward dock: recharge & oil" },
    };
}
