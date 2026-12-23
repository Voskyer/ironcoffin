using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using Godot;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>The part of the proof-read that keeps hints honest (v0.28): where the small print under a choice names a number of a store
/// ("+8 water", "-6 compliance"), the choice must really do that. An option fired from a gun is left alone: the gun adds its own costs.</summary>
public static partial class DataCheck
{
    static readonly Regex Promise = new(@"([+\-])\s?(\d+(?:\.\d+)?)\s+(core heat|cutting fuel|[a-z]+)", RegexOptions.Compiled);
    static readonly Dictionary<string, string> Stores = new()
    {
        ["ration"] = "rations", ["rations"] = "rations", ["water"] = "water", ["shell"] = "shells", ["shells"] = "shells", ["coolant"] = "coolant",
        ["compliance"] = "compliance", ["hull"] = "hull", ["heat"] = "heat", ["core heat"] = "heat", ["ammo"] = "ammo", ["spare"] = "spares", ["spares"] = "spares",
        ["fuel"] = "fuel", ["cutting fuel"] = "fuel", ["medkit"] = "medkits", ["medkits"] = "medkits", ["puck"] = "pucks", ["pucks"] = "pucks", ["noise"] = "noise",
        ["tape"] = "tapes", ["tapes"] = "tapes",
    };

    static void Hints(List<(string file, Dict root)> roots)
    {
        foreach (var (file, root) in roots) Hinted(file, root);
    }

    static void Hinted(string file, Variant v)
    {
        if (v.VariantType == Variant.Type.Array) { foreach (var x in v.AsGodotArray()) Hinted(file, x); return; }
        if (v.VariantType != Variant.Type.Dictionary) return;
        var d = v.AsGodotDictionary();
        if (d.ContainsKey("hint") && d.ContainsKey("effects") && d["effects"].VariantType == Variant.Type.Dictionary && !d.ContainsKey("gun"))
        {
            var effects = d["effects"].AsGodotDictionary();
            foreach (Match m in Promise.Matches(Sv.S(d, "hint")))
            {
                if (!Stores.TryGetValue(m.Groups[3].Value, out string key)) continue;
                float said = float.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) * (m.Groups[1].Value == "-" ? -1f : 1f);
                bool there = effects.ContainsKey(key) && effects[key].VariantType is Variant.Type.Float or Variant.Type.Int;
                if (!there || Mathf.Abs(effects[key].AsSingle() - said) > 0.01f)
                    Bad(file, $"'{Sv.S(d, "label")}': the hint says {m.Value} but the choice gives {(there ? effects[key].AsSingle().ToString("0.##", CultureInfo.InvariantCulture) : "no")} {key}");
            }
        }
        foreach (var (_, x) in d) Hinted(file, x);
    }
}
