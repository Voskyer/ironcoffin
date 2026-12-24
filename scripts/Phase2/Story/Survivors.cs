using System.Collections.Generic;
using System.Linq;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>Somebody met on Hel who can turn up again: who they are, and for each state the cases in which it holds.</summary>
public sealed record Survivor(string Id, string Name, string Who, int Circle, Dictionary<string, List<string[]>> Cases, Dict Says);

/// <summary>What has become of everybody met on the way down (v0.31). Nothing is stored: a state is read off the flags the cards set, so an old
/// save knows as much as a new one. Data files ask with `survivor:&lt;id&gt;=&lt;state&gt;`. Words: data/lore/survivors.json, and any other file
/// in data/lore/ with a `survivors` list.</summary>
public static class Survivors
{
    public const string Unmet = "unmet";
    /// <summary>In the order they are looked for: whoever is lost is not also aboard.</summary>
    public static readonly string[] States = { "lost", "aboard", "left", "met" };
    static List<Survivor> _all;
    public static List<Survivor> All => _all ??= DataFile.List(Lore.Dir, "survivors", Lore.Errors).Select(e => From(e.entry)).ToList();

    static Survivor From(Dict d) => new(Sv.S(d, "id"), Sv.S(d, "name"), Sv.S(d, "who"), Sv.I(d, "circle"),
        States.ToDictionary(s => s, s => d.ContainsKey(s) ? d[s].AsGodotArray().Select(c => c.AsGodotArray().Select(t => t.AsString()).ToArray()).ToList() : new()), Sv.D(d, "says"));

    public static Survivor Of(string id) => All.FirstOrDefault(p => p.Id == id);
    public static string State(TankSim s, Survivor p) => States.FirstOrDefault(state => p.Cases[state].Any(c => Conditions.All(c, s))) ?? Unmet;

    /// <summary>The test `id=state`.</summary>
    public static bool Is(TankSim s, string test)
    {
        int at = test.IndexOf('=');
        return at > 0 && Of(test[..at]) is { } p && State(s, p) == test[(at + 1)..];
    }

    /// <summary>Is `id=state` something that can be asked?</summary>
    public static bool Known(string test)
    {
        int at = test.IndexOf('=');
        return at > 0 && Of(test[..at]) is { } p && test[(at + 1)..] is var state && (state == Unmet || States.Contains(state) && p.Cases[state].Count > 0);
    }
}
