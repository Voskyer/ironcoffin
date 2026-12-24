using System.Collections.Generic;
using System.Linq;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>The part of the proof-read that covers the hacked log (v0.30): every circle below the first has a reel, a reel says what it
/// holds and what A.E.G.I.S. says about it, and nothing above the bottom says what ORTHO is (lock 28).</summary>
public static partial class DataCheck
{
    /// <summary>Words a reel above the ninth circle may not use: they would give the bottom away.</summary>
    static readonly string[] Bottom = { "Arden", "sending key", "one desk", "the Sump" };

    static void Hel(List<(string file, Dict root)> roots)
    {
        var (file, root) = roots.FirstOrDefault(r => r.file.EndsWith("/hacklog.json"));
        if (root == null) { _bad.Add("lore: hacklog.json is missing"); return; }
        var log = Sv.D(root, "hacklog");
        foreach (string line in new[] { "title", "source", "shut", "live", "sealed", "sealed_short", "deeper", "out_of_reach", "already", "pulled", "hint" })
            if (Sv.S(log, line).Length == 0) Bad(file, $"hacklog: the line \"{line}\" is missing");
        var reels = DataFile.Objects(log, "reels");
        var seen = new HashSet<string>();
        foreach (var r in reels)
        {
            string id = "reel " + Sv.S(r, "id");
            Keys(file, id, r, new[] { "id", "label", "depth", "text", "claim", "note" }, new[] { "requires", "effects" });
            if (!seen.Add(Sv.S(r, "id"))) Bad(file, $"{id}: written twice");
            int depth = Sv.I(r, "depth");
            if (depth is < 2 or > 9) Bad(file, $"{id}: depth is 2 to 9 (the drum is only opened below the tar)");
            if (Sv.S(r, "text").Length < 80) Bad(file, $"{id}: a reel that says nothing");
            foreach (string word in Bottom.Where(w => depth < 9 && (Sv.S(r, "text") + Sv.S(r, "note") + Sv.S(r, "claim")).Contains(w)))
                Bad(file, $"{id}: says \"{word}\" above Circle IX (lock 28)");
            foreach (string c in DataFile.Strings(r, "requires")) if (Conditions.Problem(c, Flags) is { } why) Bad(file, $"{id}: {why}");
        }
        for (int layer = 2; layer <= 9; layer++)
            if (reels.All(r => Sv.I(r, "depth") != layer)) Bad(file, $"hacklog: nothing to read at Circle {layer}");
    }
}
