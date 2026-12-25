using System.Collections.Generic;
using System.Linq;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>The part of the proof-read that covers taking A.E.G.I.S. out (v0.32): eight drawers in order, a way to stop at each of them, a vote for everybody
/// who can be aboard, and something written for a silent hull everywhere the terminal would have spoken.</summary>
public static partial class DataCheck
{
    static readonly string[] DarkLines =
    {
        "tally_out", "tally_even", "tally_stay", "with_them", "against_them", "over", "nobody_to_ask", "page_title", "page_aegis_clean", "page_aegis_scarred",
        "page_aegis_torn", "page_note", "log_source", "view_title", "view_drawer", "view_hint", "view_continue", "plate", "plate_sub", "log_empty", "log_notes",
        "log_none", "hud_link", "hud_hand", "hud_drift", "claim", "station", "station_hint",
    };
    /// <summary>Lines of the film that everybody would think of. None of them, or anything close, may be printed here.</summary>
    static readonly string[] NotOurs = { "afraid i can't", "my mind is going", "i can feel it", "daisy", "dave", "hal 9000", "crewmember" };

    static void Dark(List<(string file, Dict root)> roots)
    {
        var (file, root) = roots.FirstOrDefault(r => r.root.ContainsKey("shutdown") && r.file.StartsWith(Lore.Dir));
        if (root == null) { _bad.Add("lore: shutdown.json is missing"); return; }
        var words = Sv.D(root, "shutdown");
        foreach (string line in DarkLines.Where(l => Sv.S(words, l).Length == 0)) Bad(file, $"shutdown: the line \"{line}\" is missing");
        if (DataFile.Strings(words, "lamps").Length != Shutdown.Drawers) Bad(file, "shutdown: one lamp for each of the eight drawers");
        foreach (string who in Crew.Where(c => c != CrewRoster.Commander().Id))
            foreach (string way in new[] { "out", "stay" })
                if (Sv.S(Sv.D(Sv.D(words, "ballot"), who), way).Length < 20) Bad(file, $"ballot: {who} has nothing to say for '{way}'");

        var drawers = Lists["events"].Where(e => e.entry.ContainsKey("drawer")).OrderBy(e => Sv.I(e.entry, "drawer")).ToList();
        if (!drawers.Select(d => Sv.I(d.entry, "drawer")).SequenceEqual(Enumerable.Range(1, Shutdown.Drawers))) _bad.Add("events: there have to be exactly eight drawers, 1 to 8");
        foreach (var (f, d) in drawers)
        {
            int n = Sv.I(d, "drawer");
            var steps = DataFile.Objects(d, "options").Select(o => (step: Sv.S(Sv.D(o, "effects"), "shutdown"), next: Sv.S(o, "next"))).ToList();
            if (steps.Any(s => s.step == "")) Bad(f, $"drawer {n}: every option has to say what it does to the shutdown");
            if (steps[^1] is not { step: "halt", next: "" }) Bad(f, $"drawer {n}: the last option is always to stop");
            if (steps.Any(s => s.step is "pull" or "scar" && s.next != $"drawer_{n + 1}")) Bad(f, $"drawer {n}: a drawer that comes out leads to the next one");
            if (steps.Any(s => s.step is "tear" or "finish" && s.next != "dark_quiet")) Bad(f, $"drawer {n}: the end leads to dark_quiet");
            if (n < Shutdown.Drawers ? steps.All(s => s.step != "pull") : steps.All(s => s.step != "finish")) Bad(f, $"drawer {n}: no clean way on");
            string all = (Sv.S(d, "text") + string.Join(" ", DataFile.Objects(d, "options").Select(o => Sv.S(o, "text")))).ToLowerInvariant();
            foreach (string line in NotOurs.Where(all.Contains)) Bad(f, $"drawer {n}: \"{line}\" belongs to a film");
        }
        // a hull without a terminal still has to be told where the road goes, and meets something of her own in every circle left
        foreach (var (f, m) in Lists["missions"].Where(m => Sv.I(m.entry, "layer") >= 6 || Sv.B(m.entry, "repeat")))
        {
            if (DataFile.Strings(m, "dispatch_dark").Length < 2) Bad(f, $"{Sv.S(m, "id")}: \"dispatch_dark\" is missing");
            foreach (string l in DataFile.Strings(m, "dispatch_dark").Where(l => Silence.Speaks(l) || Silence.Printed(l))) Bad(f, $"{Sv.S(m, "id")}: dispatch_dark is written by the crew, not by the terminal: \"{l}\"");
            if (Sv.B(m, "repeat")) continue;
            if (!Lists["encounters"].Any(e => DataFile.Strings(e.entry, "requires").Contains(TankSim.DarkFlag) && DataFile.Strings(e.entry, "missions").Contains(Sv.S(m, "id"))))
                Bad(f, $"{Sv.S(m, "id")}: nothing is met there by a silent hull");
        }
    }
}
