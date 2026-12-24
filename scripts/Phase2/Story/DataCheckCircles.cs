using System.Collections.Generic;
using System.Linq;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>The part of the proof-read that covers the nine circles (v0.31): they are numbered without a gap, each gets quicker answers and harder
/// ground than the one above, and the account of the run and the people in it can always be written.</summary>
public static partial class DataCheck
{
    static void Circles(List<(string file, Dict root)> roots)
    {
        var road = RouteData.Missions.Where(m => !m.Repeat).ToList();
        if (!road.Select(m => m.Layer).Distinct().SequenceEqual(Enumerable.Range(1, 9))) _bad.Add("missions: the road down has to go through circles 1 to 9, in order");
        foreach (var (up, down) in road.Zip(road.Skip(1)))
        {
            if (down.Layer > up.Layer && down.Delay >= up.Delay) _bad.Add($"mission {down.Id}: ORTHO has to answer sooner than in the circle above");
            if (down.Wear < up.Wear) _bad.Add($"mission {down.Id}: the ground is easier than in the circle above");
        }
        foreach (var m in road.Where(m => m.Circle == "")) _bad.Add($"mission {m.Id}: needs `circle`, what it is about");

        var (book, root) = roots.FirstOrDefault(r => r.file.EndsWith("/account.json"));
        if (root == null) { _bad.Add("story: account.json is missing"); return; }
        var account = Sv.D(root, "account");
        foreach (string k in new[] { "title", "source", "intro", "claim", "note", "walked", "people", "crew" }) if (Sv.S(account, k) == "") Bad(book, $"account: \"{k}\" is missing");
        var lines = DataFile.Objects(account, "lines");
        if (!lines.Select(l => Sv.I(l, "circle")).SequenceEqual(Enumerable.Range(1, 9))) Bad(book, "account: one entry for each circle, 1 to 9");
        foreach (var l in lines)
        {
            string id = "circle " + Sv.I(l, "circle");
            Keys(book, id, l, new[] { "circle", "mission", "says" }, new[] { "also" });
            if (RouteData.Mission(Sv.S(l, "mission"))?.Layer != Sv.I(l, "circle")) Bad(book, $"{id}: its mission is not in that circle");
            var says = DataFile.Objects(l, "says");
            if (says.Count == 0 || DataFile.Strings(says[^1], "requires").Length > 0) Bad(book, $"{id}: the last line has to be open");
            if (says.Concat(DataFile.Objects(l, "also")).Any(v => Sv.S(v, "text").Length < 20)) Bad(book, $"{id}: a line with nothing in it");
        }

        var seen = new HashSet<string>();
        foreach (var (file, d) in Lists["survivors"])
        {
            string id = Sv.S(d, "id");
            if (!seen.Add(id)) Bad(file, $"{id}: written twice");
            if (Sv.I(d, "circle") is < 1 or > 9) Bad(file, $"{id}: circle is 1 to 9");
            foreach (string state in Sv.D(d, "says").Keys.Select(k => k.AsString()).Where(k => !Survivors.States.Contains(k))) Bad(file, $"{id}: no state '{state}'");
        }
        foreach (var p in Survivors.All)
        {
            if (p.Cases.Values.All(c => c.Count == 0)) _bad.Add($"survivor {p.Id}: can never be met");
            foreach (var (state, cases) in p.Cases)
            {
                if (cases.Count > 0 != (Sv.S(p.Says, state) != "")) _bad.Add($"survivor {p.Id}: '{state}' needs both cases and a line, or neither");
                foreach (string t in cases.SelectMany(c => c)) if (t.StartsWith("survivor:") || Conditions.Problem(t, Flags) is not null) _bad.Add($"survivor {p.Id}: {state} asks for \"{t}\", which nothing sets");
            }
        }
    }
}
