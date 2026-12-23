using System.Collections.Generic;
using System.Linq;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>The part of the proof-read that covers the cargo lift: the repair can always be finished, and no card is left without a way out while it is broken.</summary>
public static partial class DataCheck
{
    static void Lift(List<(string file, Dict root)> roots)
    {
        var (file, lift) = roots.FirstOrDefault(r => r.file.EndsWith("/lift.json"));
        if (lift == null) { _bad.Add("lore: lift.json is missing"); return; }
        Keys(file, "lift", lift, new[] { "_readme", "blocked", "notice", "waiting", "jobs", "running", "fixed", "reward" }, System.Array.Empty<string>());
        var jobs = DataFile.Objects(lift, "jobs");
        if (jobs.Count < 2) Bad(file, "the repair needs at least two jobs");
        foreach (var j in jobs)
        {
            string id = "lift job " + Sv.S(j, "id");
            Keys(file, id, j, new[] { "id", "title", "text", "work", "done", "voices", "ways" }, System.Array.Empty<string>());
            var ways = DataFile.Objects(j, "ways");
            if (ways.Count is < 1 or > 3) Bad(file, $"{id}: one to three ways of doing it");
            foreach (var w in ways)
            {
                string name = $"{id}/{Sv.S(w, "label")}";
                Keys(file, name, w, new[] { "label", "hint", "watches", "text", "effects" }, new[] { "needs" });
                if (Sv.I(w, "watches") is < 1 or > 3) Bad(file, $"{name}: 1 to 3 watches");
                foreach (string store in Prices.Where(p => Sv.F(Sv.D(w, "effects"), p) < 0f))
                    if (!DataFile.Strings(w, "needs").Contains($"{store}>={-Sv.F(Sv.D(w, "effects"), store):0}")) Bad(file, $"{name}: takes {store} without asking for it in \"needs\"");
            }
            if (ways.Count > 0 && ways[^1].ContainsKey("needs")) Bad(file, $"{id}: the last way must need nothing, or a poor crew is stuck inside for ever");
            foreach (var v in RoadVoice.List(j)) if (!Crew.Contains(v.Who) || v.Favours < 0 || v.Favours >= ways.Count) Bad(file, $"{id}: a voice is for a way that is not there");
        }

        // while it is broken every card must still leave something to press, and what waits for it must be something that is scheduled
        foreach (string list in new[] { "encounters", "halt_events", "missions" })
            foreach (var (from, e) in Lists[list])
                if (DataFile.Objects(e, "options") is { Count: > 0 } options && options.All(o => o.ContainsKey("requires") || Sv.B(o, "outside")) && !DataFile.Strings(e, "requires").Contains("lift_fixed"))
                    Bad(from, $"{Sv.S(e, "id")}: with the lift broken there is nothing left to choose");
        foreach (var (from, e) in Lists["events"].Where(e => e.entry.ContainsKey("waits") && Sv.S(e.entry, "when") != "watch")) Bad(from, $"{Sv.S(e, "id")}: only a \"watch\" event can wait");
    }
}
