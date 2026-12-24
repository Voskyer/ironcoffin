using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>The narrative systems, played without a scene: Steward discovery and escalation, order follow-ups, Trust against Defy,
/// the hatch, end states, and what the crew say over many days.</summary>
public static class StoryTests
{
    static OrderReply Obey(Directive _) => OrderReply.Obey;
    static OrderReply Defy(Directive _) => OrderReply.Defy;

    public static void Run()
    {
        Language();
        Discovery();
        Escalation();
        FollowUps();
        Branches();
        HatchNeverTraps();
        Voices();
        Endings();
    }

    static void Language()
    {
        var r = new StoryRig(11, "volkova");
        var s = r.Sim;
        s.Day = 12; s.Compliance = 55f;
        Check("data language: number, flag, track and crew tests", Conditions.Met("compliance>=50", s) && !Conditions.Met("compliance<50", s) && Conditions.Met("!nope", s)
            && Conditions.Met("track:undecided", s) && Conditions.Met("alive:okafor", s) && Conditions.Met("lost:volkova", s) && Conditions.Met("abandoned", s)
            && Conditions.Met("stewards_asleep", s) && Conditions.Met("belief:Shoot first", s, r.Who("brandt")) && !Conditions.Met("belief:Shoot first", s, r.Who("reyes")));
        Check("data language: names and numbers are filled into text", s.Fill("{long_day} {abandoned_last} {crew}") == "3,662 Volkova 10" && !s.Fill("{survivor}{expendable}{rival_a}").Contains('{'));
        var e = (Godot.Collections.Dictionary)Json.ParseString(
            "{\"compliance\":-5,\"alignment\":-30,\"rations\":2,\"flags\":[\"proof_x\"],\"schedule\":[{\"id\":\"supply_drop_small\",\"days\":2}],\"friction\":{\"okafor|reyes\":30}," +
            "\"who\":{\"tanaka\":{\"trust\":10}},\"crew\":{\"stress\":5},\"record\":{\"kind\":\"LOG\",\"id\":\"x\",\"source\":\"s\",\"title\":\"t\",\"text\":\"day {day}\",\"claim\":\"c\",\"note\":\"n\"}}");
        float trust = r.Who("tanaka").Trust, rations = s.Rations;
        Effects.Apply(s, e);
        Check("data language: effects move stores, people, flags, the schedule and the dossier", s.Compliance == 50f && s.Rations == rations + 2f && s.Story.Has("proof_x")
            && s.Story.Proofs == 1 && s.Story.Due.Contains(("supply_drop_small", 14)) && s.Story.FrictionOf("reyes", "okafor") == 30f && r.Who("tanaka").Trust > trust + 9f
            && s.Story.Dossier.Any(d => d.Id == "x" && d.Text == "day 12"));
        Check("alignment: a big shift changes the track, and the crew take sides", s.Story.Track == Track.Defiant && r.Who("okafor").Trust < r.Who("brandt").Trust);
    }

    // ---------- 1. Surprise Stewards ----------
    static void Discovery()
    {
        var r = new StoryRig(21);
        var s = r.Sim;
        Check("stewards: start switched off, undiscovered, and absent from the active crew",
            s.Stewards.Count == 2 && s.Stewards.All(x => x.Deactivated && x.Inert) && !s.StewardsKnown && s.Story.Stage == StewardStage.Offline && s.StewardState == "OFFLINE");
        r.Morning(Obey);
        Check("stewards: nobody mentions them before they are found", r.Said.All(l => !l.topic.StartsWith("golems") && l.topic != "steward"));
        var card = StoryData.Card(s, StoryData.Event("bay_discovery"));
        Check("discovery: the bay card offers ACTIVATE, LEAVE DORMANT and CONFRONT A.E.G.I.S.",
            card.Options.Count == 3 && card.Options.All(o => o.Enabled) && card.Options[2].Label.Contains("A.E.G.I.S."));
        var shown = r.Play(card, 2);
        Check("discovery: confronting A.E.G.I.S. is tracked and it owes an answer", shown.Count == 2 && r.Cycle.Phase == DayPhase.Planning && s.StewardsKnown
            && s.Story.Has("confronted_aegis") && s.Story.Has("stewards_left_dormant") && s.Story.Stage == StewardStage.Offline && s.Story.Due.Any(d => d.id == "S-3"));
        r.Night();
        r.Morning(Obey);
        var today = r.Said.Where(l => l.day == s.Day).ToList();
        Check("discovery: next morning every surviving crewmate reacts, each in their own words",
            today.Count == 10 && today.All(l => l.topic == "golems_found" && l.text.Length > 20) && today.Select(l => l.text).Distinct().Count() == 10
            && r.Cycle.Briefing.Thought.Length > 20, string.Join(" | ", today.Select(l => l.who + ":" + l.topic)));
        Check("discovery: A.E.G.I.S. replies to the confrontation with a follow-up order", r.Orders.Last() == "S-3" && s.Story.Has("proof_manifest"));
        r.Play(StoryData.Card(s, StoryData.Event("bay_inspect")), 0);
        Check("discovery: the Commander can wake them from the bay", s.Story.Stage == StewardStage.Docile && s.Stewards.All(x => !x.Deactivated) && s.Story.Has("stewards_activated"));
        r.Play(StoryData.Card(s, StoryData.Event("bay_inspect")), 1);
        Check("discovery: or switch them off again", s.Story.Stage == StewardStage.Offline && s.Stewards.All(x => x.Deactivated));

        var o = StoryRig.Scripted(22, "S-0");
        Check("discovery: an early A.E.G.I.S. order discloses them instead", o.Aegis.Pending?.Id == "S-0");
        o.Morning(Obey);
        Check("discovery: obeying it wakes them, and breakfast is the reaction", o.Sim.Story.Stage == StewardStage.Docile && o.Sim.Story.Has("stewards_by_order")
            && o.Said.Count == 10 && o.Said.All(l => l.topic == "golems_found"));
    }

    // ---------- Steward escalation ----------
    static void Escalation()
    {
        var r = new StoryRig(31);
        var s = r.Sim;
        r.Morning(Obey);
        s.ActivateStewards();
        var seen = new List<StewardStage>();
        void Mornings(float compliance, int n) { for (int i = 0; i < n; i++) { s.Compliance = compliance; s.Story.Pressure = 0f; s.StewardMorning(); seen.Add(s.Story.Stage); } }
        Mornings(45f, 1); Mornings(39f, 1); Mornings(29f, 1); Mornings(19f, 1);
        Check("escalation: docile at 40+, logging below 40, interfering below 30, lockdown below 20",
            seen.SequenceEqual(new[] { StewardStage.Docile, StewardStage.Logging, StewardStage.Interfering, StewardStage.Lockdown }), string.Join(",", seen));
        Check("escalation: lockdown seals one station, and the Commander is no longer obeyed", s.Story.Locked.Count == 1 && !s.StewardsObeyCommander && s.StewardState == "ROGUE");
        string sealedId = s.Story.Locked.First();
        Check("escalation: a sealed station counts as unmanned", !TankSim.Lockable.Where(id => id == sealedId).Any(id => s.Staffed(id)));
        r.Play(StoryData.Card(s, StoryData.Event("bulkhead_sealed")), 0);
        Check("escalation: a sealed bulkhead can be cut open the same day", s.Story.Locked.Count == 0);
        seen.Clear();
        s.Compliance = 5f; s.Story.Stage = StewardStage.Docile;
        Mornings(5f, 3);
        Check("escalation: one step a day, never a jump", seen.SequenceEqual(new[] { StewardStage.Logging, StewardStage.Interfering, StewardStage.Lockdown }), string.Join(",", seen));
        seen.Clear();
        Mornings(90f, 3);
        Check("escalation: winning Compliance back calms them one step a day", seen.SequenceEqual(new[] { StewardStage.Interfering, StewardStage.Logging, StewardStage.Docile }));
        float before = s.Rations + s.Water + s.Coolant - s.Heat;
        s.Story.Stage = StewardStage.Logging;
        var said = new List<string>();
        for (int i = 0; i < 6; i++) { s.Compliance = 25f; s.Story.Pressure = 0f; said.AddRange(s.StewardMorning()); }
        Check("escalation: interfering Stewards meddle with rations, water, coolant or the core", s.Story.Stage == StewardStage.Interfering && said.Count >= 6 && s.Rations + s.Water + s.Coolant - s.Heat < before);
        s.Compliance = 70f; s.Story.Stage = StewardStage.Docile; s.Story.Pressure = 35f;
        s.StewardMorning();
        Check("escalation: pressure from defiant acts counts against Compliance", s.Story.Stage == StewardStage.Logging && s.Story.Pressure == 33f);
        s.CutStewardLink();
        Mornings(0f, 2);
        Check("escalation: with the control line cut they answer to the Commander for good", s.Story.Stage == StewardStage.Docile && s.StewardsObeyCommander && s.Story.Has("steward_link_cut"));

        var d = new StoryRig(32);
        d.Sim.Compliance = 10f; d.Sim.Day = 3;
        var quiet = d.Sim.StewardMorning();
        d.Sim.Day = 4;
        var woke = d.Sim.StewardMorning();
        Check("escalation: left dormant, A.E.G.I.S. starts them itself once it stops trusting the Commander (day 4+)", quiet.Count == 0 && woke.Count == 1
            && woke[0].Contains("REMOTE START") && d.Sim.Story.Stage == StewardStage.Logging && d.Sim.StewardsKnown && d.Sim.Story.Has("stewards_remote_started"));
    }

    // ---------- Order follow-ups ----------
    static void FollowUps()
    {
        var r = StoryRig.Scripted(41, "44-HATCH");
        var s = r.Sim;
        r.Cycle.StoryChance = 0f; r.Cycle.BroadcastChance = 0f; s.ContactChance = 0f;
        r.Day(Defy);                                    // day 1: 44-HATCH defied -> 44-ECHO in 2 days
        Check("follow-up: a reply sets its tracked flag and files the order in the dossier",
            s.Story.Has("defied_44_hatch") && !s.Story.Has("obeyed_44_hatch") && s.Story.Dossier.Any(d => d.Kind == "ORDER" && d.Id == "44-HATCH" && d.Note.Contains("DEFIED")));
        float rations = s.Rations;
        r.Day(Obey);                                    // day 2: 7-ALPHA obeyed -> supply drop in 3 days
        Check("follow-up: the fixed day-1 order is still sent when its day was taken", r.Orders[1] == "7-ALPHA" && s.Story.Has("obeyed_7_alpha"));
        Check("follow-up: 44-ECHO arrives two days after 44-HATCH was defied", s.Day == 3 && r.Aegis.Pending?.Id == "44-ECHO");
        r.Day(o => OrderReply.Defer);
        Check("follow-up: a deferred order comes back, flagged, and cannot be deferred twice", r.Aegis.Pending?.Id == "44-ECHO" && s.Story.Has("deferred_44_echo") && !r.Aegis.CanDefer);
        r.Day(Obey);                                    // day 4: 44-ECHO obeyed -> 44-LEDGER in 3 days
        Check("follow-up: the supply drop promised by 7-ALPHA lands on day 5", s.Day == 5 && r.Aegis.Traffic.Any(l => l.StartsWith("SUPPLY CHUTE")), string.Join(" / ", r.Aegis.Traffic));
        r.Day(Obey); r.Day(Obey);
        Check("follow-up: chains run three deep (44-HATCH -> 44-ECHO -> 44-LEDGER)", s.Day == 7 && r.Aegis.Pending?.Id == "44-LEDGER", r.Aegis.Pending?.Id ?? "none");
        Check("follow-up: no order is ever sent twice", r.Orders.Where(o => o != "44-ECHO").Distinct().Count() == r.Orders.Count(o => o != "44-ECHO"), string.Join(",", r.Orders));

        var w = new StoryRig(42);
        w.Cycle.StoryChance = 0f; w.Cycle.BroadcastChance = 0f; w.Sim.ContactChance = 0f;
        w.Day(Defy);                                    // day 1: 7-ALPHA defied -> the pantry locks itself in 2 days
        w.Day(Obey); w.Day(Obey);
        Check("follow-up: defying 7-ALPHA brings a decision card two days later", w.Cards.Contains("THE PANTRY LOCK"), string.Join(",", w.Cards));
    }

    // ---------- 4. Trust against Defy ----------
    static void Branches()
    {
        var loyal = new StoryRig(51, "volkova");
        var rebel = new StoryRig(51, "volkova");
        for (int day = 0; day < 14; day++)
        {
            if (!loyal.Over) loyal.Day(Obey);
            if (!rebel.Over) rebel.Day(Defy);
        }
        StoryState a = loyal.Sim.Story, b = rebel.Sim.Story;
        string Sum(StoryRig r) => $"day {r.Sim.Day} {r.Sim.Story.TrackLabel} align {r.Sim.Story.Alignment:0} comp {r.Sim.Compliance:0} crew {r.Sim.Living.Count()} hull {r.Sim.Hull:0} " +
                                  $"food {r.Sim.Rations:0.#} stewards {r.Sim.StewardState} proofs {r.Sim.Story.Proofs} orders {string.Join(",", r.Orders)}";
        GD.Print("  obey-all : " + Sum(loyal));
        GD.Print("  defy-all : " + Sum(rebel));
        Check("branches: fourteen days of pure obedience is survivable", !loyal.Over && loyal.Sim.Day >= 15 && loyal.Sim.Living.Count() >= 3, Sum(loyal));
        Check("branches: fourteen days of pure defiance is survivable too", !rebel.Over && rebel.Sim.Day >= 15 && rebel.Sim.Living.Count() >= 3, Sum(rebel));
        Check("branches: the two runs end on opposite tracks", a.Track == Track.System && b.Track == Track.Defiant && loyal.Sim.Compliance > rebel.Sim.Compliance + 30f);
        Check("branches: they are sent different orders", loyal.Orders.Except(rebel.Orders).Count() >= 3 && rebel.Orders.Except(loyal.Orders).Count() >= 3);
        Check("branches: the Stewards take opposite stances", loyal.Sim.Story.Stage <= StewardStage.Docile && rebel.Sim.Story.Stage >= StewardStage.Interfering,
            $"{loyal.Sim.StewardState} / {rebel.Sim.StewardState}");
        Check("branches: loyalties split by belief", loyal.Who("okafor").Trust > rebel.Who("okafor").Trust && rebel.Sim.Living.Any(c => c.Belief == "Every life counts" || c.Belief == "Shoot first"));
        Check("branches: proof that A.E.G.I.S. lies can be found on the defiant road, and each run is marked by ten or more answers", b.Proofs >= 2
            && a.Flags.Count(f => f.StartsWith("obeyed_")) >= 10 && b.Flags.Count(f => f.StartsWith("defied_")) >= 10, $"{a.Proofs} / {b.Proofs}");
        Check("branches: the dossiers tell different stories", a.Dossier.Select(d => d.Note).Intersect(b.Dossier.Select(d => d.Note)).Count() < a.Dossier.Count / 2);
        Check("branches: both runs reach an end-state flag without the game ending", a.Flags.Any(f => f.StartsWith("end_")) || b.Flags.Any(f => f.StartsWith("end_")),
            string.Join(",", a.Flags.Concat(b.Flags).Where(f => f.StartsWith("end_"))));
    }

    // ---------- 3. The forbidden hatch ----------
    static void HatchNeverTraps()
    {
        var r = new StoryRig(61, "tanaka");
        var s = r.Sim;
        r.Cycle.StoryChance = 0f; r.Cycle.BroadcastChance = 0f; s.ContactChance = 0f;
        var seen = new List<string>();
        int opened = 0;
        for (int day = 0; day < 12 && !r.Over; day++)
        {
            r.Morning(Obey);
            float comp = s.Compliance, cold = s.Cold;
            bool could = r.Hatch.Refusal == "";
            var shown = r.Play(r.Hatch.Approach(), 1, 0, 0);
            if (could && shown.Count >= 3) { opened++; seen.Add(shown[2]); }
            if (day == 0)
            {
                Check("hatch: approach, a clear confirmation, then the opening", shown.Count >= 3 && shown[0].Contains("HULL HATCH") && shown[1] == "ARE YOU CERTAIN, COMMANDER?", string.Join(" > ", shown));
                Check("hatch: opening it costs Compliance, lets the cold in and angers the Stewards",
                    s.Compliance <= comp - HullHatch.ComplianceCost + 0.01f && s.Cold >= cold + 1f && s.Story.Pressure >= HullHatch.PressureCost && s.Story.Has("hatch_opened"));
                Check("hatch: the opening is filed as WHAT YOU SAW against what A.E.G.I.S. claims", s.Story.Dossier.Any(d => d.Kind == "HATCH" && d.Claim != "" && d.Note != ""));
                Check("hatch: once a day", r.Hatch.Refusal != "" && !r.Hatch.Approach().Options[1].Enabled);
                Check("hatch: planning carries on afterwards", r.Cycle.Phase == DayPhase.Planning);
            }
            r.Night();
            if (day == 0) Check("hatch: A.E.G.I.S. demands a name the next morning (44-BREACH)", r.Aegis.Pending?.Id == "44-BREACH");
        }
        Check("hatch: opened day after day, it never ends the run or blocks the day", !r.Over && s.Day == 13 && opened >= 8 && s.Hull >= 5f, $"day {s.Day}, opened {opened}, hull {s.Hull:0}");
        Check("hatch: what is outside keeps changing, and one find brings a crewmate home",
            seen.Distinct().Count() >= 6 && s.Story.Has("rescued_someone") && s.Living.Any(c => c.Id == "tanaka"), string.Join(" | ", seen));
        Check("hatch: the air outside is proof against the order that forbids it", s.Story.Has("proof_air"));
        s.Hull = 12f; r.Hatch.OpenedDay = 0;
        Check("hatch: refused only when the hull could not take it", r.Hatch.Refusal != "" && r.Hatch.Approach().Options[0].Enabled && r.Hatch.Approach().Options[2].Enabled);
    }

    // ---------- 7. Voices over many days ----------
    static void Voices()
    {
        var r = new StoryRig(71, "brandt");
        for (int day = 0; day < 10 && !r.Over; day++) r.Day(day % 3 == 1 ? Defy : Obey, day % 2);
        var said = r.Said;
        Check("voices: everyone aboard speaks every morning for ten days", said.Count >= 36 && said.GroupBy(l => l.day).All(g => g.Select(l => l.who).Distinct().Count() == g.Count()), $"{said.Count} lines");
        Check("voices: every line is real text with every name filled in", said.All(l => l.text.Length > 12 && !l.text.Contains('{') && l.text != "..."));
        int repeats = said.GroupBy(l => l.who).Sum(g => g.OrderBy(l => l.day).Zip(g.OrderBy(l => l.day).Skip(1), (x, y) => x.text == y.text ? 1 : 0).Sum());
        Check("voices: nobody says the same thing two mornings running", repeats == 0);
        var topics = said.Select(l => l.topic).Distinct().ToList();
        Check("voices: the talk moves with events (needs, orders, requests, the Stewards, the lost)", topics.Count >= 8 && said.Select(l => l.text).Distinct().Count() >= said.Count * 0.85f,
            $"{topics.Count} topics, {said.Select(l => l.text).Distinct().Count()}/{said.Count} distinct: {string.Join(",", topics)}");
        Check("voices: personal requests come up and are asked once", said.Count(l => l.topic.StartsWith(Briefing.AskPrefix)) >= 4
            && r.Sim.Story.Flags.Count(f => f.StartsWith("asked_")) >= 2);
        var each = CrewVoices.Voices.Values.Where(v => v.Id != "hale").ToList();
        Check("voices: each crewmate's abandoned broadcasts turn from pleading to rage to paranoia", each.All(v => new[] { 1, 5, 9 }.Select(d => CrewVoices.Abandoned(v.Id, d, 0)).Distinct().Count() == 3)
            && CrewVoices.StageOn(2) == "pleading" && CrewVoices.StageOn(5) == "rage" && CrewVoices.StageOn(8) == "paranoia");
        r.Sim.Story.LostId = "brandt";
        var card = r.Aegis.MaybeBroadcast(1f);
        Check("voices: a live broadcast names the lost crewmate and offers a choice", card != null && card.Title == "ABANDONED CREW BROADCAST" && card.Options.Count >= 3 && !card.Body.Contains('{'));
    }

    // ---------- End states ----------
    static void Endings()
    {
        var r = new StoryRig(81);
        var s = r.Sim;
        r.Day(Obey);
        Check("end states: none is reached by default", !s.Story.Flags.Any(f => f.StartsWith("end_")) && r.Aegis.Epilogue() == "");
        for (int n = 0; n < 20; n++) s.Story.Flags.Add("proof_" + n);
        s.Day = 12; // v0.30: the dossier is an ending once it is thick, and not in the first days
        r.Day(Defy);
        Check("end states: twenty proofs make THE DOSSIER an end state: flagged, filed, and the run goes on",
            s.Story.Has("end_witness") && s.Story.Dossier.Any(d => d.Kind == "OUTCOME" && d.Id == "witness") && r.Cycle.Phase == DayPhase.Morning && !r.Over);
        Check("end states: it supplies the epilogue if the tank is lost", r.Aegis.Epilogue().Contains("dossier"));
    }
}
