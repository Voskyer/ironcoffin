using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>Hel (v0.30), smoke part `hel`: the planet has its name from the first day, the tar at Grid 0 takes the hull from Circle I to
/// Circle II whatever is chosen, the service drum behind the terminal opens and seals, every new card every way, a threat ladder that changes
/// with the circle, and nothing harsher above the tar than there was. No scene: the simulation and its cards.</summary>
public static class HelTests
{
    static readonly string[] Road = { "long_table", "bone_yard", "salt_cistern", "wire_choir", "furnace_steps", "forgers_row", "zero_point" };
    static readonly string[] Files = { "res://data/missions/encounters_hel.json", "res://data/aegis/events_hel.json", "res://data/lore/hacklog.json", "res://data/scope/hel.json" };
    static TankSim At(string mission, params string[] flags) => DescentTests.At(mission, flags);

    public static void Run()
    {
        Canon();
        Maw();
        Log();
        Cards();
        Ladder();
    }

    static void Canon()
    {
        var hel = Lore.Pages.FirstOrDefault(p => p.Id == "hel");
        Check("hel: the codex names the planet on the first day, and the shelf as where a crew waits", hel != null && !Lore.Earned(hel) && hel.Text.Contains("ASH SHELF") && Lore.Open(new StoryRig(8200).Sim).Contains(hel));
        Check("hel: the menu ticker, the first dispatch and the cold open all say where the hull stands",
            Lore.Hull("ticker").Contains("HEL") && RouteData.Mission("live_fire").Dispatch.Any(l => l.Contains("HEL")) && FileAccess.GetFileAsString("res://data/prologue/prologue.json").Contains("SURFACE OF HEL"));
        var fresh = At("relay_mast");
        Check("hel: Unit 01 and Grid 0 are pages that have to be earned", Lore.Pages.Where(p => p.Id is "unit_01" or "grid_zero" or "below").All(p => Lore.Earned(p) && !Lore.Open(fresh).Contains(p)));
        string all = string.Concat(Files.Select(f => FileAccess.GetFileAsString(f)));
        string[] never = { "Small Mercy", "SMALL MERCY", "nine seconds", "no stars", "M.O.T.H.E.R", " tank " };
        Check("hel: nothing new is tied to what put the Small Mercy down (lock 31), and no hull is called a tank", all.Length > 20000 && never.All(w => !all.Contains(w)), string.Join(",", never.Where(all.Contains)));
        string above = string.Concat(HackLog.Reels.Where(r => r.Depth < 9).Select(r => r.Text + r.Note + r.Claim));
        Check("hel: no reel above Circle IX says what ORTHO is (lock 28)", new[] { "Arden", "sending key", "desk" }.All(w => !above.Contains(w)));
        Check("hel: Missions 1 to 3 wear the hull exactly as before (Days 1 to 10 are not touched)",
            new[] { "live_fire", "relay_mast", "blind_zone" }.Select(RouteData.Mission).All(m => m.Wear == 1f && m.Threats.Length == 0 && Sv.F(m.Upkeep, "hull") == 0f && Sv.F(m.Upkeep, "stress") == 0f));
        Check("hel: each circle below wears her harder than the one above", Road.Select(id => RouteData.Mission(id).Wear).Zip(Road.Skip(1).Select(id => RouteData.Mission(id).Wear)).All(p => p.Second >= p.First) && RouteData.Mission("bone_yard").Wear > 1f);
    }

    static void Maw()
    {
        var s = At("blind_zone");
        var m = s.March;
        bool jammed = false;
        for (int day = 1; day <= 30; day++) { s.Day = day; jammed |= s.RadarJammed; }
        Check("maw: until the tar the hull is still on the shelf (Circle I, eleven minutes, radar never jammed)", !m.Down && m.Layer == 1 && m.Reply == 11 && !jammed && m.Depth.Contains("ASH SHELF"), $"{m.Layer} {m.Reply} {jammed}");
        var lure = RouteData.Encounters.First(e => e.Id == "tar_maw");
        Check("maw: the Blind Zone's lure is the tar at Grid 0, and its orders say the flat is firm", RouteData.Mission("blind_zone").Lure == lure.Id && RouteData.Mission("blind_zone").Dispatch.Any(l => l.Contains("THE FLAT IS FIRM")) && lure.Vista == "tar_maw" && Outside.Exists("tar_maw"));
        var ways = new List<string>();
        var bad = new List<string>();
        for (int a = 0; a < 3; a++)
            for (int b = 0; b < 3; b++)
                for (int c = 0; c < 3; c++)
                {
                    var t = At("blind_zone");
                    t.March.Used.Add(lure.Id);
                    var card = t.EncounterCard(lure);
                    if (card.Options.Count != 3 || !card.Options[a].Enabled) { bad.Add($"{a}: shut"); continue; }
                    card.Options[a].Apply();
                    var pull = card.Then;
                    if (pull == null || !pull.Options[b].Enabled) { bad.Add($"{a}{b}: no pull"); continue; }
                    pull.Options[b].Apply();
                    var floor = pull.Then;
                    if (floor == null) { bad.Add($"{a}{b}: no floor"); continue; }
                    floor.Options[c].Apply();
                    if (!t.Story.Has("maw_down") || t.Story.Due.All(d => d.id != "log_drum") || t.Hull <= 0f || t.Living.Count() != 11) bad.Add($"{a}{b}{c}: {t.Hull:0}");
                    ways.Add($"{t.Hull:0}/{t.Compliance:0}/{t.Shells:0}");
                }
        Check("maw: all 27 ways through the tar end on the trench floor, alive, with the drum to come", bad.Count == 0 && ways.Count == 27, string.Join("; ", bad.Take(4)));
        Check("maw: the ways cost differently", ways.Distinct().Count() >= 9, ways.Distinct().Count().ToString());
        var empty = At("blind_zone");
        empty.Rations = empty.Water = empty.Shells = empty.SpareParts = empty.Fuel = 0f;
        var dry = empty.EncounterCard(lure);
        Check("maw: with empty stores there is still a way through", dry.Options.All(o => o.Enabled) && StoryData.Card(empty, StoryData.Event("tar_pull")).Options.Count(o => o.Enabled) == 2);
        m.Used.Add(lure.Id);
        jammed = false;
        for (int day = 1; day <= 30; day++) for (int w = 0; w < 4; w++) { s.Day = day; s.Watch = w; jammed |= s.RadarJammed; }
        Check("maw: under the tar she is in Circle II, nine minutes, and the radar begins to fail", m.Down && m.Layer == 2 && m.Reply == 9 && jammed && m.Depth.Contains("BLIND TRENCH"), $"{m.Layer} {m.Reply} {jammed}");
        Check("maw: every other mission is down from its first step", RouteData.Missions.Where(x => x.Id != "blind_zone").All(x => x.Lure == "") && At("bone_yard").March.Down);
    }

    static void Log()
    {
        var s = At("blind_zone", "maw_down");
        s.March.Used.Add("tar_maw");
        Check("log: the casing is shut until somebody opens it", !HackLog.Known(s) && HackLog.Reels.All(r => HackLog.WhyNot(s, r) != ""));
        var drum = StoryData.Card(s, StoryData.Event("log_drum"));
        float before = s.Compliance;
        drum.Options[0].Apply();
        Check("log: splicing in costs a spare and A.E.G.I.S.'s good opinion, and brings LOG-SEAL", HackLog.Spliced(s) && s.SpareParts == 4f && s.Compliance < before && s.Story.Due.Any(d => d.id == "LOG-SEAL"));
        var reach = HackLog.Reels.Where(r => HackLog.InReach(s, r)).ToList();
        Check("log: Circle II puts two reels on the drum and no more", reach.Count == 2 && reach.All(r => r.Depth == 2) && HackLog.Reels.Count >= 9, reach.Count.ToString());
        int pages = s.Story.Dossier.Count;
        bool pulled = HackLog.Pull(s, reach[0]), twice = HackLog.Pull(s, reach[0]), deep = HackLog.Pull(s, HackLog.Reels.First(r => r.Depth == 9));
        Check("log: a reel is pulled once, files a page beside A.E.G.I.S.'s claim, and a deeper one stays out of reach",
            pulled && !twice && !deep && s.Story.Dossier.Count == pages + 1 && s.Story.Dossier[^1].Claim != "" && HackLog.Read(s) == 1 && s.Story.Has("log_" + reach[0].Id));
        var low = At("zero_point", "maw_down", "log_open");
        Check("log: at the bottom every reel can be read, one or more for each circle", HackLog.Reels.All(r => HackLog.InReach(low, r)) && Enumerable.Range(2, 8).All(n => HackLog.Reels.Any(r => r.Depth == n)));
        foreach (var r in HackLog.Reels) HackLog.Pull(low, r);
        Check("log: reading all of it opens the Unit 01 page and leaves everybody alive", HackLog.Read(low) == HackLog.Reels.Count && Lore.Open(low).Any(p => p.Id == "unit_01") && low.Living.Count() == 11);
        var order = StoryData.Order("LOG-SEAL");
        Check("log: LOG-SEAL can be obeyed, defied or put off, and only obeying seals the drum",
            order != null && Sv.Strings(order.Obey.Effects, "flags").Contains(HackLog.Sealed) && !Sv.Strings(order.Defy.Effects, "flags").Contains(HackLog.Sealed));
        s.Story.Flags.Add(HackLog.Sealed);
        bool shut = !HackLog.Spliced(s) && !HackLog.Pull(s, reach[1]) && HackLog.Pulled(s, reach[0]) && HackLog.Known(s);
        StoryData.Card(s, StoryData.Event("log_resplice")).Options[0].Apply();
        Check("log: sealed, nothing more comes off it but what was read stays read; Kessler's wire opens it again", shut && HackLog.Spliced(s) && HackLog.Pull(s, reach[1]));
        var poor = At("bone_yard", "maw_down");
        poor.SpareParts = 0f;
        Check("log: with no spare the first card still closes, and a second chance needs no stores",
            !StoryData.Card(poor, StoryData.Event("log_drum")).Options[0].Enabled && StoryData.Card(poor, StoryData.Event("log_drum")).Options[^1].Enabled && StoryData.Card(poor, StoryData.Event("log_second")).Options[0].Enabled);
    }

    static void Cards()
    {
        string[] all = { "maw_down", "four_walking", "four_aboard", "aid_helped", "aid_left", "fisher_told", "fisher_aboard", "log_sealed" };
        var mine = StoryData.Events.Where(e => e.File.EndsWith("events_hel.json") && e.Options.Count > 0).ToList();
        var bad = new List<string>();
        int tried = 0;
        foreach (var e in mine)
            for (int pick = 0; pick < e.Options.Count; pick++)
            {
                var s = At("zero_point", all);
                s.Medkits = s.Tapes = 3f;
                var o = StoryData.Card(s, e).Options[pick];
                if (!o.Enabled) { bad.Add($"{e.Id}/{pick}: cannot be chosen"); continue; }
                string said = o.Apply();
                tried++;
                if (said.Length < 40 || said.Contains('{')) bad.Add($"{e.Id}/{pick}: says \"{said}\"");
                if (s.Living.Count() != 11 || s.Hull <= 0f) bad.Add($"{e.Id}/{pick}: somebody is gone");
            }
        Check($"hel cards: every option of all {mine.Count} scenes can be chosen and says something", bad.Count == 0 && mine.Count >= 12 && tried >= 28, string.Join("; ", bad.Take(5)));
        bad.Clear();
        var met = RouteData.Encounters.Where(e => e.File.EndsWith("encounters_hel.json")).ToList();
        foreach (var e in met)
        {
            var dry = At(e.Missions[0]);
            dry.Rations = dry.Water = dry.Shells = dry.SpareParts = dry.Fuel = dry.Medkits = dry.Tapes = 0f;
            if (!dry.EncounterCard(e).Options[^1].Enabled) bad.Add($"{e.Id}: no way on with nothing");
            for (int pick = 0; pick < e.Options.Count; pick++)
            {
                var s = At(e.Missions[0]);
                s.Medkits = s.Tapes = 3f;
                var o = s.EncounterCard(e).Options[pick];
                if (!o.Enabled || o.Apply().Length < 40 || s.Living.Count() != 11) bad.Add($"{e.Id}/{pick}");
            }
        }
        Check($"hel cards: all {met.Count} things met on the road, every way, and a way on with nothing aboard", bad.Count == 0 && met.Count == 11, string.Join("; ", bad.Take(5)));
        Check("hel cards: at least four things to meet in every circle below the trench", Road.All(id => RouteData.Encounters.Count(e => e.Missions.Contains(id)) >= 4));
        bool Follows(string mission, string scene, string flag) { var s = At(mission, flag); var c = s.TargetCard(); c.Options[^1].Apply(); return s.Events.Any(e => e.Title == s.Fill(StoryData.Event(scene).Title)); }
        var hooks = new[] { ("furnace_steps", "four_return", "four_walking"), ("furnace_steps", "four_leave", "four_aboard"), ("forgers_row", "vane_lamp", "aid_helped"), ("forgers_row", "vane_dark", "aid_left"), ("salt_cistern", "fisher_asks", "fisher_told"), ("wire_choir", "fisher_goes", "fisher_aboard") };
        var missing = hooks.Where(h => !Follows(h.Item1, h.Item2, h.Item3) || Follows(h.Item1, h.Item2, "nothing_at_all")).Select(h => h.Item2).ToList();
        Check("hel cards: the people met on the way down come back further down, and only if they were met", missing.Count == 0, string.Join(" ", missing));
        Check("hel cards: nine more lines for the last card", TankSim.Afterwords.Count(a => a.requires.Any(r => r is "four_stood" or "four_at_yard" or "aid_helped" or "aid_left" or "fisher_stays" or "hollow_stood_down" or "reader_tape" or "log_sealed" or "log_open")) == 9);
    }

    static void Ladder()
    {
        var up = At("relay_mast");
        var before = At("blind_zone");
        Check("ladder: on the shelf, and until the tar, the four old kinds of contact", Threat.KindsAt(up.March).SequenceEqual(Threat.Kinds) && Threat.KindsAt(before.March).SequenceEqual(Threat.Kinds));
        var seen = new List<string>();
        var bad = new List<string>();
        foreach (string id in Road)
        {
            var kinds = Threat.KindsAt(At(id).March);
            if (kinds.Length < 2 || kinds.SequenceEqual(Threat.Kinds)) bad.Add(id + ": no ladder");
            foreach (string k in kinds)
                if (Periscope.Targets.All(t => t.Id != k) || !Threat.Kinds.Contains(k) && !GunTable.Classes.Contains(k)) bad.Add($"{id}: {k} has no picture or no numbers");
            seen.Add(kinds[0]);
        }
        Check("ladder: every layer below has contacts of its own, each with a picture and gun numbers", bad.Count == 0, string.Join("; ", bad));
        Check("ladder: scavengers, hollow Titans, battery trains, things with no plate, false hulls", seen.SequenceEqual(new[] { "SCAVENGER SWARM", "HOLLOW TITAN", "NO-PLATE", "NO-PLATE", "BATTERY TRAIN", "FALSE HULL", "FALSE HULL" }), string.Join(",", seen));
        var dread = ScopeMood.Shapes.Where(d => d.Id is "finger" or "ridge").ToList();
        Check("ladder: the biggest things are only ever bad air, and only from the cistern down or in the tar", dread.Count == 2 && new[] { "ash_plain", "titan_ranks", "foundry_steps", "wire_nave" }.All(g => dread.All(d => !d.Belongs(g))) && dread.All(d => d.Belongs("the_sump"))
            && UI.ScopeArt.Shapes.Values.All(sh => sh.File != "s_dread_finger" && sh.File != "s_dread_ridge"));
    }
}
