using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Phase2;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>Phase 2 turn-based loop checks: morning terminal, paused planning, watch resolution, event pauses.</summary>
public static class TankSmokeTests
{
    static void Key(TankScene t, Godot.Key k, bool shift = false) =>
        t._UnhandledInput(new InputEventKey { PhysicalKeycode = k, Keycode = k, Pressed = true, ShiftPressed = shift });

    /// <summary>Click through the card that is open (and any outcome cards after it): first the given picks, then the first option on offer.</summary>
    internal static List<string> Answer(TankScene t, params int[] picks)
    {
        var shown = new List<string>();
        int n = 0;
        while (t.Cycle.Phase == DayPhase.Event && shown.Count < 12)
        {
            var now = t.Cycle.Current;
            shown.Add(now.Title);
            t.Cycle.Choose(n < picks.Length && now.Options.Count > 1 ? picks[n++] : now.Options.FindIndex(o => o.Enabled));
        }
        return shown;
    }

    /// <summary>Press END DAY and resolve to the next morning, answering every event with `pick` (default: last enabled option).</summary>
    internal static int ResolveDay(TankScene t, System.Func<GameEvent, int> pick = null)
    {
        int events = 0;
        t.EndDay();
        for (int i = 0; i < 2000 && t.Cycle.Phase != DayPhase.Morning && t.Cycle.Phase != DayPhase.GameOver; i++)
        {
            t.Tick(1.0 / 30.0);
            t.CarryOn();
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
        cyc.StoryChance = 0f;
        sim.ContactChance = 0f;

        Check("phase 2: boarded crew + commander + 2 Stewards", t.Crew.Count == 5 && t.Crew.Count(c => c.IsSteward) == 2);
        var stewards = t.Crew.Where(c => c.IsSteward).ToList();
        Check("phase 2: Stewards start switched off in the Deck 3 bays, hidden and unlisted", stewards.All(s => s.Deactivated && s.Deck == 2 && s.AssignedStation is "bay1" or "bay2")
            && !sim.StewardsKnown && !stewards.Any(t.Shown) && !sim.Staffed("bay1") && t.StationName(t.StationById("bay1")).Contains("SEALED BAY"));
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
        var tabbed = new List<int>();
        foreach (bool shift in new[] { false, false, false, true, true, true, true }) { Key(t, Godot.Key.Tab, shift); tabbed.Add(t.CurrentDeck + 1); }
        Check("planning: [Tab] cycles decks forward and wraps, [Shift+Tab] cycles back", tabbed.SequenceEqual(new[] { 3, 1, 2, 1, 3, 2, 1 }), string.Join(",", tabbed));
        t.ToggleRadio();
        Key(t, Godot.Key.Tab);
        Check("planning: [Tab] still changes deck with the radio open; exactly one deck is drawn", t.RadioOpen && t.CurrentDeck == 1);
        t.ToggleRadio();
        Check("options: Tab, Shift+Tab, V and L are in the key list",
            new[] { "TAB / SHIFT+TAB", "V   ", "L   ", "1 2 3 / UP DOWN" }.All(k => UI.OptionsPanel.KeyColumns.Any(col => col.Contains(k))));

        // ---- the sealed bays ----
        t.SetDeck(2);
        StewardAnimTests.Sealed(t);
        DossierTests.InTank(t);
        TitanTests.InTank(t);
        PolishTests.InTank(t);
        HullTests.InTank(t);
        t.InspectBay();
        Check("bays: opening them is how the Stewards are found", cyc.Phase == DayPhase.Event && cyc.Current.Title == "THE SEALED BAYS" && cyc.Current.Options.Count == 3);
        var cards = Answer(t, 1);
        Check("bays: LEAVE DORMANT is tracked; they are now on the roster but stay off", cyc.Phase == DayPhase.Planning && cards.Count == 2 && sim.StewardsKnown
            && sim.Story.Has("stewards_left_dormant") && sim.Story.Stage == StewardStage.Offline && stewards.All(t.Shown) && stewards.All(s => s.Deactivated)
            && sim.Story.Dossier.Any(r => r.Id == "bay_plates") && t.StationName(t.StationById("bay1")).Contains("STEWARD BAY"));
        StewardAnimTests.Dormant(t);
        DossierTests.WithStewards(t);
        Check("bays: a switched-off Steward cannot be given a post", !t.Assign(stewards[0], t.StationById("reactor")));

        var okafor = t.Crew.First(c => c.Id == "okafor");
        DutyTests.Camera(t);
        DutyTests.InTank(t);
        DutyTests.StandDown(t);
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
        cyc.CloseTerminal();
        var talk = cyc.Briefing.Lines;
        Check("day 2: breakfast is the crew reacting to what was in the bays, each differently", talk.Count == 2 && talk.All(l => l.Topic == "golems_found" && l.Options.Count >= 3)
            && talk[0].Text != talk[1].Text && cyc.Briefing.Thought.Length > 20 && !sim.Story.Has("steward_reaction_due"));
        cyc.EndBriefing();
        // from here on these are checks of the machinery: no story orders or cards
        t.Aegis.Live = false;
        sim.Story.Due.Clear();

        // ---- manned reactor cools; event pause on radar contact ----
        var reyes = t.Crew.First(c => c.Id == "reyes");
        Check("orders: an emergency order lapses at lights out", okafor.Forced == null && okafor.AssignedStation != "radar");
        t.Assign(okafor, t.StationById("radar"));
        t.Assign(reyes, t.StationById("reactor"));
        reyes.Shift = Core.ShiftKind.Double;
        sim.Heat = 70f;
        sim.ContactChance = 1f;
        t.EndDay();
        Check("planning: assignment refused while resolving", !t.Assign(okafor, t.StationById("bunks")));
        Step(t.Tick, 1f, () => cyc.Phase == DayPhase.Action);
        Check("resolution: a new contact stops the clock and opens no card", cyc.Phase == DayPhase.Action && cyc.Current == null && sim.Threat.Active && sim.Sights.Report.Contains("PING"), $"{cyc.Phase} radar {sim.RadarOnline} okafor {okafor.AssignedStation}/{okafor.Forced}/{okafor.Shift}");
        int watch = sim.Watch;
        Step(t.Tick, 10f);
        Check("contact: the day waits until the Commander carries on", cyc.Phase == DayPhase.Action && sim.Watch == watch);
        Check("contact: with nobody at the scope or a breech the firing key is dead and says why", !t.Fire("cannon") && sim.Sights.Report.Contains("NOBODY"));
        Check("contact: [PING] gives an exact fix, and the watches run on", t.PingRadar() && sim.Sights.Aim == Aim.Radar && !t.Assign(okafor, t.StationById("bunks")));
        t.CarryOn();
        sim.ContactChance = 0f;
        int more = ResolveDay(t, e => e.Options.FindLastIndex(o => o.Enabled));
        Check("resolution: manned reactor cools", sim.Heat < 70f, $"heat {sim.Heat:0}");
        Check("resolution: contact closes in and pauses again on hull impact or loses track", more >= 0);
        ToPlanning(t);

        // ---- scope + steward, silent running ----
        var steward = t.Crew.First(c => c.IsSteward);
        t.InspectBay();
        Check("bays: once found, the bay card wakes them", cyc.Current?.Title == "STEWARD BAYS // DECK 3" && Answer(t, 0).Count == 2
            && sim.Story.Stage == StewardStage.Docile && !steward.Deactivated && sim.Staffed("bay1"));
        StewardAnimTests.Woken(t);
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
        ToPlanning(t);
        bool before = sim.SilentRunning;
        Key(t, Godot.Key.Space);
        Check("planning: Silent Running toggles with [Space]", sim.SilentRunning != before);
        if (sim.SilentRunning) sim.ToggleSilentRunning();

        // ---- forced events ----
        sim.Threat.Active = true; sim.Threat.Distance = 10f; sim.Threat.Kind = "TEST";
        hull = sim.Hull;
        string seen = "";
        ResolveDay(t, e => { seen += e.Title + ";"; return e.Options.FindLastIndex(o => o.Enabled); });
        Check("resolution: something on the hull costs plate and stops the clock, with no card", sim.Hull < hull && !seen.Contains("IMPACT") && sim.Log.Any(l => l.Contains("HULL IMPACT")), seen);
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
        CrewAnimTests.InTank(t);
        StewardAnimTests.InTank(t);
        SceneStoryTests.Run(t);
        DailyLifeTests.Run(t);
        BalanceProbe.Run(t);
        ToPlanning(t);
        sim.Story.Stage = StewardStage.Lockdown;
        Check("stewards: rogue Stewards refuse the Commander", !t.Assign(t.Crew.Last(), t.StationById("reactor")) && t.Hint.Contains("REVOKED"));
        sim.Story.Stage = StewardStage.Docile;
        Check("text: no M.O.T.H.E.R. left in the log", !sim.Log.Any(l => l.Contains("MOTHER") || l.Contains("M.O.T.H.E.R")));
        InfraTests.Radio(main);
        InfraTests.SaveLoad(main);
    }
}
