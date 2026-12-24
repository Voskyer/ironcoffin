using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>One broadcast on the band. Loaded from res://data/radio/*.json (see the README in that folder).</summary>
public sealed class Transmission : StoryEntry
{
    public string Source = "UNKNOWN", Kind = "voice", Sound = "voice";
    public string Clue => Note;
    public float Freq, Strength = 0.8f, Width = 0.5f, Stress, Compliance;
    /// <summary>For broadcasts written once and spoken by whichever crewmate was left behind: that crewmate's id.</summary>
    public string Cast = "";

    public static Transmission From(string file, Dict d)
    {
        var t = new Transmission
        {
            Source = Sv.S(d, "source", "UNKNOWN"), Kind = Sv.S(d, "kind", "voice"), Freq = Sv.F(d, "freq"), Strength = Sv.F(d, "strength", 0.8f),
            Width = Mathf.Max(0.1f, Sv.F(d, "width", 0.5f)), Stress = Sv.F(d, "stress"), Compliance = Sv.F(d, "compliance"), Cast = Sv.S(d, "cast"),
        }.Read<Transmission>(file, d);
        t.Note = Sv.S(d, "clue");
        t.Sound = Sv.S(d, "sound", t.Kind);
        return t;
    }

    /// <summary>The same script on one crewmate's own suit frequency.</summary>
    public Transmission For(string crewId)
    {
        var t = (Transmission)MemberwiseClone();
        t.Id = $"{Id}@{crewId}"; t.Cast = crewId; t.Freq = RadioData.SuitBand[crewId];
        return t;
    }
}

public static class RadioData
{
    public const string Dir = "res://data/radio/";
    /// <summary>Each crewmate's suit radio, for "cast": "abandoned" broadcasts. Keep 92.8 - 100.8 MHz free for these.</summary>
    public static readonly Dictionary<string, float> SuitBand = new() { ["okafor"] = 94.2f, ["brandt"] = 95.2f, ["reyes"] = 96.2f, ["tanaka"] = 97.2f, ["volkova"] = 98.2f, ["pereira"] = 93.3f, ["novak"] = 99.2f, ["kessler"] = 100.2f, ["ashdown"] = 96.7f, ["rook"] = 98.7f };
    public static readonly List<string> Errors = new();
    static List<Transmission> _written, _all;

    /// <summary>As written in the files.</summary>
    public static IReadOnlyList<Transmission> Written => _written ??= LoadAll();
    /// <summary>As heard: abandoned-crew scripts are copied out once per crewmate.</summary>
    public static IReadOnlyList<Transmission> All => _all ??= Written.SelectMany(t => t.Cast == "abandoned" ? SuitBand.Keys.Select(t.For) : new[] { t }).ToList();

    static List<Transmission> LoadAll()
    {
        Errors.Clear();
        var list = new List<Transmission>();
        foreach (var (file, d) in DataFile.List(Dir, "transmissions", Errors))
        {
            var t = Transmission.From(file, d);
            if (t.Id == "" || (t.Cast == "" && t.Freq is < RadioSet.Min or > RadioSet.Max)) Errors.Add($"{file}: '{t.Id}' needs an id and a freq of 88-148");
            else if (list.Any(o => o.Id == t.Id)) Errors.Add($"{file}: duplicate id '{t.Id}'");
            else list.Add(t);
        }
        foreach (var e in Errors) GD.PushWarning("radio data: " + e);
        return list;
    }
}
