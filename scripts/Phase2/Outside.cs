using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>What the country round the hull looks like: which landscape stands in the scope, and how high it stands on every bearing. The radar
/// draws its ground clutter from the same heights (data/scope/skylines.json, written by tools/make_scope.py), so ridge and echo always agree.</summary>
public static class Outside
{
    /// <summary>Degrees between two entries of a skyline.</summary>
    public const float Step = 3f;
    static Dictionary<string, float[]> _lines;
    static Dictionary<string, float[]> Lines => _lines ??= DataFile.Files(Periscope.Dir, new List<string>()).Select(f => f.root).Where(r => r.ContainsKey("skylines"))
        .SelectMany(r => Sv.D(r, "skylines")).ToDictionary(p => p.Key.AsString(), p => p.Value.AsGodotArray().Select(v => v.AsSingle()).ToArray());

    public static IEnumerable<string> All => Lines.Keys;
    public static bool Exists(string vista) => Lines.ContainsKey(vista) && Art.Exists("scope/" + vista);

    /// <summary>Where the hull is standing: a place with a picture of its own, else the ground under the road, else the last ground it crossed.</summary>
    public static string Of(TankSim s)
    {
        var m = s.March;
        foreach (string at in new[] { m.Vista, m.Walked > 0 ? m.Leg?.Ground ?? "" : "", m.Ground }) if (at != "" && Exists(at)) return at;
        var any = All.Where(v => v != "graveyard").OrderBy(v => v, System.StringComparer.Ordinal).ToList();
        return any.Count == 0 ? "" : any[March.Mix(m.RunSeed, "outside", m.Done.Count) % any.Count];
    }

    /// <summary>How high the ground stands on a bearing, 0 (open to the horizon) to 1.</summary>
    public static float Height(string vista, float bearing) => Lines.TryGetValue(vista, out var line) && line.Length > 0 ? line[Mathf.PosMod(Mathf.FloorToInt(bearing / Step), line.Length)] : 0f;
}
