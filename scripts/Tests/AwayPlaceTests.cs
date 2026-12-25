using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Away;
using IronCoffin.Core;
using IronCoffin.Phase2;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>The second half of smoke part `away`: the three template places, and a party saved and loaded.</summary>
public static partial class AwayTests
{
    static void Places()
    {
        var bad = new List<string>();
        var loot = new Dictionary<string, int>();
        foreach (var site in AwayData.Sites.Where(x => !x.Story))
            foreach (var (name, rule) in new (string, Func<AwayRun, int>)[] { ("last", null), ("first", AwayPilot.FirstOpen), ("nogun", AwayPilot.NoGun) })
            {
                var s = Sim();
                var sheet = Kitting.Sheet(s, site);
                foreach (var l in sheet.Where(l => l.Robot)) l.Going = true;
                string before = AwayPilot.Mark(s);
                var run = s.Away.Begin(site, sheet);
                string kitted = AwayPilot.Mark(s);
                var p = new AwayPilot(s, run);
                if (rule != null) p.AtNode = rule;
                if (!p.Fly()) { bad.Add($"{site.Id}/{name}: never comes home ({run.Stage} {run.Node?.Id})"); continue; }
                if (s.Away.Run != null || !s.Story.Has("away_been_" + site.Id)) bad.Add($"{site.Id}/{name}: not written up");
                if (name == "last" && (run.Banked.Count > 0 || run.Fights > 0 || run.RoomIndex != 0)) bad.Add($"{site.Id}/{name}: the harmless way took something or went on");
                if (name == "nogun" && (run.Fights > 0 || p.Fought > 0)) bad.Add($"{site.Id}/{name}: a fight on the way with no gun");
                if (name == "nogun" && run.RoomIndex != site.Rooms.Count - 1) bad.Add($"{site.Id}/{name}: did not reach the last room without a fight");
                if (string.Join("\n", p.Said).Contains('{') || string.Join("\n", run.Log).Contains('{')) bad.Add($"{site.Id}/{name}: a brace is left in the text");
                if (s.Humans.Any(h => h.IsDead)) bad.Add($"{site.Id}/{name}: somebody died");
                loot[$"{site.Id}/{name}"] = run.Banked.Count;
            }
        Check("places: wreck, bunker and pump rig can each be walked the harmless way, the greedy way and the way with no gun; all come home", bad.Count == 0 && AwayData.Sites.Count(x => !x.Story) >= 3, string.Join("; ", bad.Take(6)));
        Check("places: going in is worth something, and turning back at the first door is worth nothing", AwayData.Sites.Where(x => !x.Story).All(x => loot.GetValueOrDefault($"{x.Id}/nogun") > 0 && loot.GetValueOrDefault($"{x.Id}/last") == 0), string.Join(" ", loot.Select(l => $"{l.Key}={l.Value}")));
        Check("places: every place has doors, something to turn, something to read, somebody to find, and a way to leave", AwayData.Sites.Where(x => !x.Story).All(x => new[] { "door", "terminal", "search" }.All(kind => x.Nodes.Any(n => n.Kind == kind)) && x.Nodes.Any(n => n.Options.Any(o => o.Leave))) && AwayData.Sites.Count(x => x.Nodes.Any(n => n.Kind == "valve")) >= 3 && AwayData.Sites.SelectMany(x => x.Nodes).Any(n => n.Kind == "body") && AwayData.Sites.SelectMany(x => x.Nodes).Any(n => n.Kind == "sample"));

        // the cards that send a party
        var problems = new List<string>();
        var away = RouteData.Encounters.Where(e => e.Options.Any(o => o.Away != "")).ToList();
        foreach (var e in away)
        {
            var shut = DescentTests.At("bone_yard");
            if (e.Fits(shut)) problems.Add($"{e.Id}: met before anybody has been off the hull");
            var s = Sim();
            if (!e.Fits(s)) { problems.Add($"{e.Id}: never met"); continue; }
            var card = s.EncounterCard(e);
            int go = e.Options.FindIndex(o => o.Away != "");
            string site = e.Options[go].Away;
            if (!card.Options[go].Enabled || !card.Options[^1].Enabled) problems.Add($"{e.Id}: cannot be sent, or cannot be walked past");
            float coolantAndWater = s.Coolant + s.Water + s.Medkits + s.Fuel + s.SpareParts;
            string text = card.Options[go].Apply();
            if (!text.Contains(s.Fill(AwayData.Site(site).AutoText)) || s.Away.Pending != "" || !s.Story.Has("away_been_" + site) || s.Coolant + s.Water + s.Medkits + s.Fuel + s.SpareParts <= coolantAndWater - 1f) problems.Add($"{e.Id}: with nobody watching it is not settled on paper");
            var seen = Sim();
            seen.Away.Launch = _ => true;
            string mark = AwayPilot.Mark(seen);
            string said = seen.EncounterCard(e).Options[go].Apply();
            if (seen.Away.Pending != site || said.Contains(AwayData.Site(site).AutoText) || AwayPilot.Mark(seen) != mark) problems.Add($"{e.Id}: with the scene watching, the place is not kept for the lockers");
        }
        Check("places: three roads lead to them, only after the Small Mercy; unwatched they are settled on paper, watched they wait for the lockers", problems.Count == 0 && away.Count >= 3, string.Join("; ", problems));
        bool was = Expeditions.StartsOpen, mended = CargoLift.StartsMended;
        Expeditions.StartsOpen = false; CargoLift.StartsMended = false;
        try
        {
            var fresh = new StoryRig(8100).Sim;
            bool shutNow = !fresh.Away.Open;
            var lame = new StoryRig(8101).Sim;
            lame.Story.Flags.Add(Expeditions.OpenFlag);
            bool held = away.All(e => !lame.EncounterCard(e).Options[e.Options.FindIndex(o => o.Away != "")].Enabled && lame.EncounterCard(e).Options[^1].Enabled);
            IronCoffin.Mercy.MercyBook.Settle(fresh, new IronCoffin.Mercy.MercyResult());
            Check("places: going off the hull on foot opens when the Commander has been inside the Small Mercy, and not before; with the cargo lift broken nobody is sent (lock 35)", shutNow && fresh.Away.Open && held && !lame.Lift.Fixed);
        }
        finally { Expeditions.StartsOpen = was; CargoLift.StartsMended = mended; }
    }

    static void Saves()
    {
        var bad = new List<string>();
        int steps = 0;
        foreach (var (site, card, mission) in new[] { ("wreck", "", "bone_yard"), ("bunker", "", "bone_yard"), ("rig", "", "bone_yard"), ("ward", "ward_porters", Ward.Mission) })
            foreach (bool greedy in new[] { false, true })
            {
                string Play(bool reload, out int n)
                {
                    var s = DescentTests.At(mission, "ward_met", "ward_tag", Expeditions.OpenFlag);
                    s.Ammo = 30f; s.Fuel = 8f; s.Rifles = 3f; s.Batteries = 6f;
                    var run = AwayPilot.Begin(s, site, card, sheet => { foreach (var l in sheet.Where(l => l.Robot)) l.Going = true; });
                    var p = new AwayPilot(s, run) { Reload = reload, AtNode = greedy ? AwayPilot.FirstOpen : AwayPilot.NoGun, AtCard = c => greedy ? Math.Min(1, c.Options.Count - 1) : c.Options.FindLastIndex(o => o.Enabled) };
                    bool home = p.Fly();
                    n = p.Run?.Beats ?? 0;
                    return $"{home} {p.Fought} " + AwayPilot.Mark(s) + " | " + string.Join("/", (p.Run?.Log ?? new()).TakeLast(20));
                }
                string straight = Play(false, out int a), saved = Play(true, out int b);
                steps += a;
                if (!straight.StartsWith("True")) bad.Add($"{site}/{greedy}: does not come home");
                if (straight != saved) bad.Add($"{site}/{greedy}: a run that was saved and loaded between every two steps ends differently: {Diff(straight, saved)}");
            }
        Check("saves: saved and loaded between every two steps (walking, at a door, in a fight, after it, at the lift), every place ends exactly as it does played straight through", bad.Count == 0, string.Join("; ", bad));

        var s = Sim();
        var run = AwayPilot.Begin(s, "rig");
        var pilot = new AwayPilot(s, run) { AtNode = r => r.Choices().FindIndex(c => c.Option.Fight != "" && c.Enabled) is >= 0 and var f ? f : AwayPilot.FirstOpen(r), Halt = p => p.Run.Stage == AwayStage.Fight && p.Run.Fight.Round == 2 };
        pilot.Fly();
        string mid = Json.Stringify(s.Away.Capture());
        var k = run.Fight;
        string units = string.Join(" ", k.Units.Select(u => $"{u.Name}@{u.At}:{u.Hp}:{u.Active}"));
        s.Away.Restore(Json.ParseString(mid).AsGodotDictionary());
        var k2 = s.Away.Run.Fight;
        string again = Json.Stringify(s.Away.Capture());
        Check("saves: in the middle of a fight the round, every place, every wound, the cover and the dice come back", k2 != null && k2 != k && k2.Round == 2 && string.Join(" ", k2.Units.Select(u => $"{u.Name}@{u.At}:{u.Hp}:{u.Active}")) == units && k2.Dice.Thrown == k.Dice.Thrown && k2.Cover.Count == k.Cover.Count && again == mid,
            $"round {k2?.Round} thrown {k2?.Dice.Thrown}/{k.Dice.Thrown} cover {k2?.Cover.Count}/{k.Cover.Count} same {again == mid}: {Diff(mid, again)}");
        Check("saves: the whole save carries the party, and a save without one loads as nobody out", s.Capture().ContainsKey("away") && new Expeditions(Sim()).Capture().ContainsKey("gone") && Restored(new Godot.Collections.Dictionary()).Run == null);
    }

    static string Diff(string a, string b) { int i = 0; while (i < a.Length && i < b.Length && a[i] == b[i]) i++; return i >= a.Length && i >= b.Length ? "" : $"...{a[Math.Max(0, i - 60)..Math.Min(a.Length, i + 60)]} // ...{b[Math.Max(0, i - 60)..Math.Min(b.Length, i + 60)]}"; }
    static Expeditions Restored(Godot.Collections.Dictionary d) { var s = Sim(); s.Away.Restore(d); return s.Away; }
}
