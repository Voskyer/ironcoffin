using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>Living-tank checks: breakfast, per-crew shares, care slots, shifts, promises, quota audit, theft, death.</summary>
public static class DailyLifeTests
{
    static void Neutral(CrewMember c)
    {
        c.Hunger = c.Thirst = c.Fatigue = 30f; c.Hygiene = 70f; c.Stress = 20f; c.Health = 100f; c.Trust = 50f; c.Resentment = 0f;
        c.Food = c.Water = Share.Normal; c.Shift = ShiftKind.Day; c.ShoweredToday = false;
    }

    public static void Breakfast(TankScene t)
    {
        var b = t.Cycle.Briefing;
        var crew = t.Sim.Living.Where(c => !c.IsCommander).ToList();
        Check("briefing: every surviving crewmate speaks once", b.Lines.Count == crew.Count && b.Lines.Select(l => l.Who).Distinct().Count() == crew.Count);
        Check("briefing: every line has text and 2-3 replies", b.Lines.All(l => l.Text.Length > 5 && l.Options.Count is >= 2 and <= 4));
        Check("briefing: planning is locked until the huddle ends", !t.Assign(crew[0], t.StationById("radar")) && !t.Cycle.ExecuteShift());
        Step(t.Tick, 40f, () => t.Sim.Living.All(c => !c.IsMoving));
        var seats = t.StationById("dining").Access;
        Check("briefing: crew walk to the dining table on Deck 2", t.Sim.Living.All(c => c.Deck == 1 && seats.Contains(c.Cell)) && t.CurrentDeck == 1);
        var first = b.Current;
        string said = b.Answer(first, 0);
        Check("briefing: a reply is recorded once", first.Answered && said != "" && b.Answer(first, 1) == "" && b.Unanswered == crew.Count - 1);
        while (b.Current != null) b.Answer(b.Current, 0);
        Check("briefing: voices cover every crewmate and topic", CrewVoices.Errors.Count == 0
            && Briefing.Raised.All(k => CrewRoster.Crewmates().All(c => CrewVoices.LinesFor(c.Id, k).Length >= 2)));
    }

    /// <summary>Called during planning, with Okafor and Reyes aboard.</summary>
    public static void Run(TankScene t)
    {
        var sim = t.Sim;
        var boss = t.Crew.First(c => c.IsCommander);
        var okafor = t.Crew.First(c => c.Id == "okafor");
        var reyes = t.Crew.First(c => c.Id == "reyes");
        void Reset(float stores = 20f)
        {
            foreach (var h in sim.Humans) Neutral(h);
            sim.Rations = sim.Water = stores; sim.QuotaDays = 0; sim.Medkits = 2f;
            sim.Promises.Clear(); sim.Care.Clear(); sim.StaffedToday.Clear(); sim.Overnight.Clear();
        }

        // ---- shares ----
        Reset();
        okafor.Food = Share.Extra; reyes.Food = Share.Reduced;
        sim.CloseDay();
        Check("shares: stores drop by the exact per-crew issue", Mathf.IsEqualApprox(sim.Rations, 17f) && Mathf.IsEqualApprox(sim.Water, 17f), $"{sim.Rations}");
        Check("shares: extra feeds, reduced starves", okafor.Hunger < 20f && reyes.Hunger > 40f, $"{okafor.Hunger:0} / {reyes.Hunger:0}");
        Check("shares: favourite gains trust, the shorted one resents it", okafor.Trust > 50f && reyes.Resentment > 5f && reyes.Trust < 50f);
        float mild = reyes.Resentment;
        Reset();
        boss.Food = Share.Extra; reyes.Food = Share.Reduced;
        sim.CloseDay();
        Check("shares: resentment is worse when the Commander ate best", reyes.Resentment > mild, $"{mild:0.#} -> {reyes.Resentment:0.#}");
        Reset();
        foreach (var h in sim.Living) h.Food = Share.Reduced;
        sim.CloseDay();
        Check("shares: equal hardship breeds no resentment", sim.Living.All(h => h.Resentment == 0f && h.Hunger > 40f));
        Reset(1.5f);
        sim.CloseDay();
        Check("shares: empty stores cut every plate, never go negative", sim.Rations == 0f && sim.Water == 0f && sim.Living.All(h => h.Hunger > 40f));

        // ---- quota ----
        Reset();
        sim.QuotaDays = 2;
        float comp = sim.Compliance = 50f;
        sim.CloseDay();
        Check("quota: over-issue is audited (-8 compliance)", Mathf.IsEqualApprox(sim.Compliance, comp - 8f) && sim.QuotaDays == 1);
        reyes.Food = Share.Reduced; okafor.Food = Share.Reduced;
        sim.CloseDay();
        Check("quota: staying within 75% passes the audit and the order expires", Mathf.IsEqualApprox(sim.Compliance, comp - 6f) && sim.QuotaDays == 0);

        // ---- care slots ----
        Reset();
        sim.SetCare(CareKind.Shower, okafor);
        sim.SetCare(CareKind.Shower, reyes);
        Check("care: three shower stalls and two spare rest bunks, one medic", sim.Care.Has(CareKind.Shower, okafor) && sim.Care.Has(CareKind.Shower, reyes) && sim.Care.Left(CareKind.Shower) == 1
            && CareBook.Slots(CareKind.Rest) == 2 && CareBook.Slots(CareKind.Med) == 1);
        sim.SetCare(CareKind.Shower, reyes); sim.SetCare(CareKind.Shower, okafor);
        Check("care: clicking again clears it", sim.Care.Count == 0);
        sim.SetCare(CareKind.Med, okafor); sim.SetCare(CareKind.Med, reyes);
        Check("care: a full slot moves to the next person", sim.Care.Has(CareKind.Med, reyes) && sim.Care.Count == 1);
        sim.Care.Clear();
        reyes.Health = 50f; reyes.Fatigue = 80f;
        sim.SetCare(CareKind.Med, reyes);
        sim.SetCare(CareKind.Rest, reyes);
        sim.CloseDay();
        Check("care: med heals, rest recovers fatigue", reyes.Health >= 80f && reyes.Fatigue <= 45f && sim.Medkits < 2f);

        // ---- shifts and routine ----
        Reset();
        okafor.AssignedStation = "radar";
        Check("shift: DAY works watches 1-2 and sleeps at the end", sim.ActivityFor(okafor, 0) == Activity.Duty && sim.ActivityFor(okafor, 1) == Activity.Duty
            && sim.ActivityFor(okafor, 2) == Activity.Eating && sim.ActivityFor(okafor, 3) == Activity.Sleeping);
        okafor.Shift = ShiftKind.Night;
        Check("shift: NIGHT works watches 3-4", !sim.OnShift(okafor, 0) && sim.OnShift(okafor, 2) && sim.OnShift(okafor, 3));
        okafor.Shift = ShiftKind.Double;
        Check("shift: DOUBLE works all four", Enumerable.Range(0, 4).All(w => sim.OnShift(okafor, w)));
        sim.SetCare(CareKind.Shower, okafor);
        Check("shift: a care slot buys a double shift its last watch off", !sim.OnShift(okafor, 3));
        sim.Care.Clear();

        // ---- a real day through the scene: people work, eat, wash and sleep in the right places ----
        Reset();
        sim.Heat = 30f; sim.Coolant = 50f; sim.Threat.Active = false; sim.SetSilentRunning(false);
        t.Assign(okafor, t.StationById("radar"));
        t.Assign(reyes, t.StationById("reactor"));
        reyes.Hygiene = 20f;
        sim.SetCare(CareKind.Shower, reyes);
        sim.Promises.Add(new Promise { To = reyes, Text = "a shower", Kept = () => reyes.ShoweredToday });
        sim.Promises.Add(new Promise { To = okafor, Text = "the scope manned", Kept = () => sim.StaffedToday.Contains("medbay") });
        var seen = new List<string>();
        void Note() => seen.Add($"{sim.Watch}:{okafor.Deck}{(okafor.OnStation ? "S" : "-")}{okafor.Activity}/{reyes.Deck}{(reyes.OnStation ? "S" : "-")}{reyes.Activity}");
        t.Cycle.WatchSettled += Note;
        TankSmokeTests.ResolveDay(t);
        t.Cycle.WatchSettled -= Note;
        string log = string.Join(" ", seen);
        Check("routine: day shift stands at posts on Decks 1 and 3", seen.Count == 4 && seen[0] == "0:0SDuty/2SDuty" && seen[1] == "1:0SDuty/2SDuty", log);
        Check("routine: evening is dinner and a shower on Deck 2, then bunks", seen.Count == 4 && seen[2] == "2:1-Eating/1-Showering" && seen[3] == "3:1-Sleeping/1-Sleeping", log);
        Check("routine: the shower cleaned Reyes", reyes.Hygiene > 50f, $"{reyes.Hygiene:0}");
        Check("promises: kept raises trust, broken lowers it", reyes.Trust > 50f && okafor.Trust < 45f, $"{reyes.Trust:0} / {okafor.Trust:0}");
        var bunks = t.StationById("bunks").Access;
        Check("morning: crew wake up in their bunks", t.Cycle.Phase == DayPhase.Morning && sim.Living.All(c => c.Deck == 1 && bunks.Contains(c.Cell)));

        // ---- briefing reacts to state ----
        okafor.Hunger = 90f; reyes.Hygiene = 5f; reyes.Hunger = 0f; sim.Heat = 30f; sim.Overnight.Clear();
        if (t.Aegis.AwaitingReply) t.Aegis.Answer(OrderReply.Obey);
        sim.Heat = 30f;
        t.Cycle.CloseTerminal();
        var b = t.Cycle.Briefing;
        Check("briefing: hungry crew talk about food, dirty crew about washing",
            b.Lines.First(l => l.Who == okafor).Topic == "hunger" && b.Lines.First(l => l.Who == reyes).Topic == "hygiene",
            string.Join(",", b.Lines.Select(l => l.Who.Id + "=" + l.Topic)));
        b.Answer(b.Lines.First(l => l.Who == okafor), 1);
        Check("briefing: 'take it from mine' changes both plates", okafor.Food == Share.Extra && boss.Food == Share.Reduced && sim.Promises.Count == 1);
        float trust = reyes.Trust;
        t.Cycle.EndBriefing();
        Check("briefing: walking away from a question costs trust", reyes.Trust < trust);

        // ---- resentment has teeth; the dead stay dead ----
        Reset();
        okafor.Resentment = 90f;
        Check("resentment: at 85+ they refuse a post but will still rest", !t.Assign(okafor, t.StationById("radar")) && t.Assign(okafor, t.StationById("bunks")));
        sim.CloseDay();
        Check("resentment: rations go missing overnight", Mathf.IsEqualApprox(sim.Rations, 16f) && sim.Overnight.Contains("theft"), $"{sim.Rations}");
        Reset();
        okafor.Health = 0f;
        Check("death: no plate, no post", Mathf.IsEqualApprox(sim.FoodIssue, 2f) && !t.Assign(okafor, t.StationById("bunks")));
        okafor.Health = 100f;
        Check("stewards: cannot be assigned to living spaces", !t.Assign(t.Crew.Last(), t.StationById("washroom")));
    }
}
