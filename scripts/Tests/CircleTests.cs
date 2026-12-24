using System.Collections.Generic;
using System.Linq;
using IronCoffin.Core;
using IronCoffin.Phase2;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>The nine circles (v0.31), smoke part `circles`: every card written for them every way, each old choice answered once and by the right
/// scene, what has become of everybody met on the way (`survivor:id=state`), and the account of the run. No scene: the simulation and its cards.</summary>
public static class CircleTests
{
    static TankSim At(string mission, params string[] flags) => DescentTests.At(mission, flags);
    static List<StoryEvent> Mine => StoryData.Events.Where(e => e.File.EndsWith("events_circles.json")).ToList();
    static bool Follows(string mission, string scene, params string[] flags)
    {
        var s = At(mission, flags);
        s.TargetCard().Options[^1].Apply();
        return s.Events.Any(e => e.Title == s.Fill(StoryData.Event(scene).Title));
    }

    public static void Run()
    {
        Map();
        Cards();
        Payoffs();
        People();
        TheAccount();
    }

    static void Map()
    {
        var road = RouteData.Missions.Where(m => !m.Repeat).ToList();
        string[] themes = { "LIMBO", "LIMBO", "ATTACHMENT", "GLUTTONY", "GREED", "WRATH", "HERESY", "VIOLENCE", "FRAUD", "TREACHERY" };
        Check("circles: nine of them, each about something of its own, from the shelf to the bottom", road.Select(m => m.Circle).SequenceEqual(themes), string.Join(" ", road.Select(m => m.Circle)));
        Check("circles: the standing orders have none", RouteData.Missions.Where(m => m.Repeat).All(m => m.Circle == ""));
        // a run saved in v0.30, where the Furnace Steps came straight after the Bone Yard
        var old = new March();
        old.Done.AddRange(new[] { "live_fire", "relay_mast", "blind_zone", "bone_yard" });
        string next = old.Following;
        old.Done.Add("furnace_steps");
        Check("circles: a run begun before there were nine goes on down and never back up", next == "salt_cistern" && old.Following == "forgers_row", $"{next}, {old.Following}");
    }

    static void Cards()
    {
        var bad = new List<string>();
        int tried = 0;
        foreach (var e in Mine)
            for (int pick = 0; pick < e.Options.Count; pick++)
            {
                var s = At("zero_point", e.Requires.Where(r => !r.StartsWith('!')).ToArray());
                s.Medkits = s.Tapes = 3f;
                var card = StoryData.Card(s, e);
                if (!card.Options[pick].Enabled) { bad.Add($"{e.Id}/{pick}: shut"); continue; }
                string said = card.Options[pick].Apply();
                tried++;
                if (said.Length < 30 || said.Contains('{')) bad.Add($"{e.Id}/{pick}: \"{said}\"");
                if (s.Living.Count() != s.Humans.Count || s.Hull <= 0f) bad.Add($"{e.Id}/{pick}: somebody is gone");
            }
        Check($"circles: every option of all {Mine.Count} scenes can be chosen and says something", bad.Count == 0 && Mine.Count >= 20 && tried >= 45, string.Join("; ", bad.Take(5)));
        bad.Clear();
        var met = RouteData.Encounters.Concat(RouteData.HaltEvents).Where(e => e.File.EndsWith("encounters_circles.json")).ToList();
        foreach (var e in met)
        {
            var dry = At(e.Missions[0]);
            dry.Rations = dry.Water = dry.Shells = dry.SpareParts = dry.Fuel = dry.Medkits = dry.Tapes = 0f;
            var ways = dry.EncounterCard(e).Options;
            if (!ways[^1].Enabled) bad.Add($"{e.Id}: no way on with nothing");
            for (int pick = 0; pick < ways.Count; pick++)
            {
                var s = At(e.Missions[0]);
                s.Medkits = s.Tapes = 3f;
                var o = s.EncounterCard(e).Options[pick];
                bool toGuns = e.Foe != "" && pick == 0; // the way to the gunnery station says nothing of its own
                if (!o.Enabled || o.Apply() is { } said && (!toGuns && said.Length < 30 || said.Contains('{')) || s.Living.Count() != s.Humans.Count || s.Hull <= 40f) bad.Add($"{e.Id}/{pick}");
            }
        }
        Check($"circles: all {met.Count} things met on the road and at halts, every way, and a way on with nothing aboard", bad.Count == 0 && met.Count >= 24, string.Join("; ", bad.Take(5)));
    }

    static void Payoffs()
    {
        string[] files = { "file_hit", "file_faked", "file_corrected", "file_refused" };
        string Only(params string[] flags) => string.Join(",", files.Where(f => Follows("forgers_row", f, flags)));
        Check("payoff, weapons test: the forged file has one page for a hit, one for the lie, one for the lie put right and one for a refusal, never two",
            Only("guns_proved") == "file_hit" && Only("faked_test") == "file_faked" && Only("faked_test", "test_corrected") == "file_corrected" && Only("refused_test") == "file_refused",
            $"{Only("guns_proved")} {Only("faked_test")} {Only("faked_test", "test_corrected")} {Only("refused_test")}");
        Check("payoff, mast: the shelf of voices speaks if its lamp was lit, and is dumb if the reels were burned",
            Follows("forgers_row", "shelf_speaks", "mast_awake") && !Follows("forgers_row", "shelf_speaks", "mast_awake", "reels_burned") && Follows("forgers_row", "shelf_dumb", "reels_burned") && !Follows("forgers_row", "shelf_speaks"));
        string[] ends = { "patience_end_with", "patience_end_carries", "patience_end_paper", "patience_end_killed", "patience_end_alone", "patience_end_prints" };
        var ways = new (string flag, string end)[] { ("patience_with_us", ends[0]), ("patience_carries", ends[1]), ("patience_paper", ends[2]), ("patience_killed", ends[3]), ("patience_spared", ends[4]) };
        var bad = ways.Where(w => ends.Count(e => Follows("zero_point", e, "open_net", w.flag)) != 1 || !Follows("zero_point", w.end, "open_net", w.flag)).Select(w => w.flag).ToList();
        if (!Follows("zero_point", ends[5]) || Follows("zero_point", ends[5], "kept_apart")) bad.Add("prints");
        Check("payoff, LONG PATIENCE: each way of leaving her at the relay hall is met once at the bottom", bad.Count == 0, string.Join(" ", bad));
        Check("payoff, Larder Three: what was done with Bet is answered two circles further down",
            Follows("salt_cistern", "bread_drop", "bet_reported") && Follows("salt_cistern", "halls_word", "bet_halls") && Follows("salt_cistern", "grey_again", "bet_rest") && !Follows("salt_cistern", "bread_drop", "bet_halls"));
        Check("payoff, Vass: the papers, the man and the pair of them each end their own way",
            Follows("zero_point", "vass_papers_end", "vass_papers") && Follows("zero_point", "vass_bare_end", "vass_bare") && Follows("zero_point", "vass_both_end", "vass_both") && !Follows("zero_point", "vass_bare_end", "vass_papers"));
        var last = At("zero_point", "open_net", "patience_with_us", "vass_both", "stow_here");
        last.TargetCard().Options[^1].Apply();
        var titles = last.Events.Select(e => e.Title).ToList();
        Check("payoff: whatever else is answered at the bottom, the last card comes last", titles.Count >= 4 && titles[^1] == last.Fill(StoryData.Event("zero_between").Title), string.Join(" / ", titles));
    }

    static void People()
    {
        var bad = new List<string>();
        foreach (var p in Survivors.All)
        {
            if (Survivors.State(At("bone_yard"), p) != Survivors.Unmet) bad.Add($"{p.Id}: met before anything happened");
            foreach (var (state, cases) in p.Cases)
                foreach (var c in cases)
                {
                    var s = At("bone_yard", c.Where(t => !t.StartsWith('!')).ToArray());
                    if (Survivors.State(s, p) != state || !Conditions.All(new[] { $"survivor:{p.Id}={state}" }, s) || !Conditions.All(new[] { $"!survivor:{p.Id}=unmet" }, s)) bad.Add($"{p.Id}: {string.Join("+", c)} is not {state}");
                }
        }
        Check($"survivors: all {Survivors.All.Count} people met on Hel, and each state they can be in, can be asked for by a card", bad.Count == 0 && Survivors.All.Count >= 15, string.Join("; ", bad.Take(5)));
        Check("survivors: a name or a state that is not there is caught by the proof-read", new[] { "survivor:nobody=met", "survivor:calder=asleep", "survivor:calder", "survivor:marrow=met" }.All(t => Conditions.Problem(t, new()) != null) && Conditions.Problem("survivor:calder=aboard", new()) == null);
    }

    static void TheAccount()
    {
        var s = At("zero_point", "faked_test", "bet_halls", "hour_kept", "hour_shared", "four_aboard");
        s.March.Done.Remove("salt_cistern");
        var lines = Account.Circles(s);
        s.March.Done.Add("salt_cistern");
        Check("account: a line for each circle walked and none for the others, and the rarest thing done there is the one that is told",
            lines.Count == 7 && lines[0].Contains("never fired") && lines[2].Contains("Larder Three") && lines.Any(l => l.Contains("both walls had tea")) && Account.Circles(s).Count == 8, string.Join(" / ", lines));
        s.TargetCard().Options[^1].Apply();
        s.Finale("walk_up");
        var pages = s.Story.Dossier.Where(r => r.Id == Account.Page).ToList();
        Check("account: filed at the end of the descent, with the people in it", pages.Count == 1 && pages[0].Text.Contains("Calder") && !pages[0].Text.Contains("Vass") && !pages[0].Text.Contains('{') && !pages[0].Text.Contains('%'), pages.Count.ToString());
        s.Day += 6;
        s.GiveMission(s.March.Following);
        s.TargetCard().Options[^1].Apply();
        pages = s.Story.Dossier.Where(r => r.Id == Account.Page).ToList();
        Check("account: she keeps walking, and the page is brought up to date in its place", pages.Count == 1 && pages[0].Text.Contains($"Day {s.Day}.") && pages[0].Text.Contains(": 1."), pages.Count + " " + s.March.Tour);
        var bare = At("zero_point");
        Check("account: it can be written for a run that did nothing in particular", Account.Circles(bare).All(l => l.Length > 25) && Account.Text(bare).Length > 300);
    }
}
