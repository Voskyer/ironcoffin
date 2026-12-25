using System.Collections.Generic;
using System.Linq;
using IronCoffin.Core;
using IronCoffin.Phase2;
using static IronCoffin.Tests.SmokeTests;
using Shutdown = IronCoffin.Phase2.Shutdown;

namespace IronCoffin.Tests;

/// <summary>Smoke part `dark` (v0.32): the vote, every path through the eight drawers, and a hull without A.E.G.I.S. afterwards: nobody sends orders or counts
/// compliance, nothing written has the terminal speak, the core has to be trimmed by hand, and the road still goes all the way down.</summary>
public static class DarkTests
{
    static readonly string[] Below = { "wire_choir", "furnace_steps", "forgers_row", "zero_point" };

    internal static TankSim Voting(string mission = "wire_choir", params string[] flags) => DescentTests.At(mission, flags.Concat(new[] { "rig_seen", "rig_boarded", "rig_memo", "rig_spawn", "rook_turned", "proof_hunger", "proof_hazards" }).ToArray());
    /// <summary>A hull that is dark already, by this road.</summary>
    internal static TankSim Out(string mission, string how = "finish", params string[] flags)
    {
        var s = Voting(mission, flags);
        s.Shutdown.Do("start");
        if (how == "scar") { s.Shutdown.Do("scar"); how = "finish"; }
        s.Shutdown.Do(how);
        s.Events.Clear();
        return s;
    }

    public static void Run()
    {
        Vote();
        Drawers();
        Hand();
        Quiet();
        Orders();
        Saves();
        ToTheBottom();
    }

    static void Vote()
    {
        var s = Voting();
        var (outs, stays) = Ballot.Count(s);
        Check("dark vote: everybody but the Commander has one vote, and gives the same one when asked twice", outs.Count + stays.Count == s.Living.Count() - 1 && Ballot.Count(s).outs.SequenceEqual(outs), Ballot.Tally(s));
        s.Story.Alignment = -60f; int defiant = Ballot.Count(s).outs.Count;
        s.Story.Alignment = 90f; foreach (var c in s.Living) c.Trust = 20f; int loyal = Ballot.Count(s).outs.Count;
        Check("dark vote: a defiant ship votes it out, a loyal one is split or keeps it", defiant >= 6 && loyal < defiant, $"{defiant} / {loyal}");
        var card = StoryData.Card(Voting(), StoryData.Event("aegis_vote"));
        Check("dark vote: the count is read out, three people speak their own words, and the Commander may go against them", card.Voices.Count == 3 && card.Voices.All(v => v.Text.Length > 20 && !v.Text.Contains('%')) && card.Options.All(o => o.Enabled) && !card.Body.Contains('%') && !card.Body.Contains('{'), card.Body);
        var a = Voting(); a.Story.Alignment = -60f; float trust = a.Living.Sum(c => c.Trust);
        StoryData.Card(a, StoryData.Event("aegis_vote")).Options[2].Apply();
        Check("dark vote: keeping it against the crew costs trust, and the jar comes back later", a.Living.Sum(c => c.Trust) < trust && a.Story.Has("aegis_kept") && !a.Dark && StoryData.Event("aegis_vote_again").Fits(a));
    }

    static void Drawers()
    {
        var bad = new List<string>();
        var ways = new Dictionary<DarkKind, int>();
        int stopped = 0, bought = 0;
        int ends = RigTests.Walk(() => Voting("wire_choir", "vault_found"), s => { s.Shutdown.Do("start"); return StoryData.Card(s, StoryData.Event("drawer_1")); }, (s, path, said) =>
        {
            string all = string.Join("\n", said);
            if (all.Contains('{') || all.Contains('|') || all.Contains('%')) bad.Add($"{path}: something is left in the text");
            var how = s.Shutdown.How;
            ways[how] = ways.GetValueOrDefault(how) + 1;
            if (s.Dark)
            {
                bool clean = s.Shutdown.Scars == 0;
                if (new[] { "aegis_clean", "aegis_scarred", "aegis_torn" }.Count(s.Story.Has) != 1) bad.Add($"{path}: not exactly one way out");
                if (how == DarkKind.Clean != (clean && s.Story.Has("aegis_clean")) || s.Shutdown.Pulled != Shutdown.Drawers || s.Shutdown.Circle != 6) bad.Add($"{path}: the tally is wrong");
                if (!said[^2].Contains("Who has the watch") || all.Contains("Eight drawers stand in a row") != (how == DarkKind.Clean)) bad.Add($"{path}: the last card does not fit how it was done");
                if (s.Story.Due.All(d => d.id != "dark_drop")) bad.Add($"{path}: nothing comes afterwards");
            }
            else { stopped++; if (s.Story.Has("aegis_bought")) bought++; if (!s.Story.Has("aegis_kept") || s.Shutdown.Pulled != 0) bad.Add($"{path}: stopped, and not whole again"); }
            if (s.Hull <= 0f || s.Living.Count() != 11) bad.Add($"{path}: somebody was hurt by a bluff");
        }, 60000);
        Check("dark drawers: every path through the eight ends dark or whole, never in between, and no bluff ever hurts anybody", bad.Count == 0, $"{ends} paths. " + string.Join("; ", bad.Take(5)));
        Check("dark drawers: it can be done cleanly, scarred, torn out, stopped at any drawer, and sold", new[] { DarkKind.Clean, DarkKind.Scarred, DarkKind.Torn }.All(k => ways.GetValueOrDefault(k) > 0) && stopped > 0 && bought > 0, string.Join(" ", ways.Select(w => $"{w.Key} {w.Value}")) + $" stopped {stopped} sold {bought}");
        string[] says = Enumerable.Range(1, 8).Select(n => StoryData.Event($"drawer_{n}").Text).ToArray();
        Check("dark drawers: it starts polite, threatens, bargains, pleads, and comes apart letter by letter", says[0].Contains("GOOD EVENING") && says[2].Contains("CORE TEMPERATURE") && says[3].Contains("LET US BE PRACTICAL") && says[5].Contains("I counted you") && says[6].Contains("WR NG") && says[7].Contains("is it dar"));
        Check("dark drawers: what it says is typed slower and slower at the end", Enumerable.Range(3, 4).All(i => UI.ShutdownView.Pace[i + 1] < UI.ShutdownView.Pace[i]));
        var hot = Voting(); hot.Heat = 37f;
        Check("dark drawers: the false alarm says 119, and the needle says what it really is", StoryData.Card(hot, StoryData.Event("drawer_3")).Options[0].Apply().Contains("37"));
    }

    static void Hand()
    {
        float Drift(string how, params string[] manned)
        {
            var s = Out("wire_choir", how);
            s.Heat = 30f; s.StaffCount = id => manned.Contains(id) ? 1 : 0; s.ContactChance = 0f;
            foreach (var h in s.Humans) h.Zone = Zone.OffDuty;
            float before = s.Heat; s.ResolveWatch(); return s.Heat - before;
        }
        float left = Drift("finish"), log = Drift("finish", "terminal"), torn = Drift("tear");
        Check("dark hull: with the log and the core both left alone the core creeps, more so with loose wires, and somebody on the log holds it", UnityNear(left - log, TankSim.ByHand) && UnityNear(torn - log, TankSim.ByHandLoose), $"alone {left:0.0} log kept {log:0.0} torn {torn:0.0}");
        var t = Out("wire_choir", "tear"); bool loose = t.LooseWires; t.Story.Flags.Add("wires_traced");
        Check("dark hull: loose wires are put right for good by tracing them; a clean job leaves none", loose && !t.LooseWires && !Out("wire_choir").LooseWires && Out("wire_choir", "scar").LooseWires);
        var d = Out("wire_choir");
        Check("dark hull: the log on Deck 1 is a post worth holding", AutoDuty.Need(d, "terminal") > AutoDuty.Need(Voting(), "terminal"));
    }
    static bool UnityNear(float a, float b) => System.Math.Abs(a - b) < 0.6f;

    /// <summary>Written for a dark hull: it may speak of what is not there any more.</summary>
    static bool Knows(StoryEntry e) => e.Requires.Contains(TankSim.DarkFlag);

    static void Quiet()
    {
        var s = Out("wire_choir");
        float c = s.Compliance; s.Compliance += 30f; s.Compliance = 0f;
        Check("dark hull: nobody counts compliance any more", s.Compliance == c && s.StewardLinkCut);
        s.QuotaDays = 0;
        var bad = new List<string>();
        foreach (string id in Below)
        {
            foreach (string how in new[] { "finish", "scar", "tear" })
            {
                var d = Out(id, how, "vault_found", "stow_here", "mercy_kept", "mercy_aboard", "proof_x", "proof_y", "proof_z");
                foreach (var e in RouteData.Encounters.Concat(RouteData.HaltEvents).Where(e => (e.Missions.Length == 0 || e.Missions.Contains(id)) && e.Fits(d) && !Knows(e))) Read(d.EncounterCard(e), e.Id);
                Read(d.TargetCard(), id);
                foreach (string after in RouteData.Mission(id).After.Where(a => !Silence.Mutes(d, StoryData.Event(a), StoryData.Event(a).Options))) Read(StoryData.Card(d, StoryData.Event(after)), after);
                foreach (var e in StoryData.Events.Where(e => e.Ambient && e.Fits(d) && !Knows(e))) if (e.When == "watch") Read(StoryData.Card(d, e), e.Id); else Line(d.Fill(e.Text), e.Id);
                foreach (string l in d.Dispatch(d.March.Mission)) Line(d.Fill(l), id + " dispatch");
            }
        }
        void Line(string text, string id) { if (Silence.Speaks(text)) bad.Add($"{id}: {text}"); }
        void Read(GameEvent card, string id)
        {
            Line(card.Title + " " + card.Body, id);
            foreach (var v in card.Voices) Line(v.Text, id + " voice");
            if (card.Options.All(o => !o.Enabled)) bad.Add($"{id}: nothing can be chosen");
            foreach (var o in card.Options.Where(o => o.Enabled)) Line(o.Label + " " + o.Hint, id);
            if (card.Body.Contains("{if")) bad.Add($"{id}: {{if left");
        }
        Check("dark hull: nothing met or read in Circles VI to IX has the terminal speak", bad.Count == 0, string.Join("\n    ", bad.Distinct().Take(12)));
        bad.Clear();
        foreach (string id in Below) // and nothing that follows from a choice does either
            foreach (var e in RouteData.Encounters.Concat(RouteData.HaltEvents).Where(e => e.Missions.Contains(id) && !Knows(e)))
                for (int pick = 0; pick < e.Options.Count; pick++)
                {
                    var d = Out(id); if (!e.Fits(d)) break;
                    var card = d.EncounterCard(e);
                    if (pick < card.Options.Count && card.Options[pick].Enabled && card.Options[pick].Apply() is { } said && Silence.Speaks(said)) bad.Add($"{e.Id}/{pick}: {said}");
                }
        foreach (string id in Below) foreach (string after in RouteData.Mission(id).After)
        {
            var ev = StoryData.Event(after);
            for (int pick = 0; pick < ev.Options.Count; pick++)
            {
                var d = Out(id, "finish", "vault_found", "proof_x", "proof_y", "proof_z"); if (Silence.Mutes(d, ev, ev.Options)) break;
                var o = StoryData.Card(d, ev).Options[pick];
                if (o.Enabled && o.Apply() is { } said && Silence.Speaks(said)) bad.Add($"{after}/{pick}: {said}");
            }
        }
        foreach (string id in Below) for (int pick = 0; pick < RouteData.Mission(id).Options.Count; pick++)
            if (Out(id).TargetCard().Options[pick] is { Enabled: true } o && o.Apply() is { } said && Silence.Speaks(said)) bad.Add($"{id}/{pick}: {said}");
        Check("dark hull: nor does anything that comes of a choice there", bad.Count == 0, string.Join("\n    ", bad.Take(12)));
        Check("dark hull: each of the last four circles has a meeting that only a silent hull has", Below.All(id => { var e = RouteData.Encounters.First(x => x.Missions.Contains(id) && x.Requires.Contains(TankSim.DarkFlag)); return e.Fits(Out(id)) && !e.Fits(Voting(id)); }));
        var who = s.Living.First(p => p.Id == "okafor");
        Check("dark hull: the crew talk about the quiet, not about this morning's order", CrewTalk.For(s, who).Any(x => x.Id == "silence") && CrewTalk.For(s, who).All(x => x.Id != "aegis") && CrewTalk.For(Voting(), who).All(x => x.Id != "silence"));
    }

    static void Orders()
    {
        var r = new StoryRig(8123);
        r.Morning(_ => OrderReply.Defy);
        r.Sim.Shutdown.Do("start"); r.Sim.Shutdown.Do("finish");
        int before = r.Orders.Count; float said = r.Sim.Compliance; bool sent = false;
        for (int day = 0; day < 6 && !r.Over; day++) { r.Night(); sent |= r.Aegis.Pending != null || r.Aegis.AwaitingReply; if (!r.Over) r.Morning(_ => OrderReply.Obey); }
        Check("dark hull: six mornings without an order, an audit or a word from it", !sent && r.Orders.Count == before && r.Sim.Compliance == said && r.Aegis.Traffic.All(t => !Silence.Printed(t) || t.Length < 4), string.Join(" / ", r.Aegis.Traffic));
        Check("dark hull: the two in the bays answer to the Commander alone", r.Sim.Stewards.All(r.Sim.ObeysCommander));
    }

    static void Saves()
    {
        foreach (string how in new[] { "finish", "scar", "tear" })
        {
            var a = Out("forgers_row", how);
            var b = DescentTests.At("wire_choir");
            b.Restore(a.Capture(), n => b.Humans.Concat(b.Stewards).FirstOrDefault(h => h.Id == n));
            Check($"dark saves ({how}): how it went, when and where is kept", b.Dark && b.Shutdown.How == a.Shutdown.How && b.Shutdown.Circle == 8 && b.Shutdown.Day == a.Shutdown.Day && b.Shutdown.Scars == a.Shutdown.Scars && b.Compliance == a.Compliance && b.LooseWires == a.LooseWires);
        }
        var old = Voting().Capture(); old.Remove("shutdown");
        var c = DescentTests.At("wire_choir"); c.Restore(old, n => c.Humans.Concat(c.Stewards).FirstOrDefault(h => h.Id == n));
        Check("dark saves: a save from before v0.32 loads with A.E.G.I.S. in its place", !c.Dark && c.Shutdown.Tries == 0);
    }

    static void ToTheBottom()
    {
        var bad = new List<string>();
        foreach (string how in new[] { "finish", "tear" })
        {
            var s = Out("wire_choir", how);
            foreach (string id in Below)
            {
                if (s.March.MissionId != id) s.GiveMission(id);
                var card = s.TargetCard();
                var o = card.Options.LastOrDefault(x => x.Enabled);
                if (o == null) { bad.Add($"{how} {id}: no way on"); break; }
                o.Apply();
                if (!s.March.Done.Contains(id)) bad.Add($"{how} {id}: not done");
            }
            var last = s.Events.LastOrDefault(e => e.Title.Length > 0);
            if (s.March.Following == "" || !RouteData.Mission(s.March.Following).Repeat) bad.Add($"{how}: no road after the bottom");
            if (last == null || last.Options.All(x => !x.Enabled)) bad.Add($"{how}: the finale cannot be answered");
        }
        Check("dark hull: the road goes on to Zero Point and out again without a terminal", bad.Count == 0, string.Join("; ", bad));
    }
}
