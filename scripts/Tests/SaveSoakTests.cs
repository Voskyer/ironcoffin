using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;
using IronCoffin.Tests.Soak;

namespace IronCoffin.Tests;

/// <summary>Smoke part `saves`: a run is played by the soak pilot until the hull is as full as it gets (uniforms on, Pell and Strand out of 3-C,
/// the cargo lift running in 3-D, the Small Mercy's people on Deck 2), saved, loaded and saved again. The two files must be the same, once for
/// each Hale. Then the loaded run is played on for three days.</summary>
public static class SaveSoakTests
{
    static void Check(string name, bool ok, string detail = "") => SmokeTests.Check(name, ok, detail);

    public static void Run(Main main)
    {
        string kind = Hideout.Force;
        int? dice = TankSim.FixedSeed;
        bool mended = CargoLift.StartsMended;
        Hideout.Force = "people";
        try
        {
            // an even seed is male Hale, an odd one female; both are a careful player who takes everybody in
            foreach (int seed in new[] { 12, 13 }) One(main, seed);
        }
        finally { Hideout.Force = kind; TankSim.FixedSeed = dice; CargoLift.StartsMended = mended; }
    }

    static bool Full(TankSim s) =>
        s.Day >= 3 && s.Lift.Fixed && Rooms.Open(s, CargoLift.Door) && Rooms.Open(s, Hideout.Door) && s.Story.Has("stow_here") && s.Passengers.Any();

    static void One(Main main, int seed)
    {
        bool female = seed % 2 == 1;
        string who = female ? "female Hale" : "male Hale";
        var pilot = SoakRun.Begin(main, seed, Tier.Expert, Stance.Mixed);
        pilot.Until = p => Full(p.Tank.Sim);
        pilot.Fly(40, 9);
        var t = main.Tank;
        var s = t.Sim;
        Check($"saves ({who}): the pilot gets a full house by day {s.Day}", Full(s) && t.Cycle.CanSave,
            $"day {s.Day} lift {s.Lift.Fixed} 3-C {Rooms.Open(s, Hideout.Door)} taken in {s.Story.Has("stow_here")} guests {s.Passengers.Count()} {pilot.Log.Why}");
        if (!Full(s) || !t.Cycle.CanSave) return;

        // the science section in the middle of its work: a batch on the bench, a sample in the freezer, a menu, a taste, somebody in the cage half looked at
        s.Lab.Store("marsh_bulb"); s.Lab.Store("tar_grub"); s.Lab.Start(0, false);
        s.Galley.Order("curry"); s.Galley.Order("tea"); s.Galley.Taste(37f);
        if (s.Vetting.Waiting == null) s.Vetting.Meet(LabData.Person("dray")).Options[0].Apply();
        s.Vetting.Begin(Probe.Notes); s.Vetting.Begin(Probe.Scan);
        string lab = Json.Stringify(s.Lab.Capture());
        // and the surgeon's wire is up (v0.33): kept, his brace in Reyes's shoulder, a bed being made
        s.Story.Flags.UnionWith(new[] { "ward_met", "ward_kept", "ward_done", "ward_brace" });
        s.Story.Schedule("ward_new_bed", s.Day + 1);
        Check($"saves ({who}): written", SaveGame.Write(t), SaveGame.LastError);
        string first = Text();
        var disk = SaveGame.Read();
        var run = Sv.D(disk, "run");
        Check($"saves ({who}): the file says which Hale", (Sv.S(run, "hale") == "F") == female, Sv.S(run, "hale"));
        string guests = string.Join(",", s.Passengers.OrderBy(x => x));
        string spirits = string.Join(",", s.Passengers.OrderBy(x => x).Select(x => $"{s.SpiritOf(x):0.##}"));
        string looks = string.Join(",", t.Crew.Where(c => c.IsHuman).Select(c => c.Look));
        string doors = string.Join(",", TankLayout.Doors.Where(d => Rooms.Open(s, d.id)).Select(d => d.id));
        (int stage, float worked, bool fixedNow) lift = (s.Lift.Stage, s.Lift.Worked, s.Lift.Fixed);

        Check($"saves ({who}): CONTINUE loads it", main.ContinueRun() && main.Tank != t, SaveGame.LastError);
        var t2 = main.Tank;
        var s2 = t2.Sim;
        Check($"saves ({who}): the same Hale comes back", App.FemaleHale == female && (main.State.Commander.Body == Wardrobe.FemaleHale) == female && main.State.Commander.Name.Contains("Hale"));
        Check($"saves ({who}): everybody is still in uniform", t2.Crew.Where(c => c.IsHuman && !c.IsDead).All(c => c.Uniform) && string.Join(",", t2.Crew.Where(c => c.IsHuman).Select(c => c.Look)) == looks, looks);
        Check($"saves ({who}): Pell and Strand are still aboard and 3-C still open", Rooms.Open(s2, Hideout.Door) && s2.Story.Has("stow_here") && Hideout.Kind(s2) == "people" && Hideout.Shown(s2).Any());
        Check($"saves ({who}): 3-D is open and the cargo lift still runs", Rooms.Open(s2, CargoLift.Door) && s2.Lift.Fixed && (s2.Lift.Stage, s2.Lift.Worked, s2.Lift.Fixed) == lift);
        Check($"saves ({who}): the same people off the Small Mercy are on Deck 2, in the same spirits",
            string.Join(",", s2.Passengers.OrderBy(x => x)) == guests && string.Join(",", s2.Passengers.OrderBy(x => x).Select(x => $"{s2.SpiritOf(x):0.##}")) == spirits
            && s2.GuestFood == s.GuestFood && s2.GuestWater == s.GuestWater, $"{guests} / {spirits}");
        Check($"saves ({who}): bench, freezer, menu, taste and the person in the cage are as they were", Json.Stringify(s2.Lab.Capture()) == lab && s2.Lab.OnBench != null && s2.Vetting.Waiting != null && s2.Vetting.Running == Probe.Scan, lab);
        Check($"saves ({who}): the arrangement with the surgeon stands, and what is still to come of it", Ward.End(s2) == WardEnd.Kept && s2.Story.Has("ward_brace") && s2.Story.Due.Any(d => d.id == "ward_new_bed"));
        Check($"saves ({who}): the same doors are open", string.Join(",", TankLayout.Doors.Where(d => Rooms.Open(s2, d.id)).Select(d => d.id)) == doors, doors);

        Check($"saves ({who}): saved again", SaveGame.Write(t2), SaveGame.LastError);
        string second = Text();
        // one line may differ: saving draws the next dice seed, so that a loaded run and the one that went on roll alike
        var apart = Apart(first, second);
        Check($"saves ({who}): a loaded run saves to the very same file, but for the next dice seed", first.Length > 20000 && apart.Count <= 1 && apart.All(l => l.StartsWith("\"seed\"")), string.Join("  ;  ", apart.Take(4)));

        // and it can be played on
        var on = new SoakPilot(t2, seed, Tier.Expert, Stance.Mixed);
        int day = s2.Day;
        on.Fly(day + 3, 9);
        Check($"saves ({who}): the loaded run plays on for three days", on.Log.End != "hung" && !on.Log.Count.ContainsKey("dead_card") && (s2.Day > day + 2 || on.Log.End is "lost" or "tours"), $"{on.Log.End} {on.Log.Why} day {s2.Day}");
    }

    /// <summary>The save file without the line that holds the time of day.</summary>
    static string Text()
    {
        using var f = FileAccess.Open(SaveGame.Path, FileAccess.ModeFlags.Read);
        return string.Join("\n", f.GetAsText().Split('\n').Where(l => !l.TrimStart().StartsWith("\"saved\"")));
    }

    static System.Collections.Generic.List<string> Apart(string a, string b)
    {
        var x = a.Split('\n');
        var y = b.Split('\n');
        if (x.Length != y.Length) return new() { $"{x.Length} lines and {y.Length} lines" };
        return Enumerable.Range(0, x.Length).Where(i => x[i] != y[i]).Select(i => $"{x[i].Trim()} | {y[i].Trim()}").ToList();
    }
}
