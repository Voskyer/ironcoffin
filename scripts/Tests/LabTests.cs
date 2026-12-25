using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;
using IronCoffin.UI;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>The science section (v0.31). Smoke part `lab`, no scene: sums, taint, who signs, the menu and its drift, the signs and what they are worth, every
/// new card, and what a save keeps. Smoke part `labrun` is in LabSceneTests.</summary>
public static class LabTests
{
    static TankSim At(string mission = "bone_yard", int seed = 4100)
    {
        var r = new StoryRig(seed);
        r.Morning(_ => OrderReply.Defy);
        var s = r.Sim;
        s.March.RunSeed = seed;
        s.March.Done.AddRange(RouteData.Missions.TakeWhile(m => m.Id != mission).Where(m => !m.Repeat).Select(m => m.Id));
        s.Events.Clear();
        s.GiveMission(mission);
        s.Rations = s.Water = 60f; s.Pucks = 20f; s.Coolant = 60f; s.Shells = 8f; s.SpareParts = s.Fuel = 5f;
        s.StaffCount = _ => 0;
        s.Lift.Mend();
        return s;
    }

    /// <summary>Somebody at the bench until it is finished.</summary>
    static Batch Work(TankSim s, string species, bool fast, string hand = "rook")
    {
        foreach (var c in s.Living) c.AssignedStation = c.Id == hand ? Lab.Bench : null;
        s.StaffCount = id => id == Lab.Bench ? 1 : 0;
        s.Lab.Store(species);
        s.Lab.Start(s.Lab.Freezer.Count - 1, fast);
        for (int i = 0; i < 6 && s.Lab.OnHold == null; i++) s.Lab.Watch();
        return s.Lab.OnHold;
    }

    public static void Run()
    {
        Sums();
        WhoSigns();
        Hopper();
        Signs();
        Door();
        Cards();
        Drawing();
        Kept();
    }

    static void Sums()
    {
        var bad = new List<string>();
        foreach (var k in LabData.AllSpecies)
        {
            var slow = Work(At(), k.Id, false);
            var s = At();
            var fast = Work(s, k.Id, true);
            foreach (var b in new[] { slow, fast })
            {
                if (Mathf.Abs(b.Pucks * Lab.PuckMass + b.Waste + b.Missing - b.In) > 0.001f || b.Waste < 0f || b.Pucks < 1f) bad.Add($"{k.Id}: {b.In} is not {b.Pucks * Lab.PuckMass} + {b.Waste} + {b.Missing}");
                var (input, output, waste, missing) = s.Lab.Balance(b);
                if (Mathf.Abs(output + waste + missing - input) > 0.001f) bad.Add(k.Id + ": the sheet does not add up");
            }
            if (slow.Pucks >= fast.Pucks && k.Mass > 4f || slow.Taint >= fast.Taint && k.Taint > 0f || slow.Worked != Lab.SlowWatches || fast.Worked != Lab.FastWatches) bad.Add($"{k.Id}: slow {slow.Pucks}/{slow.Taint}, fast {fast.Pucks}/{fast.Taint}");
        }
        Check("lab: what goes on the scale comes off it, and slow is cleaner while fast is more, for all of it that grows", bad.Count == 0 && LabData.AllSpecies.Count == 11, string.Join("; ", bad.Take(4)));

        var hull = At();
        bool scraped = hull.Lab.Scrape() && hull.Lab.Freezer.Single().id == "plate_moss" && !hull.Lab.Scrape();
        hull.Day += Lab.ScrapeEvery;
        bool again = hull.Lab.NoScrape == "";
        for (int i = 0; i < 9; i++) hull.Lab.Store("ash_lichen");
        Check("lab: moss comes from inside the hull every second day with no lift, and the freezer holds four", scraped && again && hull.Lab.Freezer.Count == Lab.Shelf && hull.Lab.NoScrape != "");

    }

    static void WhoSigns()
    {
        var s = At();
        var b = Work(s, "slag_crab", true);
        bool hidden = b.Missing > 0f && s.Lab.Balance(b).missing == 0f && s.Lab.Finding(b) == LabData.Line("rook_says");
        s.Lab.Test();
        bool shown = s.Lab.Balance(b).missing == b.Missing && s.Story.Has("lab_missing") && s.Lab.Finding(b) == b.Kind.Bad;
        Check("lab: Rook keeps some back and writes it down as waste, and a test finds it", hidden && shown, $"{hidden} {shown}");

        var w = At();
        w.Story.Flags.Add("lab_watched");
        bool honest = Work(w, "slag_crab", true).Missing == 0f;
        var other = At();
        bool okafor = Work(other, "slag_crab", true, "okafor").Missing == 0f;
        Check("lab: with Dr. Ashdown reading his scales, or anybody else at the bench, nothing goes missing", honest && okafor);

        int Alone(bool watched) => Enumerable.Range(0, 24).Count(i =>
        {
            var t = At(seed: 4200 + i);
            if (watched) t.Story.Flags.Add("lab_watched");
            Work(t, "tar_grub", true);
            float had = t.Pucks;
            t.Lab.Night();
            return t.Story.Has("lab_signed_alone") && t.Lab.OnHold == null && t.Pucks > had;
        });
        int free = Alone(false), kept = Alone(true);
        Check("lab: left alone he sometimes signs for a batch at night; watched he never does", free is > 3 and < 20 && kept == 0, $"{free} of 24 against {kept}");

        var fed = At();
        fed.Rations = fed.Water = 20f;
        fed.Lab.Night();
        bool both = fed.Rations == 22f && fed.Water == 22f;
        fed.Story.Flags.Add("rook_confined");
        fed.Lab.Night();
        Check("lab: the science section feeds itself, and a Rook locked out of the bench eats from the stores (lock 45)", both && fed.Rations == 23f && !fed.Lab.RookAboard);
    }

    static void Hopper()
    {
        var s = At();
        s.Pucks = 40f; s.Water = 80f;
        foreach (var c in s.Living) c.Stress = 50f;
        s.Galley.Order("roast"); s.Galley.Order("tea");
        var before = s.Living.ToDictionary(c => c.Id, c => c.Stress);
        s.Galley.Night();
        float fan = before["ashdown"] - s.Living.First(c => c.Id == "ashdown").Stress, rest = before["novak"] - s.Living.First(c => c.Id == "novak").Stress;
        float mid = s.Living.First(c => c.Id == "novak").Stress;
        s.Galley.Night();
        float second = mid - s.Living.First(c => c.Id == "novak").Stress;
        Check("galley: a dish and a drink lift people, twice as much whoever loves them, and less the second night", rest > 0f && Mathf.IsEqualApprox(fan, rest * 2f) && second < rest && s.Pucks == 36f, $"{fan} {rest} {second} {s.Pucks}");

        var plain = At();
        plain.Pucks = 20f; plain.Water = 40f;
        double dice = plain.Roll();
        var twin = At();
        twin.Pucks = 20f; twin.Water = 40f; twin.Roll();
        plain.Galley.Night();
        Check("galley: plain pucks out of a clean machine cost nothing and roll no dice", plain.Pucks == 20f && plain.Water == 40f && plain.Roll() == twin.Roll());

        var g = At();
        g.Pucks = 10f; g.Coolant = 30f;
        g.Galley.Take(10f, 60f);
        bool mixed = Mathf.IsEqualApprox(g.Galley.Taint, 30f) && g.Pucks == 20f && g.Story.Has("puck_foreign");
        g.Galley.Night();
        bool drifts = g.Story.Has("puck_drift");
        bool clean = g.Galley.Flush() && g.Galley.Taint == 0f && g.Pucks == 15f && g.Coolant == 25f && !g.Story.Has("puck_drift");
        Check("galley: foreign stock mixes into the hopper, shows in the taste, and can be boiled out", mixed && drifts && clean, $"{mixed} {drifts} {clean}");

        var deep = new[] { "relay_mast", "bone_yard", "zero_point" }.Select(m => At(m).Galley.Drift).ToList();
        Check("galley: high up a clean machine stays clean, at the bottom it drifts by itself", deep[0] == 0f && deep[1] == 0f && deep[2] > 0f && deep[2] < Galley.Odd, string.Join(" ", deep));

        var c1 = At("zero_point");
        c1.Pucks = 30f; c1.Galley.Taste(80f);
        for (int i = 0; i < 5; i++) c1.Galley.Night();
        bool hooked = c1.Story.Has("puck_craving") && c1.Galley.Craver != "" && c1.Pucks < 30f;
        c1.Galley.Taste(-100f);
        c1.Galley.Night();
        Check("galley: far enough gone somebody craves the wrong taste, and lets go of it when it is gone", hooked && c1.Galley.Craver == "" && !c1.Story.Has("puck_craving"));
    }

    static TankSim Caged(string id, string truth, int seed)
    {
        var who = LabData.Person(id);
        var s = At(who.Mission, seed);
        Vetting.Force = truth;
        s.Vetting.Meet(who).Options[0].Apply();
        return s;
    }

    static void Signs()
    {
        var keep = Vetting.Force;
        var share = new Dictionary<string, float[]>();
        foreach (var (id, truth) in new[] { ("bram", "sane"), ("bram", "fractured"), ("wren", "saboteur"), ("lind", "liability") })
        {
            var red = new float[3]; int bad = 0;
            for (int i = 0; i < 160; i++)
            {
                var s = Caged(id, truth, 5000 + i * 7);
                s.StaffCount = _ => 1;
                foreach (var p in System.Enum.GetValues<Probe>())
                {
                    s.Vetting.Begin(p); s.Vetting.Watch();
                    if (s.Vetting.Read(id, p) is not { } g) { bad++; continue; }
                    if (g == Sign.Red) red[(int)p] += 1f / 160f;
                }
            }
            if (bad > 0) red[0] = -1f;
            share[truth] = red;
        }
        Vetting.Force = keep;
        // every kind of person shows red now and then on every test, nobody always does, and the dangerous ones do so more often
        bool never = share.Values.All(r => r.All(x => x is > 0.01f and < 0.6f));
        bool leans = share.Where(k => k.Key != "sane").All(k => k.Value.Sum() > share["sane"].Sum() * 1.8f);
        Check("vetting: every sign can be wrong both ways, and three together lean the right way", never && leans, string.Join("  ", share.Select(k => $"{k.Key} {string.Join("/", k.Value.Select(x => $"{x:0.00}"))}")));

        var a = Caged("wren", null, 77); Vetting.Force = keep;
        var b = Caged("wren", null, 77); Vetting.Force = keep;
        a.Vetting.Begin(Probe.Notes); b.Vetting.Begin(Probe.Notes);
        var truths = Enumerable.Range(0, 60).Select(i => Caged("wren", null, 900 + i * 13).Vetting.Truth("wren")).ToList();
        Vetting.Force = keep;
        Check("vetting: who somebody is and what a test says are fixed with the run and differ between runs", a.Vetting.Truth("wren") == b.Vetting.Truth("wren") && a.Vetting.Read("wren", Probe.Notes) == b.Vetting.Read("wren", Probe.Notes) && truths.Distinct().Count() == 2);
    }

    static void Door()
    {
        var keep = Vetting.Force;
        var bad = new List<string>();
        foreach (var r in LabData.Recruits)
        foreach (string truth in r.Truths.Distinct())
        foreach (string how in new[] { "clear", "doubt", "away" })
        {
            var s = Caged(r.Id, truth, 6100);
            if (s.Vetting.Waiting != r || s.Vetting.Plates != 1f) { bad.Add(r.Id + " is not in the cage"); continue; }
            s.Vetting.Begin(Probe.Notes);
            s.Vetting.Decide(how);
            bool aboard = how != "away";
            if (!s.Story.Has("vetted_" + r.Id) || !s.Story.Has(how switch { "clear" => "cleared_", "doubt" => "doubted_", _ => "turned_" } + r.Id) || s.Story.Has($"recruit_{r.Id}_aboard") != aboard || s.Vetting.Plates != (aboard ? 1f : 0f)) bad.Add($"{r.Id} {how}: flags or plates");
            for (int i = 0; i < 4; i++) { s.Day++; s.Vetting.Night(); }
            string card = $"rec_{r.Id}_{truth}";
            if (s.Story.Due.Any(d => d.id == card) != aboard || s.Story.Due.Any(d => d.id.StartsWith("rec_") && d.id != card)) bad.Add($"{r.Id} {how}: {string.Join(",", s.Story.Due.Select(d => d.id))}");
            if (!aboard) continue;
            // the price of a miss, and what never leaving them alone is worth
            var e = StoryData.Event(card);
            var options = StoryData.Card(s, e).Options;
            for (int pick = 0; pick < options.Count; pick++)
                if (options[pick].Enabled != (!e.Options[pick].Requires.Any(q => q.StartsWith("doubted_")) || how == "doubt")) bad.Add($"{card}/{pick} is {(options[pick].Enabled ? "open" : "shut")} after {how}");
            if (truth is Vetting.Fractured or Vetting.Liability or Vetting.Saboteur && e.Options.All(o => o.Requires.Length == 0)) bad.Add(card + ": caution is worth nothing");
        }
        Vetting.Force = keep;
        Check("vetting: six people, every way to decide: the flags, the plate, and the right card three nights later", bad.Count == 0, string.Join("; ", bad.Take(5)));

        var q = At("bone_yard");
        var first = q.Vetting.Morning();
        first?.Options[2].Apply();
        var next = q.Vetting.Morning();
        q.Day += 2;
        var later = q.Vetting.Morning();
        Check("vetting: one at a time and never two mornings running", first != null && next == null && later != null && later.Title != first.Title);
        var broken = At("bone_yard");
        broken.Lift.Restore(new Godot.Collections.Dictionary());
        Check("vetting: nobody comes to the door while the cargo lift is broken", !broken.Lift.Fixed && broken.Vetting.Morning() == null);
        var idle = Caged("bram", null, 6200);
        Vetting.Force = keep;
        idle.Day += 4; idle.Vetting.Night();
        Check("vetting: somebody left in the cage for four days asks to be let down again", idle.Vetting.Waiting == null && idle.Story.Has("recruit_bram_left"));
    }

    /// <summary>Every option of every new card says something, takes nobody's life, and the last way out needs nothing.</summary>
    static void Cards()
    {
        var bad = new List<string>();
        var ids = new[] { "events_lab", "events_recruits" }.SelectMany(f => DataFile.Objects(DataFile.Files(StoryData.AegisDir, new List<string>()).First(x => x.file.Contains(f)).root, "events")).Select(e => Sv.S(e, "id")).ToHashSet();
        var cards = StoryData.Events.Where(e => ids.Contains(e.Id)).ToList();
        foreach (var e in cards)
        {
            var poor = At();
            poor.Rations = poor.Water = poor.Shells = poor.Medkits = poor.SpareParts = poor.Fuel = poor.Ammo = poor.Pucks = poor.Coolant = 0f;
            if (!StoryData.Card(poor, e).Options.Any(o => o.Enabled)) bad.Add($"{e.Id}: nothing to press with empty stores");
            for (int pick = 0; pick < e.Options.Count; pick++)
            {
                var s = At();
                foreach (string need in e.Options[pick].Requires) s.Story.Flags.Add(need);
                var o = StoryData.Card(s, e).Options[pick];
                string said = o.Enabled ? o.Apply() : "";
                if (said.Length < 40 || said.Contains('{') || s.Living.Count() != 11) bad.Add($"{e.Id}/{pick}: \"{said}\"");
            }
        }
        Check("lab: every option of all the new cards can be chosen, says something and costs nobody their life", bad.Count == 0 && cards.Count >= 35, $"{cards.Count} cards. {string.Join("; ", bad.Take(4))}");

        // the doctor's warning can be heeded, put off or overruled, and each leaves its own mark
        var marks = Enumerable.Range(0, 3).Select(pick => { var s = At(); StoryData.Card(s, StoryData.Event("ash_warns")).Options[pick].Apply(); return (s.Story.Has("lab_watched"), s.Story.Has("lab_ignored"), s.Story.Due.Any(d => d.id == "ash_warns_again")); }).ToList();
        Check("lab: Dr. Ashdown can be heeded, put off or overruled", marks[0] == (true, false, false) && marks[1] == (false, false, true) && marks[2] == (false, true, false));
    }

    static void Drawing()
    {
        var mine = FloorLog.All.Where(e => e.Id is "fp_lab" or "fp_freezer" or "fp_scan" or "fp_sim").ToList();
        var s = At("relay_mast");
        s.Story.Flags.RemoveWhere(f => f.StartsWith("lab_") || f.StartsWith("recruit_"));
        bool hidden = mine.Count == 4 && mine.All(e => FloorLog.State(s, e) != PlanState.True && !FloorLog.Text(s, e).Contains(e.Label));
        s.Story.Flags.UnionWith(new[] { "lab_sample", "recruit_seen" });
        Check("lab: bench, freezer, rig and pods are filed as something else on the hull's drawing until they are used, and nothing was built on", hidden && mine.All(e => FloorLog.State(s, e) == PlanState.True && e.Deck is 1 or 2));

        // the two v0.31 branches joined: the six who come to the lift are among the people met on Hel, and the account counts whoever is really aboard
        var met = Survivors.All.Where(p => LabData.Person(p.Id) != null).ToList();
        string Fate(string id) => Survivors.State(s, met.First(p => p.Id == id));
        bool unmet = met.Count == 6 && met.All(p => Survivors.State(s, p) == Survivors.Unmet);
        s.Story.Flags.UnionWith(new[] { "recruit_bram_met", "recruit_wren_met", "recruit_wren_aboard", "recruit_dray_met", "recruit_dray_aboard", "recruit_dray_left", "recruit_lind_met", "recruit_lind_aboard", "recruit_lind_betrayed" });
        string fates = $"{Fate("bram")} {Fate("wren")} {Fate("dray")} {Fate("lind")} {Fate("acker")}", book = Account.Text(s);
        Check("lab: the six who come to the lift are in the account with everybody else met on Hel, and it counts the people who are really aboard",
            unmet && fates == "met aboard left lost unmet" && book.Contains("Tobias Wren") && !book.Contains("Juno Acker") && book.Contains($"of {s.Humans.Count}.") && !book.Contains('%'), fates);
    }

    static void Kept()
    {
        var keep = Vetting.Force;
        var s = Caged("bram", "fractured", 6300);
        s.StaffCount = _ => 1;
        s.Vetting.Begin(Probe.Scan); s.Vetting.Watch(); s.Vetting.Begin(Probe.Stress);
        Work(s, "marsh_bulb", true);
        s.Lab.Store("tar_grub", 3.5f); s.Lab.Scrape();
        s.Galley.Order("curry"); s.Galley.Order("beer"); s.Galley.Taste(48f);
        s.Pucks = 20f; s.Galley.Night();
        var d = s.Lab.Capture();
        var t = At("bone_yard", 6300);
        t.Lab.Restore(Json.ParseString(Json.Stringify(d)).AsGodotDictionary());
        bool same = Json.Stringify(t.Lab.Capture()) == Json.Stringify(Json.ParseString(Json.Stringify(d))) || Json.Stringify(t.Lab.Capture()) == Json.Stringify(d);
        t.Lab.Restore(new Godot.Collections.Dictionary());
        bool blank = t.Lab.Freezer.Count == 0 && t.Lab.OnHold == null && t.Vetting.Waiting == null && t.Galley.Food == Galley.Plain && t.Galley.Taint == 0f;
        Vetting.Force = keep;
        // a run saved before there was a science section: nobody of it is aboard, and nobody of it was left behind either
        var state = GameState.NewRun();
        foreach (var c in state.Crew) c.Status = CrewStatus.Boarded;
        var old = SaveGame.CaptureRun(state);
        old["crew"] = new Godot.Collections.Array(old["crew"].AsGodotArray().Where(v => Sv.S(v.AsGodotDictionary(), "id") is not ("ashdown" or "rook")));
        var then = SaveGame.RestoreRun(new Godot.Collections.Dictionary { ["run"] = old });
        Check("lab: a run from before v0.31 goes on with the nine it had, and the two scientists are not taken for abandoned", then.Survivors.Count() == state.Survivors.Count() - 2 && !then.Abandoned.Any());
        Check("lab: freezer, bench, shelf, menu, taste and the person in the cage all survive a save, and an older save simply has none", same && blank, same ? "" : Json.Stringify(t.Lab.Capture()));
    }
}
