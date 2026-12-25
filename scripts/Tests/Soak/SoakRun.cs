using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Tests.Soak;

/// <summary>How well the 90 seconds on the ship went, how good the hands on the keys are, and how much of the hull's extras get used.</summary>
public enum Tier { Novice, Typical, Expert }
/// <summary>How the morning order is answered.</summary>
public enum Stance { Mixed, Loyal, Defiant }

/// <summary>The campaign soak: many whole runs through the real scene, from boarding with the cargo lift broken to the standing orders, each
/// played by a pilot (SoakPilot) of some skill and some politics. Nothing is topped up on the way. One line of JSON per run goes to a file;
/// `tools/soak.sh` runs four of these side by side and `tools/soak_report.py` turns the lines into tables.
/// `godot --headless --path . -- --soak=0-107 --soak-out=/tmp/soak.jsonl [--soak-days=45] [--soak-tours=3]`
/// Since v0.35 run n is SoakCase.Of(n): 108 of them are one full block of crew size, Hale, terminal, skill and politics.</summary>
public static class SoakRun
{
    static string Arg(string key) => OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith(key + "="))?[(key.Length + 1)..];
    public static readonly bool Requested = Arg("--soak") != null;

    /// <summary>What was carried through the drop hatch, by how the scramble went: one, two or four armfuls of six slots.</summary>
    static readonly Dictionary<Tier, string[]> Hauls = new()
    {
        [Tier.Novice] = new[] { "ration", "water", "medstrip", "ammo", "coolant" },
        [Tier.Typical] = new[] { "shells", "coolant", "ration", "puckcrate", "water", "ration", "medstrip" },
        [Tier.Expert] = new[] { "shells", "coolant", "ration", "puckcrate", "water", "ration", "medstrip", "shells", "traumakit", "pucks", "battery", "water", "ammo" },
    };

    public static Tier TierOf(int seed) => (Tier)(seed % 3);
    public static Stance StanceOf(int seed) => (Stance)(seed / 3 % 3);

    static bool _flown;

    public static void Run(Main main)
    {
        // leaving at an ending goes to the menu, and the menu would start the whole soak over again (until v0.35 every run was played three times)
        if (_flown) return;
        _flown = true;
        var span = Arg("--soak").Split('-').Select(int.Parse).ToArray();
        int from = span[0], to = span.Length > 1 ? span[1] : span[0];
        int days = int.Parse(Arg("--soak-days") ?? "45"), tours = int.Parse(Arg("--soak-tours") ?? "3");
        string path = Arg("--soak-out") ?? "user://soak.jsonl";
        using var file = FileAccess.Open(path, FileAccess.ModeFlags.Write);
        for (int seed = from; seed <= to; seed++)
        {
            ulong began = Time.GetTicksMsec();
            var log = One(main, SoakCase.Of(seed), days, tours);
            file.StoreLine(Json.Stringify(log.ToDict()));
            file.Flush();
            GD.Print($"[SOAK] {log.Line()}  ({(Time.GetTicksMsec() - began) / 1000.0:0.0} s)");
        }
        SaveGame.Delete();
    }

    /// <summary>One run of the big soak.</summary>
    public static SoakLog One(Main main, SoakCase plan, int days, int tours)
    {
        int? dice = TankSim.FixedSeed;
        bool mended = CargoLift.StartsMended;
        CrewRoster.More = plan.Extras;
        try
        {
            var pilot = Begin(main, plan.Dice, plan.Tier, plan.Stance, plan.Female);
            pilot.Fly(plan, days, tours);
            return pilot.Log;
        }
        finally { TankSim.FixedSeed = dice; CargoLift.StartsMended = mended; CrewRoster.More = null; }
    }

    /// <summary>One whole run. Everything it changes for the purpose (dice, lift) is put back afterwards.</summary>
    public static SoakLog One(Main main, int seed, int days, int tours, Tier? tier = null, Stance? stance = null, Func<SoakPilot, bool> until = null)
    {
        int? dice = TankSim.FixedSeed;
        bool mended = CargoLift.StartsMended;
        try
        {
            var pilot = Begin(main, seed, tier ?? TierOf(seed), stance ?? StanceOf(seed));
            pilot.Until = until;
            pilot.Fly(days, tours);
            return pilot.Log;
        }
        finally { TankSim.FixedSeed = dice; CargoLift.StartsMended = mended; }
    }

    /// <summary>Boards a new run as it really starts (lift broken, dispatch played) and hands back whoever will play it.</summary>
    public static SoakPilot Begin(Main main, int seed, Tier skill, Stance stance, bool? female = null)
    {
        TankSim.FixedSeed = 50000 + seed;
        CargoLift.StartsMended = false;
        App.FemaleHale = female ?? seed % 2 == 1;
        main.StartScramble();
        var crew = main.State.Crew;
        foreach (var c in crew) c.Status = CrewStatus.Boarded;
        // a poor scramble leaves two people asleep on the ship
        if (skill == Tier.Novice) for (int k = 0; k < 2; k++) crew[(seed / 9 + k * 3) % crew.Count].Status = CrewStatus.Abandoned;
        foreach (string item in Hauls[skill]) main.State.Bank(Items.Get(item));
        main.PlayOpening = true;
        main.StartTank();
        main.PlayOpening = false;
        return new SoakPilot(main.Tank, seed, skill, stance);
    }

    /// <summary>Smoke part `soak`: three short runs, one per kind of player, must not jam anywhere.</summary>
    public static void Smoke(Main main)
    {
        foreach (int seed in new[] { 1, 5, 6 })
        {
            var log = One(main, seed, 16, 3);
            string who = $"soak: {log.Tier} / {log.Stance} run".ToLower();
            SmokeTests.Check($"{who} never hangs and never meets a card with no way out", log.End != "hung" && !log.Count.ContainsKey("dead_card"), log.Why);
            SmokeTests.Check($"{who} is never stuck for five days", log.Stalled < 5, log.StalledAt);
            SmokeTests.Check($"{who} opens 3-D and gets the cargo lift running from a broken start", log.End == "lost" || log.Reached.ContainsKey("door_3d") && log.Reached.ContainsKey("lift"), log.Line());
            SmokeTests.Check($"{who} finishes Mission 1 on day 1 and goes on to Mission 2", log.End == "lost" || log.Reached.GetValueOrDefault("mission_1") == 2 && log.Reached.ContainsKey("mission_2"), log.Line());
        }
        // and one with the hull full: twenty aboard, a stranger at the lift, parties on foot, half the trays kept and the terminal taken out
        var full = One(main, SoakCase.Of(Array.FindIndex(Enumerable.Range(0, SoakCase.Block).Select(SoakCase.Of).ToArray(), c => c is { Crew: 20, Tier: Tier.Expert, Shut: true, Loaf: Harvest.LeaveHalf })), 24, 3);
        SmokeTests.Check("soak: twenty aboard never hang, and never meet a card with no way out", full.End != "hung" && full.Stalled < 5 && !full.Count.ContainsKey("dead_card") && !full.Count.ContainsKey("trip_hung"), full.Line());
    }
}
