using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

public sealed class Station
{
    public string Id, Name, Effect;
    /// <summary>The name on the floating tag. Short, so tags do not crowd each other.</summary>
    public string Tag;
    public int Deck;
    public char Prop;
    public Vector2I[] Access;
    /// <summary>The block (or blocks) people turn to face when they can reach more than one; also where the tag hangs.</summary>
    public Vector2I[] Hero = System.Array.Empty<Vector2I>();
    public bool StewardDock;
    public bool Living; // a facility people live in, not a post that must be manned
    public bool Battle; // only matters in a fight: empty is normal, not an alarm
}

/// <summary>Every station: where people stand, what it is for. The cells are the ones drawn in TankLayout.</summary>
public static class TankStations
{
    static Vector2I[] At(params int[] xy) => Enumerable.Range(0, xy.Length / 2).Select(i => new Vector2I(xy[i * 2], xy[i * 2 + 1])).ToArray();

    public static List<Station> Build() => new()
    {
        // ---- Deck 1: command & gunnery ----
        new() { Id = "wartable", Name = "WAR TABLE", Tag = "WAR TABLE", Deck = 0, Prop = 'W', Access = At(11, 5, 10, 7, 11, 8), Hero = At(11, 6), Effect = "Plans engagements: better firing odds" },
        new() { Id = "radar", Name = "RADAR / SONAR", Tag = "RADAR", Deck = 0, Prop = 'R', Access = At(2, 2), Hero = At(2, 1), Effect = "Unmanned = blind (no blips, only hull thuds)" },
        new() { Id = "scope", Name = "PERISCOPE / SCOPE", Tag = "PERISCOPE", Deck = 0, Prop = 'S', Access = At(9, 6), Hero = At(8, 6),
            Effect = "The only eye outside [V]. Fires the main gun by eye, better with a gunner at the breech" },
        new() { Id = "terminal", Name = "A.E.G.I.S. TERMINAL", Tag = "A.E.G.I.S.", Deck = 0, Prop = 'M', Access = At(6, 2), Hero = At(6, 1), Effect = "Command terminal: orders & dilemmas" },
        new() { Id = "radio", Name = "RADIO / COMMS", Tag = "RADIO", Deck = 0, Prop = 'C', Access = At(12, 4, 11, 4), Hero = At(12, 3), Effect = "Tune 88-148 MHz while planning [T]. Manned = weak signals lock" },
        new() { Id = "cannon", Name = "MAIN CANNON I", Tag = "CANNON I", Deck = 0, Prop = 'A', Battle = true, Access = At(5, 6, 4, 7), Hero = At(4, 6, 4, 5),
            Effect = "Port main gun: +20% to hit with the scope, and can fire without it" },
        new() { Id = "cannon2", Name = "MAIN CANNON II", Tag = "CANNON II", Deck = 0, Prop = 'G', Battle = true, Access = At(16, 5, 14, 4), Hero = At(16, 4, 15, 4),
            Effect = "Starboard main gun. Either gun can fire; with both crewed you can fire both at once (2 SHELLS)" },
        new() { Id = "magazine", Name = "SHELL MAGAZINE", Tag = "MAGAZINE", Deck = 0, Prop = 'N', Battle = true, Access = At(15, 8), Hero = At(15, 7),
            Effect = "Loader for both guns: +10% to hit. On a quiet watch, packs 4 AMMO into 1 SHELL, once a day" },
        new() { Id = "mortar", Name = "SIEGE MORTAR", Tag = "MORTAR", Deck = 0, Prop = 'J', Battle = true, Access = At(15, 10), Hero = At(15, 9),
            Effect = "Lobs 1 SHELL over the horizon: range 40 and up, needs radar, half the noise of a main gun" },
        new() { Id = "mgport", Name = "PORT BOLTER", Tag = "PORT BOLTER", Deck = 0, Prop = 'P', Battle = true, Access = At(4, 9), Hero = At(3, 9),
            Effect = "Heavy bolter covering the left arc. Uses AMMO. Manned = hull impacts do half damage" },
        new() { Id = "mgstar", Name = "STARBOARD BOLTER", Tag = "STBD BOLTER", Deck = 0, Prop = 'Z', Battle = true, Access = At(7, 12), Hero = At(7, 13),
            Effect = "Heavy bolter covering the right arc. Uses AMMO. Manned = hull impacts do half damage" },
        // ---- Deck 2: habitat & galley ----
        new() { Id = "bunks", Name = "SLEEPING QUARTERS", Tag = "BUNKS", Living = true, Deck = 1, Prop = 'B', Access = At(1, 3, 2, 3, 4, 3, 5, 3, 7, 3, 8, 3, 12, 5, 13, 5, 15, 5),
            Hero = At(5, 1), Effect = "Rest day: fatigue, stress and health recover" },
        new() { Id = "replicator", Name = "KITCHEN / REPLICATOR", Tag = "GALLEY", Deck = 1, Prop = 'F', Access = At(16, 8, 17, 8), Hero = At(16, 7, 18, 8), Effect = "Unmanned = pucks don't convert to rations" },
        new() { Id = "medbay", Name = "MEDBAY", Tag = "MEDBAY", Deck = 1, Prop = 'D', Access = At(5, 12, 5, 13), Hero = At(4, 12, 4, 13), Effect = "Medic treats whoever is worst off (uses medkits)" },
        new() { Id = "entertainment", Name = "DOWNTIME CORNER", Tag = "DOWNTIME", Living = true, Deck = 1, Prop = 'E', Access = At(14, 11, 14, 12, 14, 13), Effect = "Tapes: lowers stress, adds noise" },
        new() { Id = "washroom", Name = "SHOWERS / WASHROOM", Tag = "SHOWERS", Deck = 1, Prop = 'S', Living = true, Access = At(2, 4, 2, 6, 3, 8, 2, 5, 2, 7), Hero = At(1, 5, 1, 7),
            Effect = "Three stalls, two basins. Wash: +hygiene, uses 0.5 water each" },
        new() { Id = "dining", Name = "DINING TABLE", Tag = "TABLE", Deck = 1, Prop = 'T', Living = true, Access = At(8, 5, 7, 5, 9, 5, 10, 5, 6, 6, 11, 6, 7, 7, 12, 7, 9, 8, 10, 8, 8, 8), Hero = At(9, 6),
            Effect = "Eat and talk: lowers stress" },
        // ---- Deck 3: engineering & containment ----
        new() { Id = "hullhatch", Name = "HULL HATCH", Tag = "HULL HATCH", Deck = 2, Prop = 'X', Access = At(2, 2), Hero = At(2, 1),
            Effect = "FORBIDDEN to open. Click it with nobody selected. Only an emergency order mans it: patches the hull" },
        new() { Id = "reactor", Name = "CONTAINMENT CORE", Tag = "CORE", Deck = 2, Prop = 'K', Access = At(9, 7, 7, 8, 8, 8, 9, 6), Hero = At(8, 7, 7, 7, 8, 6, 7, 6), Effect = "Unmanned = heat/instability climbs" },
        new() { Id = "coolant", Name = "COOLANT / VENTING", Tag = "COOLANT", Deck = 2, Prop = 'V', Access = At(15, 7), Hero = At(15, 6), Effect = "Bleeds reactor heat (uses coolant)" },
        new() { Id = "torpedo", Name = "TORPEDO RACK", Tag = "TORPEDOES", Deck = 2, Prop = 'T', Battle = true, Access = At(13, 12, 14, 12), Hero = At(14, 11, 13, 11),
            Effect = "One heavy charge: 2 SHELLS, close range only, needs no scope or radar. Very loud" },
        new() { Id = "mgbelly", Name = "BELLY GUN", Tag = "BELLY GUN", Deck = 2, Prop = 'm', Battle = true, Access = At(5, 12), Hero = At(4, 12),
            Effect = "Covers the ground under the hull. Uses AMMO. Manned = hull impacts do half damage" },
        new() { Id = "mines", Name = "MINE CHUTE", Tag = "MINE CHUTE", Deck = 2, Prop = 'N', Battle = true, Access = At(2, 8), Hero = At(1, 8),
            Effect = "Drops a contact mine behind the hull each watch something is close: 2 AMMO, quiet, works in the dark" },
        new() { Id = "cbrn", Name = "MASKS & SUITS", Tag = "SUIT RACK", Deck = 2, Prop = 'U', Battle = true, Access = At(2, 6), Hero = At(1, 6),
            Effect = "Working filters halve radiation burns on this deck for 3 days. Servicing them takes a watch" },
        new() { Id = "bay1", Name = "STEWARD BAY A", Tag = "BAY A", Deck = 2, Prop = 'G', Access = At(5, 2), Hero = At(5, 1), StewardDock = true, Effect = "Steward dock: recharge & oil" },
        new() { Id = "bay2", Name = "STEWARD BAY B", Tag = "BAY B", Deck = 2, Prop = 'Q', Access = At(10, 4), Hero = At(10, 3), StewardDock = true, Effect = "Steward dock: recharge & oil" },
    };
}
