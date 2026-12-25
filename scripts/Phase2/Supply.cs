using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Godot;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>How much is found and dropped, for however many there are and however full the shelves (v0.33, v0.35).
/// Up to eleven mouths nothing grows; from there each extra one brings <see cref="Share"/> of what one of the eleven gets: bigger is tighter, never hopeless.
/// From Circle III down there is also a top: she keeps <see cref="Keep"/> days a head and no more, so that what is found late in a run still matters.
/// Whoever is short gets all of it and something over; only full shelves get less. Cards and swaps are never touched.</summary>
public static class Supply
{
    /// <summary>What the drops and the stopping places were written for.</summary>
    public const int WrittenFor = 11;
    public const float Share = 0.85f;
    /// <summary>From this many mouths on the galley runs the second hopper: two pucks a watch where it was one. One more than the drops were written for.</summary>
    public const int SecondHopper = 12;
    /// <summary>From this circle down the shelves have a top (Days 1 to 10 are above it: lock 45).</summary>
    public const int KeptFrom = 3;
    /// <summary>Days of food and of water a head that she carries before anything is left on the ground, and the least part of a load that is taken all the same.</summary>
    public const float Keep = 10f, Least = 0.25f;
    /// <summary>Down there, with less than <see cref="Short"/> days a head left, there is this much more in a load: whoever packs it goes by how empty the last crates came back.</summary>
    public const float Short = 2f, Extra = 1.4f;
    static readonly string[] Eaten = { "rations", "water", "pucks" };
    /// <summary>What does not go by the head has a rack of a fixed size.</summary>
    static readonly Dictionary<string, float> Racks = new() { ["ammo"] = 60f, ["fuel"] = 10f, ["coolant"] = 140f };
    static readonly Regex Gain = new(@"\+(\d+)( rations?\b| water\b| pucks?\b| ammo\b| cutting fuel\b)", RegexOptions.Compiled);

    /// <summary>Everybody who eats aboard, on the list or not. The two from Yard Access do not count while nobody has been told about them.</summary>
    public static float Mouths(TankSim s) => s.Living.Count() + (s.Story.Has("stow_hidden") ? s.GuestPlates - s.Guests * 0.5f : s.GuestPlates);
    public static float Factor(float mouths) => 1f + Share * Mathf.Max(0f, mouths - WrittenFor) / WrittenFor;
    public static float Factor(TankSim s) => Factor(Mouths(s));

    static bool Topped(TankSim s) => s.March.Layer >= KeptFrom && s.Day > 10;
    /// <summary>Everything there is to eat, a puck being two plates that nobody has cooked yet.</summary>
    static float Food(TankSim s) => s.Rations + 2f * s.Pucks;
    /// <summary>Plates that still fit on the shelves.</summary>
    public static float Room(TankSim s) => Topped(s) ? Mathf.Max(0f, Keep * Mouths(s) - Food(s)) : 9999f;

    /// <summary>What a load of this store is multiplied by: the heads, and how bare the shelf is.</summary>
    static float Grows(TankSim s, string store)
    {
        if (!Eaten.Contains(store)) return 1f;
        float left = (store == "water" ? s.Water : Food(s)) / Mathf.Max(1f, Mouths(s));
        return Factor(s) * (Topped(s) && left < Short ? Extra : 1f);
    }

    /// <summary>The part of a load of this store that is taken aboard: all of it while there is room, never less than <see cref="Least"/>.</summary>
    static float Fits(TankSim s, string store, Dict load)
    {
        float by = Grows(s, store);
        if (!Topped(s)) return 1f;
        float n = Sv.F(load, store), room = store switch
        {
            "rations" or "pucks" => Room(s), "water" => Keep * Mouths(s) - s.Water, "ammo" => Racks[store] - s.Ammo, "fuel" => Racks[store] - s.Fuel, "coolant" => Racks[store] - s.Coolant, _ => 9999f,
        };
        float size = store is "rations" or "pucks" ? (Sv.F(load, "rations") + 2f * Sv.F(load, "pucks")) * by : store == "water" ? n * by : n;
        return size <= 0f ? 1f : Mathf.Clamp(room / size, Least, 1f);
    }

    /// <summary>A mission's drop, or what is found at a stopping place, for as many as there are and as much as fits. A swap (something is given for it) is left as it is written.</summary>
    public static Dict For(TankSim s, Dict effects)
    {
        var stores = Eaten.Concat(Racks.Keys).ToList();
        if (stores.Append("tapes").Any(k => Sv.F(effects, k) < 0f)) return effects;
        var given = effects.Duplicate(true);
        bool same = true;
        foreach (string k in stores.Where(k => Sv.F(effects, k) > 0f))
        {
            float written = Sv.F(effects, k), n = Mathf.Max(1f, Mathf.Round(written * Grows(s, k) * Fits(s, k, effects)));
            if (Mathf.IsEqualApprox(n, written)) continue;
            given[k] = n; same = false;
        }
        return same ? effects : given;
    }

    /// <summary>Something of this load stays on the ground because the shelves are full.</summary>
    public static bool Left(TankSim s, Dict effects) => Eaten.Any(k => Sv.F(effects, k) > 0f && Fits(s, k, effects) < 1f) && For(s, effects) != effects;

    /// <summary>The small print under the same choice, with the figure that will really be given.</summary>
    public static string Hint(TankSim s, Dict effects, string hint)
    {
        var given = For(s, effects);
        return given == effects ? hint : Gain.Replace(hint, m => $"+{Sv.F(given, Key(m.Groups[2].Value)):0}{m.Groups[2].Value}");
    }
    static string Key(string words) => words.Trim() switch { "ration" => "rations", "puck" => "pucks", "cutting fuel" => "fuel", var w => w };

    /// <summary>Pucks the galley can turn into plates in a watch.</summary>
    public static float Hopper(TankSim s) => Mathf.Min(s.Pucks, Mouths(s) >= SecondHopper ? 2f : 1f);

    /// <summary>How many the galley thinks of when it decides whether the kitchen has to be manned.</summary>
    public static float Table(TankSim s) => Mathf.Max(s.Living.Count(), Mouths(s) > WrittenFor ? Mouths(s) : 0f);
}
