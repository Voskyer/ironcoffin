using System.Collections.Generic;
using System.Linq;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>Something that grows on Hel and can be put through the bench. Mass is what a full sample weighs, Yield the pucks a kilogram gives, Taint how
/// much of what it was stays in it (0-100).</summary>
public sealed record Species(string Id, string Name, string Kind, float Mass, float Yield, float Taint, string Look, string Clean, string Bad);

/// <summary>One thing the replicator can be asked for in place of a plain puck, and what it does at lights out.</summary>
public sealed record Dish(string Id, string Name, bool Drink, float Pucks, float Water, float Stress, string[] Favourite, string Line, string Drifted);

/// <summary>Somebody met below who asks to come aboard. Truths = what they may be, fixed for a run by its map seed.</summary>
public sealed record Recruit(string Id, string Name, string Role, string Mission, Godot.Vector2I Cell, string[] Truths, Dict Words, Dict Boon, string BoonLine);

/// <summary>Everything the science sheet says and weighs, from data/lab/. Read once.</summary>
public static class LabData
{
    public const string Dir = "res://data/lab/";
    public static readonly List<string> Errors = new();
    static List<Species> _species;
    static List<Dish> _dishes;
    static List<Recruit> _recruits;
    static Dict _lines;

    public static List<Species> AllSpecies => _species ??= List("species").Select(d => new Species(Sv.S(d, "id"), Sv.S(d, "name"), Sv.S(d, "kind"), Sv.F(d, "mass"), Sv.F(d, "yield"), Sv.F(d, "taint"),
        Sv.S(d, "look"), Sv.S(d, "clean"), Sv.S(d, "bad"))).ToList();
    public static List<Dish> Dishes => _dishes ??= List("dishes").Select(d => new Dish(Sv.S(d, "id"), Sv.S(d, "name"), Sv.B(d, "drink"), Sv.F(d, "pucks"), Sv.F(d, "water"), Sv.F(d, "stress"),
        DataFile.Strings(d, "favourite"), Sv.S(d, "line"), Sv.S(d, "drifted"))).ToList();
    public static List<Recruit> Recruits => _recruits ??= List("recruits").Select(d =>
    {
        var at = d["at"].AsGodotArray();
        return new Recruit(Sv.S(d, "id"), Sv.S(d, "name"), Sv.S(d, "role"), Sv.S(d, "mission"), new(at[0].AsInt32(), at[1].AsInt32()), DataFile.Strings(d, "truths"), d, Sv.D(d, "boon"), Sv.S(d, "boon_line"));
    }).ToList();

    public static Species Of(string id) => AllSpecies.FirstOrDefault(s => s.Id == id);
    public static Recruit Person(string id) => Recruits.FirstOrDefault(r => r.Id == id);
    /// <summary>A line of the sheet itself (data/lab/lab.json, "lines").</summary>
    public static string Line(string key)
    {
        _lines ??= DataFile.Files(Dir, Errors).Select(f => f.root).FirstOrDefault(r => r.ContainsKey("lines")) is { } root ? Sv.D(root, "lines") : new Dict();
        return Sv.S(_lines, key);
    }

    static IEnumerable<Dict> List(string name) => DataFile.List(Dir, name, Errors).Select(e => e.entry);
}
