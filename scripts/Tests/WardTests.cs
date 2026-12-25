using System;
using System.Collections.Generic;
using System.Linq;
using IronCoffin.Core;
using IronCoffin.Phase2;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>Smoke part `ward` (v0.33): Medical Post 7 on the Furnace Steps. Every way from the bell to the last card, with Dr. Rook and Dr. Ashdown as they may
/// be by then, with A.E.G.I.S. in its place and with it dark; then what each outcome does to the nights, the road and the book.</summary>
public static class WardTests
{
    static readonly string[] Ends = { "ward_kept", "ward_ended", "ward_freed", "ward_spoiled", "ward_left" };
    static readonly string[] Speakers = { "ward_books", "ward_bells", "ward_back", "ward_porters", "ward_jars", "ward_face", "ward_ask", "ward_debrief", "ward_last_door", "ward_again", "ward_rounds", "ward_new_bed", "ward_letter", "ward_blowback" };

    static GameEvent Bell(TankSim s) => s.EncounterCard(RouteData.Encounters.First(e => e.Id == "ward_call"));
    static TankSim At(params string[] flags) => DescentTests.At(Ward.Mission, flags);
    static GameEvent Card(TankSim s, string id) => StoryData.Card(s, StoryData.Event(id));

    public static void Run()
    {
        Paths();
        Friction();
        Reached();
        Talking();
        Nights();
        Afterwards();
        Told();
    }

    /// <summary>The card that follows: the next scene, or whatever of this story is due the day after. Stops at an outcome.</summary>
    static GameEvent Follow(TankSim s, GameEvent card)
    {
        if (card.Then != null) return card.Then;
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

    static int Walk(Func<TankSim> fresh, Func<TankSim, GameEvent> first, Action<TankSim, string, List<string>> end)
    {
        int ends = 0;
        var todo = new Stack<int[]>();
        todo.Push(Array.Empty<int>());
        while (todo.Count > 0)
        {
            var path = todo.Pop();
            var s = fresh();
            var card = first(s);
            var said = new List<string>();
            void Read(GameEvent c) => said.Add($"{c.Title}\n{c.Body}\n{string.Join("\n", c.Voices.Select(v => v.Text).Concat(c.Options.Select(o => o.Label + " " + o.Hint)))}");
            Read(card);
            foreach (int pick in path) { said.Add(card.Options[pick].Apply()); card = Follow(s, card); if (card != null) Read(card); }
            if (card == null) { ends++; end(s, string.Join("", path), said); continue; }
            for (int i = 0; i < card.Options.Count; i++) if (card.Options[i].Enabled) todo.Push(path.Append(i).ToArray());
        }
        return ends;
    }

    static void Paths()
    {
        var bad = new List<string>();
        var ways = new Dictionary<string, int>();
        int ends = 0;
        void Judge(string who, bool dark, TankSim s, string path, List<string> said)
        {
            string all = string.Join("\n", said), at = $"{who}/{path}";
            if (all.Contains('{') || all.Contains('|')) bad.Add($"{at}: a brace is left in the text");
            if (dark && said.Any(Silence.Speaks)) bad.Add($"{at}: the terminal speaks in a dark hull: {said.First(Silence.Speaks)}");
            var end = Ends.Where(s.Story.Has).ToList();
            bool walkedOn = s.Story.Has("ward_refused");
            if (end.Count != (walkedOn ? 0 : 1) || s.Story.Has("ward_done") == walkedOn) bad.Add($"{at}: ends in [{string.Join(" ", end)}]");
            foreach (string e in end) ways[e] = ways.GetValueOrDefault(e) + 1;
            if (s.Hull <= 0f || s.Humans.Count(h => h.Health <= 0f) != (who.Contains("dead") ? who == "both dead" ? 2 : 1 : 0)) bad.Add($"{at}: somebody died of a card");
        }
        ends += Walk(() => At(), Bell, (s, p, said) => Judge("all aboard", false, s, p, said));
        ends += Walk(() => DarkTests.Out(Ward.Mission), s => { s.Story.Flags.Add("ward_met"); return Card(s, "ward_books"); }, (s, p, said) => Judge("dark", true, s, p, said));
        foreach (string who in new[] { "rook turned", "rook confined", "rook dead", "ashdown dead", "both dead" })
        {
            TankSim Fresh()
            {
                var s = who == "rook turned" ? At("ward_met", "rook_turned") : who == "rook confined" ? At("ward_met", "rook_confined") : At("ward_met");
                foreach (var h in s.Humans.Where(h => h.Id == "rook" && who is "rook dead" or "both dead" || h.Id == "ashdown" && who is "ashdown dead" or "both dead")) h.Health = 0f;
                return s;
            }
            ends += Walk(Fresh, s => Card(s, "ward_books"), (s, p, said) =>
            {
                Judge(who, false, s, p, said);
                string all = string.Join("\n", said);
                if (who.Contains("ashdown") && all.Contains("Dr. Ashdown waits") || who == "both dead" && all.Contains("Dr. Rook, and ask") || who != "rook turned" && who.StartsWith("rook") && s.Story.Has("ward_rigs")) bad.Add($"{who}/{p}: somebody who is not there speaks");
            });
        }
        Check("ward: every path from the bell ends in exactly one outcome, nobody is killed by a card, and nothing is left unread in the text", bad.Count == 0, $"{ends} paths. " + string.Join("; ", bad.Distinct().Take(5)));
        Check("ward: the arrangement can be kept, ended by hand, talked through, talked into the ground, or walked away from", Ends.All(e => ways.GetValueOrDefault(e) > 0), string.Join(" ", ways.Select(w => $"{w.Key} {w.Value}")));
        Check("ward: with A.E.G.I.S. in its place it denies the post; a dark hull has to look at the man", Bell(At()).Body.Contains("A.E.G.I.S.") && !Silence.Speaks(Bell(DarkTests.Out(Ward.Mission)).Body) && Bell(DarkTests.Out(Ward.Mission)).Body.Contains("look at him"));

        // nobody is made to leave the hull, and nobody is stuck with nothing aboard (lock 35)
        var stuck = new List<string>();
        bool keep = CargoLift.StartsMended;
        CargoLift.StartsMended = false;
        try
        {
            var r = new StoryRig(8100);
            var s = r.Sim;
            _ = s.Lift;
            s.Story.Flags.Add("ward_met"); s.Rations = s.Water = s.Coolant = s.SpareParts = s.Medkits = s.Fuel = s.Shells = 0f;
            foreach (string id in Speakers) if (!Card(s, id).Options[^1].Enabled) stuck.Add(id);
            if (!Bell(s).Options[^1].Enabled || Bell(s).Options[0].Enabled || !Bell(s).Options[1].Enabled) stuck.Add("ward_call");
            if (Card(s, "ward_back").Options.Take(2).Any(o => o.Enabled)) stuck.Add("ward_back: goes down without a lift");
        }
        finally { CargoLift.StartsMended = keep; }
        Check("ward: with a broken lift and empty stores every card still has a way on, and nobody goes down", stuck.Count == 0, string.Join(" ", stuck));
    }

    /// <summary>Dr. Ashdown warns and is never the one who decides (lock 52); Dr. Rook pushes the other way until he has read out his own notebook.</summary>
    static void Friction()
    {
        var s = At("ward_met");
        var card = Card(s, "ward_books");
        Check("ward: Dr. Ashdown's warning can be heeded, put off or overruled, and each is free to choose", card.Options.Count == 3 && card.Options.All(o => o.Enabled));
        float Trust(int pick) { var t = At("ward_met"); var a = t.Living.First(c => c.Id == "ashdown"); float before = a.Trust = 50f; Card(t, "ward_books").Options[pick].Apply(); return a.Trust - before; }
        Check("ward: she remembers which it was", Trust(0) > 0f && Trust(1) < 0f && Trust(2) < Trust(1), $"{Trust(0)} {Trust(1)} {Trust(2)}");
        RoadVoice Rook(string flag) => StoryData.Event("ward_books").Voices.First(v => v.Who == "rook" && Conditions.All(v.Requires, flag == "" ? At("ward_met") : At("ward_met", flag)));
        Check("ward: Dr. Rook wants the trade to go on, and wants the opposite once he has read out his own notebook", Rook("").Favours == 2 && Rook("rook_turned").Favours == 0);
    }

    /// <summary>He is the first thing met on the Steps, and the story cannot be missed by walking too fast.</summary>
    static void Reached()
    {
        var m = RouteData.Mission(Ward.Mission);
        Check("ward: the bell is the first thing met on the Furnace Steps, and rings nowhere else", m.First.FirstOrDefault() == "ward_call" && RouteData.Missions.Where(x => x != m).All(x => !x.First.Contains("ward_call")) && RouteData.Encounters.First(e => e.Id == "ward_call").Missions.SequenceEqual(new[] { Ward.Mission }));
        string door = StoryData.Event("ward_last_door").Title;
        bool Door(params string[] flags) { var s = At(flags); s.TargetCard().Options[^1].Apply(); return s.Events.Any(e => e.Title == door); }
        Check("ward: a hull that reaches Yard 12 too soon finds the last door there; one that has settled it, or never stopped, does not", Door("ward_met") && !Door("ward_met", "ward_done", "ward_kept") && !Door());
        var r = new StoryRig(8101);
        r.Morning(_ => OrderReply.Defy);
        var t = r.Sim;
        foreach (var x in RouteData.Missions.TakeWhile(x => x.Id != Ward.Mission)) t.March.Done.Add(x.Id);
        t.GiveMission(Ward.Mission);
        t.Story.Due.Clear();
        Bell(t).Options[0].Apply();
        t.Day++;
        Check("ward: the first warning interrupts a watch the day after", r.Aegis.WatchStory(0f)?.Title == StoryData.Event("ward_books").Title);
        t.March.Finish(t.Day);
        t.Story.Schedule("ward_bells", t.Day);
        Check("ward: once the Steps are behind her nothing of it turns up late", r.Aegis.WatchStory(0f) == null);
    }

    /// <summary>Talking works for a Commander who has listened, and for nobody else. No dice: the same words always do the same.</summary>
    static void Talking()
    {
        var deaf = Card(At("ward_met"), "ward_face");
        Check("ward: whoever has found nothing out has only the wrong thing to say to him, or good night", deaf.Options.Count(o => o.Enabled) == 2 && deaf.Options[0].Enabled && deaf.Options[^1].Enabled);
        var clues = new[] { ("ward_tag", 1), ("ward_line", 2), ("ward_rigs", 3) };
        Check("ward: each of the three things that can be found out opens its own way to him", clues.All(c => { var card = Card(At("ward_met", c.Item1), "ward_face"); return card.Options.Count(o => o.Enabled) == 3 && card.Options[c.Item2].Enabled; }));
        string Say(int pick) { var s = At("ward_met", "ward_tag"); Card(s, "ward_ask").Options[pick].Apply(); return Ends.First(s.Story.Has); }
        Check("ward: of the four answers to his question one lets him ask them, two get the party carried out, one leaves him there", Say(0) == "ward_spoiled" && Say(1) == "ward_freed" && Say(2) == "ward_spoiled" && Say(3) == "ward_left" && Say(1) == Say(1));
        var good = At("ward_met"); float kits = good.Medkits; Card(good, "ward_ask").Options[1].Apply();
        var ill = At("ward_met"); ill.Medkits = 5f; float hull = ill.Hull; Card(ill, "ward_ask").Options[0].Apply();
        Check("ward: it pays a little when it works, and costs when it does not", good.Medkits > kits && good.Story.Dossier.Any(d => d.Id == "ward_method") && ill.Medkits < 5f && ill.Hull < hull && ill.Story.Due.Any(d => d.id == "ward_blowback"));
    }

    static void Nights()
    {
        (float health, float stress, float ashdown) Night(params string[] flags)
        {
            var s = At(flags);
            foreach (var c in s.Living) (c.Health, c.Stress, c.Trust) = (50f, 20f, 50f);
            Ward.Night(s);
            return (s.Living.Average(c => c.Health), s.Living.Average(c => c.Stress), s.Living.First(c => c.Id == "ashdown").Trust);
        }
        var (none, kept, cut) = (Night(), Night("ward_kept"), Night("ward_kept", "ward_cut"));
        Check("ward: kept, he heals everybody each night, and nobody rests for it, Dr. Ashdown least", kept.health >= none.health + Ward.HealAll && kept.stress > none.stress && kept.ashdown < none.ashdown, $"{kept}");
        Check("ward: with the wire cut the nights are as they were", cut == none);
        float below; { var s = DescentTests.At("forgers_row", "ward_kept"); foreach (var c in s.Living) c.Health = 50f; Ward.Night(s); below = s.Living.Average(c => c.Health); }
        Check("ward: further down it is only his voice on a wire, and half the good", below > 50f && below < kept.health, $"{below:0.0} / {kept.health:0.0}");
        float Risk(string flag) => Ward.Risk(At(flag)); float Wear(string flag) => Ward.Wear(At(flag));
        Check("ward: the rest of the Steps is easier with him, harder without him, and harder too for whoever upset him", Risk("ward_kept") < 1f && Wear("ward_kept") < 1f && Risk("ward_ended") > Risk("ward_spoiled") && Wear("ward_ended") > 1f && Risk("ward_spoiled") > 1f && Risk("ward_freed") == 1f && Risk("ward_left") == 1f);
        Check("ward: no other circle is changed by it", Ends.All(e => { var s = DescentTests.At("forgers_row", e); return Ward.Risk(s) == 1f && Ward.Wear(s) == 1f; }));
        float Lost(string flag) { var s = At(flag); s.March.Take(s.March.Map.Shortest); s.March.Underway = s.March.Committed = true; s.ContactChance = 0f; s.Hull = 90f; s.StaffCount = _ => 0; s.ResolveWatch(); return 90f - s.Hull; }
        Check("ward: a watch on the Steps takes more out of the hull once the post is gone", Lost("ward_ended") > Lost("ward_left") && Lost("ward_kept") < Lost("ward_left"), $"kept {Lost("ward_kept"):0.0} left {Lost("ward_left"):0.0} ended {Lost("ward_ended"):0.0}");
    }

    static void Afterwards()
    {
        var bad = new List<string>();
        void Try(string id, bool dark, params string[] flags)
        {
            for (int pick = 0; pick < StoryData.Event(id).Options.Count; pick++)
            {
                var s = dark ? DarkTests.Out(Ward.Mission, "finish", flags) : At(flags);
                var card = Card(s, id);
                if (!StoryData.Event(id).Fits(s)) { bad.Add($"{id}: does not come up"); continue; }
                string said = card.Options[pick].Apply();
                if (!card.Options[pick].Enabled || said.Length < 40 || said.Contains('{') || card.Body.Contains('{') || dark && Silence.Speaks(card.Body + said)) bad.Add($"{id}/{pick}{(dark ? " dark" : "")}");
                if (s.Story.Has("ward_cut") && (Ward.End(s) != WardEnd.Cut || s.Story.Due.Any(d => d.id == "ward_new_bed"))) bad.Add($"{id}/{pick}: cut, and he still comes");
            }
        }
        foreach (bool dark in new[] { false, true })
        {
            Try("ward_rounds", dark, "ward_kept"); Try("ward_new_bed", dark, "ward_kept"); Try("ward_letter", dark, "ward_freed"); Try("ward_blowback", dark, "ward_spoiled");
        }
        Check("ward: each outcome has something that follows, with A.E.G.I.S. or without, and the wire can be cut at every step", bad.Count == 0, string.Join("; ", bad));
        var k = At("ward_met"); Card(k, "ward_jars").Options[0].Apply();
        Check("ward: he does not stop at the first bag: he counts the bunks, and then he makes up a bed", k.Story.Due.Any(d => d.id == "ward_rounds") && k.Story.Due.Any(d => d.id == "ward_new_bed"));
        var e2 = At("ward_met"); var end = Card(e2, "ward_jars"); end.Options[1].Apply();
        Check("ward: putting them out of it leads to the debrief, with both numbers on it", end.Then?.Title.StartsWith("DEBRIEF") == true && end.Then.Body.Contains("FORTY") && end.Then.Body.Contains("two hundred") && end.Then.Picture == "ward/dark" && Ward.End(e2) == WardEnd.Ended);
    }

    /// <summary>It is talked about at breakfast by everybody, and it is written down: the account, the last card, and what became of him.</summary>
    static void Told()
    {
        var bad = new List<string>();
        foreach (string end in Ends)
            foreach (bool dark in new[] { false, true })
            {
                string[] flags = { "ward_met", "ward_done", end };
                var s = dark ? DarkTests.Out(Ward.Mission, "finish", flags) : At(flags);
                foreach (var c in s.Living.Where(c => !c.IsCommander))
                    foreach (string l in CrewVoices.LinesFor(c.Id, "ward"))
                        if (s.Fill(l, c) is var said && (said.Contains('{') || dark && Silence.Speaks(said) || said.Length is > 0 and < 30)) bad.Add($"{end} {c.Id}: {said}");
                if (s.Living.Any(c => !c.IsCommander && CrewVoices.LinesFor(c.Id, "ward").All(l => s.Fill(l, c).Trim() == ""))) bad.Add($"{end}: somebody has nothing to say");
                s.March.Done.Add(Ward.Mission);
                if (!Account.Circles(s).Any(l => l.StartsWith("VII ") && (l.Contains("urgeon") || l.Contains("Medical Post") || l.Contains("frost")))) bad.Add($"{end}: not in the account");
                if (end != "ward_left" && !TankSim.Afterwords.Any(a => a.requires.Contains(end) && Conditions.All(a.requires, s))) bad.Add($"{end}: nothing on the last card");
            }
        Check("ward: at breakfast, in the account and on the last card each outcome is told as what it was", bad.Count == 0, string.Join("; ", bad.Take(5)));
        string State(params string[] f) => Survivors.State(At(f), Survivors.Of("lascelles"));
        Check("ward: what became of the surgeon can be asked for", State() == "unmet" && State("ward_met") == "met" && State("ward_met", "ward_freed") == "left" && State("ward_met", "ward_ended") == "lost");
        var p = At("ward_met"); Card(p, "ward_porters").Options[0].Apply();
        var q = DarkTests.Out(Ward.Mission); Card(q, "ward_porters").Options[0].Apply();
        Check("ward: Command's paper is kept as proof; a dark hull has it without a denial beside it", p.Story.Has("proof_ward") && p.Story.Dossier.First(d => d.Id == "ward_paper").Claim != "" && q.Story.Dossier.First(d => d.Id == "ward_paper").Claim == "");
    }
}
