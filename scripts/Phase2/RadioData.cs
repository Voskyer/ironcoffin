using System.Collections.Generic;
using System.Linq;
using Godot;

namespace IronCoffin.Phase2;

/// <summary>One broadcast on the band. Loaded from res://data/radio/*.json (see the README in that folder).</summary>
public sealed class Transmission
{
    public string Id, Source = "UNKNOWN", Kind = "voice", Title = "", Text = "", Clue = "";
    public float Freq, Strength = 0.8f, Width = 0.5f, Stress, Compliance;
    public int DayFrom = 1, DayTo = 9999;
    public string[] Requires = System.Array.Empty<string>();
}

public static class RadioData
{
    public const string Dir = "res://data/radio/";
    public static readonly List<string> Errors = new();
    static List<Transmission> _all;

    public static IReadOnlyList<Transmission> All => _all ??= LoadAll();

    public static List<Transmission> LoadAll()
    {
        Errors.Clear();
        var list = new List<Transmission>();
        foreach (var file in DirAccess.GetFilesAt(Dir).Where(f => f.EndsWith(".json")).OrderBy(f => f))
        {
            var json = new Json();
            if (json.Parse(FileAccess.GetFileAsString(Dir + file)) != Error.Ok || json.Data.VariantType != Variant.Type.Dictionary)
            {
                Errors.Add($"{file}: not valid JSON (line {json.GetErrorLine()}: {json.GetErrorMessage()})");
                continue;
            }
            var root = json.Data.AsGodotDictionary();
            if (!root.ContainsKey("transmissions")) { Errors.Add($"{file}: no \"transmissions\" list"); continue; }
            foreach (var entry in root["transmissions"].AsGodotArray())
            {
                var t = Parse(entry.AsGodotDictionary());
                if (t.Id == "" || t.Freq < RadioSet.Min || t.Freq > RadioSet.Max) Errors.Add($"{file}: '{t.Id}' needs an id and a freq of 88-148");
                else if (list.Any(o => o.Id == t.Id)) Errors.Add($"{file}: duplicate id '{t.Id}'");
                else list.Add(t);
            }
        }
        foreach (var e in Errors) GD.PushWarning("radio data: " + e);
        return list;
    }

    static Transmission Parse(Godot.Collections.Dictionary d)
    {
        string S(string k, string fallback = "") => d.ContainsKey(k) ? d[k].AsString() : fallback;
        float F(string k, float fallback = 0f) => d.ContainsKey(k) ? d[k].AsSingle() : fallback;
        return new Transmission
        {
            Id = S("id"), Source = S("source", "UNKNOWN"), Kind = S("kind", "voice"), Title = S("title"), Text = S("text"), Clue = S("clue"),
            Freq = F("freq"), Strength = F("strength", 0.8f), Width = Mathf.Max(0.1f, F("width", 0.5f)),
            Stress = F("stress"), Compliance = F("compliance"),
            DayFrom = (int)F("day_from", 1), DayTo = (int)F("day_to", 9999),
            Requires = d.ContainsKey("requires") ? d["requires"].AsGodotArray().Select(v => v.AsString()).ToArray() : System.Array.Empty<string>(),
        };
    }
}
