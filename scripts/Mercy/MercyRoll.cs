using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;

namespace IronCoffin.Mercy;

/// <summary>Who is still alive aboard the Small Mercy when the hatch opens, and what is lying about in her. Fixed for a run by its map seed, like whatever
/// is behind door 3-C: loading a save never changes it, and nobody is told until they have gone in and looked.</summary>
public sealed class MercyRoll
{
    public const int Fewest = 2, Most = 5;
    /// <summary>Set by the tests and the screenshot tool.</summary>
    public static MercyRoll Force;

    public readonly HashSet<string> Alive = new();
    public readonly List<(string item, Vector2I cell)> Loot = new();

    /// <summary>On our side of the lift door: small things and one box of spares, for whoever is not cutting.</summary>
    static readonly string[] NearAlways = { "ration", "water", "spares" }, NearOne = { "ammo", "tape", "medstrip" };
    /// <summary>Behind it: what a hull runs on, and two finds that change from run to run.</summary>
    static readonly string[] FarAlways = { "shells", "fuel", "coolant", "medstrip", "ration" }, FarTwo = { "traumakit", "pucks", "battery", "ammo", "water" };

    public static MercyRoll For(TankSim s) => Force ?? Of(s.March.RunSeed);

    public static MercyRoll Of(int seed)
    {
        var dice = new Random(March.Mix(seed, "small mercy", 1)); // its own dice: the run's are not touched
        var roll = new MercyRoll();
        int alive = Fewest + dice.Next(Most - Fewest + 1);
        // two of those left are always people: the goat never makes up the minimum
        var people = Shuffled(MercyBook.Ids.Where(MercyBook.Human), dice);
        roll.Alive.UnionWith(people.Take(Fewest));
        roll.Alive.UnionWith(Shuffled(people.Skip(Fewest).Append("goat"), dice).Take(alive - Fewest));
        roll.Scatter(dice);
        return roll;
    }

    /// <summary>All five of them, for the checks that are about something else.</summary>
    public static MercyRoll Everyone(int seed = 1)
    {
        var roll = new MercyRoll();
        roll.Alive.UnionWith(MercyBook.Ids);
        roll.Scatter(new Random(seed));
        return roll;
    }

    void Scatter(Random dice)
    {
        Lay(NearAlways.Concat(Shuffled(NearOne, dice).Take(1)), MercyPlan.LootNear, dice);
        Lay(FarAlways.Concat(Shuffled(FarTwo, dice).Take(2)), MercyPlan.LootFar, dice);
    }

    void Lay(IEnumerable<string> items, Vector2I[] cells, Random dice) => Loot.AddRange(items.Zip(Shuffled(cells, dice)));

    static List<T> Shuffled<T>(IEnumerable<T> from, Random dice)
    {
        var list = from.ToList();
        for (int i = list.Count - 1; i > 0; i--) { int j = dice.Next(i + 1); (list[i], list[j]) = (list[j], list[i]); }
        return list;
    }
}
