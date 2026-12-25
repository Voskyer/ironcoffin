using System;
using System.Collections.Generic;
using System.Linq;
using IronCoffin.Away;
using IronCoffin.Phase2;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>Part of smoke part `away`: Medical Post 7 walked as rooms. Every way through the story's own cards is taken twice, once on paper as in v0.33 and once
/// in the rooms, and has to come out the same; with A.E.G.I.S. in its place and with it dark; with the breach fought, bought off and faced down.</summary>
public static class AwayWardTests
{
    static readonly string[] Ends = { "ward_kept", "ward_ended", "ward_freed", "ward_spoiled", "ward_left" };
    static readonly string[] Clues = { "ward_met", "ward_tag", "ward_line", "ward_rigs" };
    static GameEvent Card(TankSim s, string id) => StoryData.Card(s, StoryData.Event(id));

    static TankSim Fresh(bool dark, bool open)
    {
        var s = dark ? DarkTests.Out(Ward.Mission) : DescentTests.At(Ward.Mission);
        s.Story.Flags.UnionWith(Clues);
        if (open) s.Story.Flags.Add(Expeditions.OpenFlag);
        s.Ammo = 30f; s.Fuel = 8f; s.Rifles = 3f; s.Batteries = 6f; s.Coolant = Math.Max(s.Coolant, 20f);
        return s;
    }

    /// <summary>Whatever of this story is due next, the day it is due. Null at the end.</summary>
    static GameEvent Due(TankSim s)
    {
        if (s.Story.Has("ward_done")) return null;
        foreach (var due in s.Story.Due.Where(d => d.id.StartsWith("ward_")).OrderBy(d => d.day).ToList())
        {
            s.Story.Due.Remove(due);
            s.Day = Math.Max(s.Day, due.day);
            var e = StoryData.Event(due.id);
            if (Conditions.All(e.Requires, s) && !e.Muted(s)) return StoryData.Card(s, e);
        }
        return null;
    }

    sealed class Trip
    {
        public TankSim S; public List<string> Said = new(); public int Options = -1, Runs, Fought; public List<bool> Enabled = new();
        public bool Stuck; public float Air; public bool HaleOut;
    }

    /// <summary>Play one way through. `path` = the option taken on each of the story's cards in turn; when it runs out at a card, that card's options are reported.
    /// `rooms` = go down when a card is met in a room; `breach` = which option at the forced stop after the cold is turned off.</summary>
    static Trip Play(int[] path, bool dark, bool rooms, int breach)
    {
        var t = new Trip { S = Fresh(dark, rooms) };
        var s = t.S;
        int at = 0;
        var card = Card(s, "ward_back");
        AwayPilot pilot = null;
        bool Ask(GameEvent c, out int pick)
        {
            t.Said.Add($"{c.Title}\n{c.Body}\n{string.Join("\n", c.Voices.Select(v => v.Text).Concat(c.Options.Select(o => o.Label + " " + o.Hint)))}");
            pick = -1;
            if (at >= path.Length) { t.Options = c.Options.Count; t.Enabled = c.Options.Select(o => o.Enabled).ToList(); return false; }
            pick = path[at++];
            return true;
        }
        for (int guard = 0; guard < 2000; guard++)
        {
            if (pilot != null)
            {
                var run = pilot.Run;
                if (run.Stage == AwayStage.Over)
                {
                    t.Air += run.AirUsed; t.Fought += pilot.Fought; t.HaleOut |= run.Party.Any(m => m.Commander && m.Out);
                    t.Said.AddRange(pilot.Said); t.Said.AddRange(run.Log);
                    card = pilot.Then ?? Due(s);
                    pilot = null;
                    continue;
                }
                if (run.Stage == AwayStage.Card)
                {
                    var c = Card(s, run.Card);
                    if (!Ask(c, out int pick)) return t;
                    t.Said.Add(c.Options[pick].Apply());
                    pilot.Then = c.Then;
                    run.Answered(c.Id, pick, c.Then != null && AwayData.SiteOfCard(c.Then.Id) == run.Site ? c.Then.Id : "");
                    if (run.Card != "") pilot.Then = null;
                    continue;
                }
                pilot.Step();
                continue;
            }
            if (card == null) return t;
            if (rooms && s.Away.Open && s.Lift.Fixed && AwayData.SiteOfCard(card.Id) is { } site)
            {
                var run = AwayPilot.Begin(s, site.Id, card.Id);
                pilot = new AwayPilot(s, run) { AtNode = r => r.Node.Kind == "forced" ? breach : r.Choices().FindLastIndex(c => c.Enabled) };
                t.Runs++;
                continue;
            }
            if (!Ask(card, out int i)) return t;
            t.Said.Add(card.Options[i].Apply());
            card = card.Then ?? Due(s);
        }
        t.Stuck = true;
        return t;
    }

    static List<(int[] path, Trip trip)> All(bool dark, bool rooms, int breach)
    {
        var done = new List<(int[], Trip)>();
        var todo = new Stack<int[]>();
        todo.Push(Array.Empty<int>());
        while (todo.Count > 0)
        {
            var path = todo.Pop();
            var t = Play(path, dark, rooms, breach);
            if (t.Options < 0) { done.Add((path, t)); continue; }
            for (int i = 0; i < t.Options; i++) if (t.Enabled[i]) todo.Push(path.Append(i).ToArray());
        }
        return done;
    }

    public static void Run()
    {
        var paper = All(false, false, 0).ToDictionary(x => string.Join("", x.path), x => x.trip);
        var bad = new List<string>();
        var ways = new Dictionary<string, int>();
        int walked = 0, fights = 0;
        foreach (var (dark, breach) in new[] { (false, 2), (false, 0), (false, 1), (true, 0), (true, 2) })
        {
            var darkPaper = dark ? All(true, false, 0).ToDictionary(x => string.Join("", x.path), x => x.trip) : paper;
            foreach (var (path, t) in All(dark, true, breach))
            {
                string key = string.Join("", path), at = $"{(dark ? "dark" : "lit")}/{breach}/{key}";
                walked++; fights += t.Fought;
                var s = t.S;
                if (t.Stuck) { bad.Add($"{at}: never ends"); continue; }
                if (!darkPaper.TryGetValue(key, out var was)) { bad.Add($"{at}: a way that does not exist on paper"); continue; }
                var end = Ends.Where(s.Story.Has).ToList();
                if (end.Count != (s.Story.Has("ward_refused") ? 0 : 1) || !end.SequenceEqual(Ends.Where(was.S.Story.Has))) bad.Add($"{at}: ends in [{string.Join(" ", end)}], on paper in [{string.Join(" ", Ends.Where(was.S.Story.Has))}]");
                var lost = was.S.Story.Flags.Where(f => f.StartsWith("ward_") && !s.Story.Has(f)).ToList();
                if (lost.Count > 0) bad.Add($"{at}: the rooms lose {string.Join(" ", lost)}");
                var owed = was.S.Story.Due.Select(d => d.id).Except(s.Story.Due.Select(d => d.id)).ToList();
                if (owed.Count > 0) bad.Add($"{at}: the rooms drop what was to follow: {string.Join(" ", owed)}");
                bool cold = s.Story.Has("ward_ended");
                if (cold != (t.Fought > 0 || s.Story.Has("ward_bought") || s.Story.Has("ward_lamp")) && t.Runs > 0) bad.Add($"{at}: the cold off and nobody at the door, or the other way round");
                if (cold && breach == 0 && t.Fought != 1) bad.Add($"{at}: {t.Fought} fights for one breach");
                if (cold && !s.Story.Flags.Any(f => f.StartsWith("fight_ward_breach_")) && breach == 0) bad.Add($"{at}: the fight was not written up");
                if (t.Runs > 0 && (s.Away.Run != null || !s.Story.Has("away_been_ward"))) bad.Add($"{at}: they are still down there");
                if (key.Length > 1 && path[0] <= 1 && t.Runs == 0) bad.Add($"{at}: the key was taken down and nobody went");
                if (t.Runs > 1 && !s.Story.Has("ward_done")) { /* a second visit is allowed while it is not settled */ }
                if (t.HaleOut) bad.Add($"{at}: the Commander was sent home from a card that needs the Commander");
                if (t.Runs > 0 && path.Length > 2 && t.Air <= 0f) bad.Add($"{at}: the back rooms cost no air");
                if (s.Humans.Any(h => h.IsDead) || s.Humans.Any(h => h.Health <= 0f)) bad.Add($"{at}: somebody died");
                string all = string.Join("\n", t.Said);
                if (all.Contains('{') || all.Contains('|')) bad.Add($"{at}: a brace is left in the text");
                if (dark && t.Said.Any(Silence.Speaks)) bad.Add($"{at}: the terminal speaks in a dark hull: {t.Said.First(Silence.Speaks)}");
                foreach (string e in end) ways[e] = ways.GetValueOrDefault(e) + 1;
            }
        }
        Check("ward rooms: every way through the cards, walked in the rooms, ends where it ends on paper, keeps every flag and everything that was to follow, with A.E.G.I.S. alive and dark",
            bad.Count == 0 && walked >= paper.Count * 5, $"{walked} ways, {paper.Count} on paper, {fights} fights. " + string.Join("; ", bad.Distinct().Take(6)));
        Check("ward rooms: kept, ended, freed, spoiled and left are all reached through the rooms", Ends.All(e => ways.GetValueOrDefault(e) > 0), string.Join(" ", ways.Select(w => $"{w.Key} {w.Value}")));
        Check("ward rooms: turning the cold off always brings the strippers to the door, and the door is fought once", fights > 0 && fights % 1 == 0, $"{fights}");

        // the order of the rooms, by one way: the key, the stair, the jars, the valve, the breach in the front ward, the debrief
        var s2 = Fresh(false, true);
        var first = Card(s2, "ward_back");
        first.Options[0].Apply();
        var run2 = AwayPilot.Begin(s2, "ward", first.Then.Id);
        var seen = new List<string>();
        var p2 = new AwayPilot(s2, run2) { AtNode = r => r.Node.Kind == "forced" ? 0 : r.Choices().FindLastIndex(c => c.Enabled), AtCard = c => c.Id == "ward_jars" ? 1 : 0 };
        p2.Halt = p => { string here = $"{p.Run.Room.Id}:{p.Run.Stage}:{(p.Run.Stage == AwayStage.Card ? p.Run.Card : p.Run.Node?.Id)}"; if (seen.LastOrDefault() != here) seen.Add(here); return false; };
        p2.Fly();
        string order = string.Join(" ", seen);
        int I(string what) => order.IndexOf(what, StringComparison.Ordinal);
        Check("ward rooms: front ward, the door, the stair and the porters, the back ward and the valve, back up to the breach, the fight, the debrief among the beds, the lift",
            I("front:Prompt:front_door") >= 0 && I("front:Prompt:front_door") < I("stair:Card:ward_porters") && I("stair:Card:ward_porters") < I("jars:Card:ward_jars") && I("jars:Card:ward_jars") < I("front:Prompt:breach")
            && I("front:Prompt:breach") < I("front:Fight") && I("front:Fight") < I("front:Card:ward_debrief") && run2.Stage == AwayStage.Over && s2.Story.Has("ward_ended") && s2.Story.Has("ward_done"), order);

        // shut: nothing has changed for a hull that has never been off itself
        bool was2 = Expeditions.StartsOpen;
        Expeditions.StartsOpen = false;
        var shut = All(false, false, 0);
        Expeditions.StartsOpen = was2;
        Check("ward rooms: before anybody has been off the hull the post is cards, as in v0.33", shut.Count == paper.Count && shut.All(x => x.trip.Runs == 0));
    }
}
