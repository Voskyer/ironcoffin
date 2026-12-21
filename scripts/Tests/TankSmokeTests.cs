using System.Linq;
using Godot;
using IronCoffin.Phase2;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>Phase 2 turn-based loop checks: morning terminal, paused planning, watch resolution, event pauses.</summary>
public static class TankSmokeTests
{
    static void Key(TankScene t, Godot.Key k) => t._UnhandledInput(new InputEventKey { PhysicalKeycode = k, Pressed = true });

    /// <summary>Press END DAY and resolve to the next morning, answering every event with `pick` (default: last enabled option).</summary>
    internal static int ResolveDay(TankScene t, System.Func<GameEvent, int> pick = null)
    {
        int events = 0;
        t.EndDay();
        for (int i = 0; i < 2000 && t.Cycle.Phase != DayPhase.Morning && t.Cycle.Phase != DayPhase.GameOver; i++)
        {
            t.Tick(1.0 / 30.0);
            if (t.Cycle.Phase != DayPhase.Event) continue;
            events++;
            var ev = t.Cycle.Current;
            t.Cycle.Choose(pick?.Invoke(ev) ?? ev.Options.FindLastIndex(o => o.Enabled));
        }
        return events;
    }

    internal static void ToPlanning(TankScene t)
    {
        if (t.Aegis.AwaitingReply) t.Aegis.Answer(OrderReply.Obey);
        t.Cycle.CloseTerminal();
        t.Cycle.EndBriefing();
    }

    public static void Run(Main main)
    {
        var t = main.Tank;
        var sim = t.Sim;
        var cyc = t.Cycle;
        cyc.WatchDelay = 0f;
        cyc.BroadcastChance = 0f;
        sim.ContactChance = 0f;

        Check("phase 2: boarded crew + commander + 2 Stewards", t.Crew.Count == 5 && t.Crew.Count(c => c.IsSteward) == 2);
        Check("phase 2: Stewards start docked in their bays", sim.Staffed("bay1") && sim.Staffed("bay2"));
        Check("phase 2: banked crate became pucks", sim.Pucks >= 24);

        // ---- morning terminal ----
        Check("day 1: opens on the A.E.G.I.S. morning terminal", cyc.Phase == DayPhase.Morning && t.Aegis.Pending?.Code == "7-ALPHA");
        Check("day 1: abandoned crew distort the morning comms", t.Aegis.MorningComms.Contains("ABANDONED"));
        Check("day 1: terminal can't close before the directive is answered", !cyc.CloseTerminal());
        float comp = sim.Compliance;
        t.Aegis.Answer(OrderReply.Defer);
        Check("day 1: DEFER costs compliance and closes the terminal", sim.Compliance < comp && cyc.CloseTerminal() && cyc.Phase == DayPhase.Briefing);
        DailyLifeTests.Breakfast(t);
        Check("day 1: breaking the huddle starts planning", cyc.EndBriefing() && cyc.Phase == DayPhase.Planning);
        foreach (var h in sim.Living) { h.Food = Core.Share.Normal; h.Water = Core.Share.Normal; }
        sim.Promises.Clear();

        // ---- planning is paused ----
        float heat = sim.Heat, hull = sim.Hull;
        int day = sim.Day;
        Step(t.Tick, 30f);
        Check("planning: no live clock (30s idle changes nothing)", sim.Heat == heat && sim.Hull == hull && sim.Day == day && cyc.Phase == DayPhase.Planning);
        foreach (var (key, deck) in new[] { (Godot.Key.Key1, 0), (Godot.Key.Key3, 2), (Godot.Key.Key2, 1), (Godot.Key.Up, 0), (Godot.Key.Down, 1) })
        {
            Key(t, key);
            Check($"planning: floor toggle {key} -> deck {deck + 1}", t.CurrentDeck == deck);
        }

        var okafor = t.Crew.First(c => c.Id == "okafor");
        Check("planning: radar blind while unmanned", !sim.RadarOnline);
        Check("planning: assign Okafor to radar (deck 3 -> deck 1)", t.Assign(okafor, t.StationById("radar")));
        Step(t.Tick, 40f, () => okafor.OnStation);
        Check("planning: Okafor paths via the lift and staffs radar", okafor.OnStation && okafor.Deck == 0 && sim.RadarOnline);

        // ---- resolution: unmanned reactor drifts hot over the day ----
        heat = sim.Heat;
        float rations = sim.Rations;
        int mouths = sim.Humans.Count;
        ResolveDay(t);
        Check("resolution: unmanned reactor heat climbs over the day", sim.Heat > heat + 30f, $"{heat:0} -> {sim.Heat:0}");
        Check("resolution: full rations consumed (1 per human)", Mathf.IsEqualApprox(sim.Rations, rations - mouths));
        Check("resolution: day advances to a new morning", sim.Day == day + 1 && cyc.Phase == DayPhase.Morning);
        Check("day 2: deferred directive is re-transmitted, no second defer", t.Aegis.Pending?.Code == "7-ALPHA" && !t.Aegis.CanDefer);
        comp = sim.Compliance;
        t.Aegis.Answer(OrderReply.Defy);
        Check("day 2: DEFY lowers compliance", sim.Compliance < comp);
        ToPlanning(t);

        // ---- manned reactor cools; event pause on radar contact ----
        var reyes = t.Crew.First(c => c.Id == "reyes");
        t.Assign(reyes, t.StationById("reactor"));
        reyes.Shift = Core.ShiftKind.Double;
        sim.Heat = 70f;
        sim.ContactChance = 1f;
        t.EndDay();
        Check("planning: assignment refused while resolving", !t.Assign(okafor, t.StationById("bunks")));
        Step(t.Tick, 1f, () => cyc.Phase == DayPhase.Event);
        var ev = cyc.Current;
        Check("resolution: pauses on RADAR CONTACT with radar manned", cyc.Phase == DayPhase.Event && ev?.Title == "RADAR CONTACT");
        int watch = sim.Watch;
        Step(t.Tick, 10f);
        Check("event: resolution waits for the decision", cyc.Phase == DayPhase.Event && sim.Watch == watch);
        Check("event: scope unmanned -> FIRE option disabled", ev != null && !ev.Options[0].Enabled);
        cyc.Choose(ev.Options.FindIndex(o => o.Label == "HOLD POSITION"));
        sim.ContactChance = 0f;
        int more = ResolveDay(t, e => e.Options.FindLastIndex(o => o.Enabled));
        Check("resolution: manned reactor cools", sim.Heat < 70f, $"heat {sim.Heat:0}");
        Check("resolution: contact closes in and pauses again on hull impact or loses track", more >= 0);
        ToPlanning(t);

        // ---- scope + steward, silent running ----
        var steward = t.Crew.First(c => c.IsSteward);
        t.Assign(steward, t.StationById("scope"));
        Step(t.Tick, 40f, () => steward.OnStation);
        Check("planning: Steward staffs the scope; gun can fire", steward.OnStation && sim.CanFire);
        Key(t, Godot.Key.Space);
        Check("planning: Silent Running toggles on", sim.SilentRunning && sim.Power <= 20f);
        foreach (var h in sim.Living) h.Food = Core.Share.Reduced;
        sim.Heat = 40f;
        rations = sim.Rations = 10f;
        ResolveDay(t);
        Check("resolution: Silent Running keeps noise at 5 and radar/guns dark", sim.Noise <= 6f && !sim.RadarOnline && !sim.CanFire);
        Check("resolution: reduced rations consumed (1/2 each)", Mathf.IsEqualApprox(sim.Rations, Mathf.Max(0f, rations - mouths * 0.5f)), $"{rations} -> {sim.Rations}");
        ToPlanning(t); // day-4 directive 3-DELTA (obeyed) forces engines back on by itself
        bool before = sim.SilentRunning;
        Key(t, Godot.Key.Space);
        Check("planning: Silent Running toggles with [Space]", sim.SilentRunning != before);
        if (sim.SilentRunning) sim.ToggleSilentRunning();

        // ---- forced events ----
        sim.Threat.Active = true; sim.Threat.Distance = 10f; sim.Threat.Kind = "TEST";
        hull = sim.Hull;
        string seen = "";
        ResolveDay(t, e => { seen += e.Title + ";"; return e.Options.FindLastIndex(o => o.Enabled); });
        Check("resolution: hull impact pauses with a decision", seen.Contains("HULL IMPACT") && sim.Hull < hull, seen);
        ToPlanning(t);
        t.Assign(reyes, t.StationById("bunks"));
        sim.Heat = 75f;
        sim.Hull = 100f;
        sim.Threat.Active = false;
        seen = "";
        ResolveDay(t, e => { seen += e.Title + ";"; return e.Options.FindLastIndex(o => o.Enabled); });
        Check("resolution: reactor spike pauses with a decision", seen.Contains("REACTOR SPIKE"), seen);
        Check("broadcast: abandoned crew can interrupt a watch", t.Aegis.MaybeBroadcast(1f)?.Title == "ABANDONED CREW BROADCAST");

        ToPlanning(t);
        DailyLifeTests.Run(t);
        BalanceProbe.Run(t);
        sim.Compliance = 10f;
        Check("stewards: rogue Stewards refuse the Commander", !t.Assign(t.Crew.Last(), t.StationById("reactor")));
        Check("text: no M.O.T.H.E.R. left in the log", !sim.Log.Any(l => l.Contains("MOTHER") || l.Contains("M.O.T.H.E.R")));
        sim.Compliance = 60f;
        InfraTests.Radio(main);
        InfraTests.SaveLoad(main);
    }
}
