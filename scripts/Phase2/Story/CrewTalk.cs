using System.Collections.Generic;
using System.Linq;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>One way a subject can go: if `Requires` holds, the line comes from the pool `Say` and `Effects` is what it does.</summary>
public sealed record TalkVariant(string Say, string[] Requires, Dict Effects);

/// <summary>Something the Commander can bring up with one person from their dossier.</summary>
public sealed class TalkSubject
{
    public string Id, For, Label, Hint, Group;
    public string[] Requires;
    public List<TalkVariant> Variants;

    public bool Suits(CrewMember c) => For == (c.IsSteward ? "steward" : c.IsCommander ? "commander" : "crew");

    public static TalkSubject From(Dict d) => new()
    {
        Id = Sv.S(d, "id"), For = Sv.S(d, "for"), Label = Sv.S(d, "label"), Hint = Sv.S(d, "hint"), Group = Sv.S(d, "group", Sv.S(d, "id")), Requires = DataFile.Strings(d, "requires"),
        Variants = DataFile.Objects(d, "variants").Select(v => new TalkVariant(Sv.S(v, "say"), DataFile.Strings(v, "requires"), Sv.D(v, "effects"))).ToList(),
    };
}

/// <summary>The talk subjects of data/crew/talk.json and the lines each person has for them.</summary>
public static class CrewTalk
{
    static List<TalkSubject> _all;
    public static List<TalkSubject> Subjects => _all ??= DataFile.List(CrewVoices.Dir, "subjects", CrewVoices.Errors).Select(s => TalkSubject.From(s.entry)).ToList();

    public static string[] Lines(CrewMember c, string pool) =>
        c.IsSteward ? StewardData.Of(c.Id) is { } unit ? DataFile.Strings(unit.Talk, pool) : System.Array.Empty<string>()
        : CrewVoices.Voices.TryGetValue(c.Id, out var v) && v.Talk.TryGetValue(pool, out var l) ? l : System.Array.Empty<string>();

    public static string Bio(CrewMember c) => c.IsSteward ? StewardData.Of(c.Id)?.Bio ?? "" : CrewVoices.Voices.TryGetValue(c.Id, out var v) ? v.Bio : "";

    /// <summary>Their flaw as the crew would put it. Nobody aboard lets slip that there are Stewards before they have been found.</summary>
    public static string FlawOf(TankSim s, CrewMember c) =>
        !s.StewardsKnown && CrewVoices.Voices.TryGetValue(c.Id, out var v) && v.FlawUnsaid != "" ? v.FlawUnsaid : c.Flaw;

    public static IEnumerable<TalkSubject> For(TankSim s, CrewMember c) => Subjects.Where(t => t.Suits(c) && Conditions.All(t.Requires, s, c));
}

/// <summary>Keeps the Commander from asking the same person the same thing twice in a day, and people from repeating themselves.</summary>
public sealed class TalkBook
{
    readonly Dictionary<string, int> _day = new();  // "crew/group" -> the day it was last used
    readonly Dictionary<string, int> _said = new(); // "crew/pool" -> lines used so far

    public bool Spent(TankSim s, CrewMember c, TalkSubject t) => _day.GetValueOrDefault($"{c.Id}/{t.Group}") == s.Day;

    /// <summary>Why this person will not talk at all right now, or null.</summary>
    public static string Silent(TankSim s, CrewMember c) =>
        c.IsDead ? "There is nobody left to ask." : c.Deactivated ? "Switched off. The eye is dark." : c.Dormant ? "Battery flat. It does not hear you." : null;

    /// <summary>Raise a subject. Returns what they say, or null if it was refused (used up today, not on offer, or nobody to answer).</summary>
    public string Ask(TankSim s, CrewMember c, string subject)
    {
        if (Silent(s, c) != null || CrewTalk.For(s, c).FirstOrDefault(t => t.Id == subject) is not { } t || Spent(s, c, t)) return null;
        if (t.Variants.FirstOrDefault(v => Conditions.All(v.Requires, s, c)) is not { } way) return null;
        var pool = Silence.Spoken(s, CrewTalk.Lines(c, way.Say), CrewTalk.Lines(c, "silence"));
        if (pool.Length == 0) return null;
        _day[$"{c.Id}/{t.Group}"] = s.Day;
        string key = $"{c.Id}/{way.Say}";
        int n = _said.GetValueOrDefault(key, s.Day % pool.Length);
        _said[key] = (n + 1) % pool.Length;
        string line = s.Fill(pool[n % pool.Length], c); // before the effects: they answer as they were when you asked
        Effects.Apply(s, way.Effects, c);
        return line;
    }

    public Dict Capture() => new() { ["day"] = Numbers(_day), ["said"] = Numbers(_said) };

    public void Restore(Dict d)
    {
        _day.Clear(); _said.Clear();
        foreach (var (k, v) in Sv.D(d, "day")) _day[k.AsString()] = v.AsInt32();
        foreach (var (k, v) in Sv.D(d, "said")) _said[k.AsString()] = v.AsInt32();
    }

    static Dict Numbers(Dictionary<string, int> from)
    {
        var d = new Dict();
        foreach (var (k, v) in from.OrderBy(k => k.Key, System.StringComparer.Ordinal)) d[k] = v;
        return d;
    }
}
