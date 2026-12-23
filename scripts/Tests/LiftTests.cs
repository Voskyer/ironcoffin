using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>v0.24: the cargo lift. Broken = nobody leaves the hull, on any card; three jobs mend it, with stores or without; the Small Mercy waits for
/// it; and through the real scene the party really go down on it and come back up.</summary>
public static class LiftTests
{
    const double Dt = 1.0 / 30.0;

    static StoryRig Broken(int seed)
    {
        CargoLift.StartsMended = false;
        try { var r = new StoryRig(seed); _ = r.Sim.Lift; r.Sim.ContactChance = 0f; r.Cycle.StoryChance = 0f; r.Sim.March.RunSeed = seed; return r; }
        finally { CargoLift.StartsMended = true; }
    }

    static void Stock(TankSim s) { s.Rations = 20f; s.Water = 20f; s.Shells = 6f; s.Ammo = 12f; s.Medkits = 4f; s.Tapes = 4f; s.Coolant = 60f; s.SpareParts = 4f; s.Batteries = 3f; }

    public static void Pure() { Shut(); Repair(); Waits(); Saved(); Played(); }

    /// <summary>Every card with a way out of the hull on it, dealt by the same code as in the game.</summary>
    static IEnumerable<(string id, StoryOption o, Func<TankSim, GameEvent> deal)> Ways()
    {
        foreach (var e in RouteData.Encounters.Concat(RouteData.HaltEvents)) foreach (var o in e.Options.Where(o => o.Outside)) yield return (e.Id, o, s => s.EncounterCard(e));
        foreach (string id in new[] { "hulls_listening", "ally_lee", "ally_dry_lock", "mercy_falls" })
        {
            var e = StoryData.Event(id);
            foreach (var o in e.Options.Where(o => o.Outside)) yield return (id, o, s => StoryData.Card(s, e));
        }
        foreach (var m in RouteData.Missions) foreach (var o in m.Options.Where(o => o.Outside)) yield return (m.Id, o, s => { s.GiveMission(m.Id); return s.TargetCard(); });
    }

    static void Shut()
    {
        var bad = new List<string>();
        int n = 0;
        foreach (var (id, o, deal) in Ways())
        {
            n++;
            foreach (bool runs in new[] { false, true })
            {
                var s = Broken(5).Sim;
                Stock(s);
                if (runs) s.Lift.Mend();
                var card = deal(s);
                var mine = card.Options.First(x => x.Label == s.Fill(o.Label));
                if (mine.Enabled != runs) bad.Add($"{id}/{o.Label}: {(runs ? "still shut" : "open")}");
                if (!runs && mine.Hint != CargoLift.Blocked) bad.Add($"{id}/{o.Label}: does not say why");
                if (card.Options.All(x => !x.Enabled) && RouteData.HaltEvents.All(h => h.Id != id || !h.Requires.Contains("lift_fixed"))) bad.Add($"{id}: nothing left to press");
                if (!runs) continue;
                mine.Apply();
                if (s.Lift.Rides != 1) bad.Add($"{id}/{o.Label}: nobody took the lift");
            }
        }
        Check("lift: every way of leaving the hull is shut while it is broken, says why, leaves another way, and takes the lift once it runs", bad.Count == 0 && n >= 40, $"{n} ways out. {string.Join("; ", bad.Take(5))}");

        var broken = Broken(6).Sim;
        var gated = RouteData.HaltEvents.Where(e => e.Requires.Contains("lift_fixed")).ToList();
        bool hidden = gated.Count == 6 && gated.All(e => !Conditions.All(e.Requires, broken));
        broken.Lift.Mend();
        Check("lift: people and places met on foot do not turn up at a halt until somebody can go down to them", hidden && gated.All(e => Conditions.All(e.Requires.Where(w => w == "lift_fixed"), broken)), $"{gated.Count}");
        string[] outside = { "search", "salvage", "trade_ammo", "trade_parts", "trade_water" };
        Check("lift: searching, stripping and trading at a halt need it; water is pumped up without it", outside.All(id => RouteData.Services.First(x => x.Id == id).Option.Outside) && !RouteData.Services.First(x => x.Id == "fill").Option.Outside);
    }

    static int Work(TankSim s, int limit = 12)
    {
        int watches = 0;
        while (!s.Lift.Fixed && watches < limit)
        {
            if (!s.Lift.Working) { var c = s.Lift.Card(); c.Options.First(o => o.Enabled).Apply(); }
            s.Lift.Watch(); watches++;
        }
        return watches;
    }

    static void Repair()
    {
        var rich = Broken(7).Sim;
        rich.StaffCount = _ => 1; rich.SpareParts = 2f; rich.Fuel = 2f;
        float spares = rich.SpareParts, fuel = rich.Fuel, hull = rich.Hull;
        int quick = Work(rich);
        bool paid = rich.SpareParts == spares - 1f && rich.Fuel == fuel - 1f && rich.Hull == hull;
        var poor = Broken(7).Sim;
        poor.StaffCount = _ => 1; poor.SpareParts = 0f; poor.Fuel = 0f;
        float thick = poor.Hull;
        int slow = Work(poor);
        Check("lift: three watches with a spare and cutting fuel, four with empty stores: always mended", rich.Lift.Fixed && poor.Lift.Fixed && quick == 3 && slow == 4 && paid && poor.Hull == thick - 6f && rich.Story.Has("lift_running"), $"{quick} {slow} paid {paid} hull {thick - poor.Hull}");

        var idle = Broken(8).Sim;
        idle.Lift.Card().Options[0].Apply();
        idle.StaffCount = _ => 0; idle.Lift.Watch();
        bool nobody = idle.Lift.Worked == 0 && idle.Lift.Stage == 0;
        idle.StaffCount = _ => 1; idle.SetSilentRunning(true); idle.Lift.Watch();
        Check("lift: no work is done with nobody there, or in Silent Running", nobody && idle.Lift.Stage == 0);
        idle.SetSilentRunning(false);
        Check("lift: work on it is a Deck 3 job like any other, and nobody is sent there when there is none", AutoDuty.ZoneOf(CargoLift.Id) == Zone.Engineering && AutoDuty.Need(idle, CargoLift.Id) > 50f && AutoDuty.Need(Broken(8).Sim, CargoLift.Id) == 0f && AutoDuty.Need(rich, CargoLift.Id) == 0f);
        var again = Broken(9).Sim;
        bool raised = again.Lift.Morning() != null && again.Lift.Morning() == null;
        Check("lift: the crew bring it up once by themselves, then it is there to be clicked", raised);
    }

    static void Waits()
    {
        var r = Broken(11);
        var s = r.Sim;
        s.StaffCount = _ => 0;
        s.Lift.Told = true;
        s.Story.Flags.Add("ally_met");
        s.Story.Schedule("ally_distress", 1);
        bool Called() => r.Cards.Contains(StoryData.Event("ally_distress").Title);
        for (int i = 0; i < 3 && !r.Over; i++) { s.Hull = 100f; s.Heat = 30f; r.Day(_ => OrderReply.Defy); }
        bool waits = !Called() && s.Story.Due.Any(d => d.id == "ally_distress");
        bool told = r.Aegis.Traffic.Any(x => x.Contains("117.6"));
        s.Lift.Mend();
        for (int i = 0; i < 3 && !r.Over && !Called(); i++) { s.Hull = 100f; s.Heat = 30f; r.Day(_ => OrderReply.Defy); }
        Check("lift: the Small Mercy's call for help waits until somebody can go down to her, then comes at once", waits && told && Called(), $"waited {waits}, terminal {told}, called {Called()}");
    }

    static void Saved()
    {
        var a = Broken(12).Sim;
        a.StaffCount = _ => 1; a.SpareParts = 1f;
        a.Lift.Card().Options[0].Apply(); a.Lift.Watch(); a.Lift.Card().Options[0].Apply();
        var b = Broken(12).Sim;
        b.Lift.Restore(a.Lift.Capture());
        bool same = b.Lift.Stage == 1 && b.Lift.Way == 0 && b.Lift.Told && b.Lift.Status == a.Lift.Status;
        b.Lift.Restore(new Godot.Collections.Dictionary());
        bool old = !b.Lift.Fixed && !b.Lift.Told;
        b.Story.Flags.Add("mercy_down");
        b.Lift.Restore(new Godot.Collections.Dictionary());
        Check("lift: saved half mended; a save from before it starts broken, unless they have been inside the Small Mercy already", same && old && b.Lift.Fixed, $"{same} {old} {b.Lift.Fixed}");
    }

    /// <summary>Whole runs that start with it broken, answered the plain way: it gets mended early, and no card ever leaves nothing to press.</summary>
    static void Played()
    {
        var bad = new List<string>();
        var days = new List<int>();
        int rides = 0;
        for (int seed = 1; seed <= 6; seed++)
        {
            var r = Broken(seed * 31);
            var s = r.Sim;
            r.Cycle.StoryChance = 0.45f;
            s.StaffCount = _ => 1;
            s.GiveMission("relay_mast");
            int mended = 0;
            for (int d = 0; d < 12 && !r.Over; d++)
            {
                if (s.March.Mission != null && !s.March.Committed && s.March.Map != null) { s.March.Take(s.March.Map.Safest); s.Commit(); }
                Stock(s); s.Hull = 100f; s.Heat = 30f;
                foreach (var h in s.Humans) { h.Health = 100f; h.Stress = 30f; }
                r.Morning(_ => OrderReply.Obey);
                r.Night(card => { if (card.Options.All(o => !o.Enabled)) bad.Add($"seed {seed}: {card.Title} is a dead end"); return null; });
                if (mended == 0 && s.Lift.Fixed) mended = s.Day;
            }
            days.Add(mended); rides += s.Lift.Rides;
        }
        Check("lift: six runs from a broken lift: mended within four days, used afterwards, never a card with nothing to press", bad.Count == 0 && days.All(d => d is > 0 and <= 4) && rides > 0, $"mended on day {string.Join(" ", days)}, {rides} trips. {string.Join("; ", bad.Take(3))}");
    }

    // ---------- through the real scene ----------
    public static void Run(Main main)
    {
        TankScene Aboard(bool opening)
        {
            CargoLift.StartsMended = false;
            try
            {
                if (opening) return MissionTests.Board(main);
                main.StartScramble();
                foreach (var p in main.State.Crew) p.Status = CrewStatus.Boarded;
                main.StartTank();
                return main.Tank;
            }
            finally { _ = main.Tank?.Sim.Lift; CargoLift.StartsMended = true; }
        }
        var first = Aboard(true);
        first.Opening.Skip();
        first.TakeRoad(true); first.CommitRoad();
        first.Use(first.StationById(CargoLift.Id));
        bool later = first.Cycle.Phase != DayPhase.Event && first.Hint != ""; // everybody is at a post on Mission 1
        var t = Aboard(false);
        var (s, c) = (t.Sim, t.Cycle);
        c.StoryChance = 0f; c.BroadcastChance = 0f; s.ContactChance = 0f;
        for (int i = 0; i < 60 * 30 && !t.Planning; i++) Calm(t);
        var lift = t.StationById(CargoLift.Id);
        t.Use(lift);
        bool card = s.Lift.Working ? c.Phase == DayPhase.Event && c.Current.Title == "CLEAR THE SHAFT" : c.Phase == DayPhase.Event && c.Current.Title.Contains("CLEAR THE SHAFT");
        if (card) while (c.Phase == DayPhase.Event) c.Choose(0);
        t.EndDay();
        bool sent = false;
        for (int i = 0; i < 240 * 30 && !s.Lift.Fixed; i++)
        {
            sent |= t.Crew.Any(p => p.AssignedStation == CargoLift.Id && p.OnStation);
            if (t.Planning) { t.SetZone(t.Crew.First(p => p.Id == "reyes"), Zone.Engineering); t.EndDay(); }
            Calm(t);
        }
        Check("lift scene: shut on Mission 1, then clicked, a job chosen, and the engineers mend it by themselves", later && card && sent && s.Lift.Fixed, $"{later} {card} {sent} {s.Lift.Status}");
        s.Lift.Mend();
        for (int i = 0; i < 60 * 30 && !t.Planning; i++) Calm(t);
        Trip(t);
        SaveGame.Delete();
    }

    static void Calm(TankScene t)
    {
        var c = t.Cycle;
        t.Tick(Dt);
        t.Sim.Heat = Mathf.Min(t.Sim.Heat, 40f); t.Sim.Rations = Mathf.Max(20f, t.Sim.Rations); t.Sim.Water = Mathf.Max(20f, t.Sim.Water);
        if (c.Phase == DayPhase.Morning) { if (t.Aegis.AwaitingReply) t.Aegis.Answer(OrderReply.Obey); c.CloseTerminal(); }
        if (c.Phase == DayPhase.Briefing) { while (c.Briefing.Current is { } line) c.Briefing.Answer(line, 0); c.EndBriefing(); }
        if (c.Phase == DayPhase.Action) t.CarryOn();
        if (c.Phase == DayPhase.Event) c.Choose(c.Current.Options.FindIndex(o => o.Enabled));
    }

    static void Trip(TankScene t)
    {
        var (s, c) = (t.Sim, t.Cycle);
        Stock(s);
        t.ShowTrips = true;
        t.SetDeck(0);
        var modal = t.GetChildren().OfType<UI.EventModal>().First();
        bool Up() { modal._Process(0); return modal.GetChildren().OfType<Control>().First().Visible; }
        c.Interrupt(s.EncounterCard(RouteData.Encounters.First(e => e.Id == "dumped_hulls")));
        bool asked = Up();
        c.Choose(0);
        t.Tick(Dt);
        var trip = t.Outing;
        bool started = trip != null && !Up() && t.CurrentDeck == 2 && trip.Party.Count == 2 && trip.Party.All(p => !t.Shown(p)) && HullMotion.Force(t.Motion) == 0f;
        float deepest = 0f, shells = s.Shells, last = 0f; int day = s.Day; bool smooth = true, posts = true;
        for (int i = 0; i < 40 * 30 && t.Outing != null; i++)
        {
            t.Tick(Dt);
            float d = t.Outing?.Depth ?? 0f;
            smooth &= Mathf.Abs(d - last) < 0.06f; last = d;
            deepest = Mathf.Max(deepest, d);
            posts &= s.Day == day && s.Shells == shells && c.Phase == DayPhase.Event;
        }
        Check("lift scene: two people walk on, go down out of sight, come back up and step off while the clock and the card wait", asked && started && deepest > 0.99f && smooth && posts && t.Outing == null && t.CurrentDeck == 0 && Up() && t.Crew.All(p => t.Shown(p) || p.IsSteward), $"{asked} {started} {deepest:0.00} {smooth} {posts} deck {t.CurrentDeck} {Up()}");
        while (c.Phase == DayPhase.Event) c.Choose(0);
        t.EndTrip(); t.Tick(Dt); t.EndTrip();

        c.Interrupt(s.EncounterCard(RouteData.Encounters.First(e => e.Id == "dumped_hulls")));
        c.Choose(0); t.Tick(Dt); t.Tick(Dt);
        t._UnhandledInput(new InputEventKey { PhysicalKeycode = Key.Enter, Pressed = true });
        bool skipped = t.Outing == null && c.Phase == DayPhase.Event && Up();
        while (c.Phase == DayPhase.Event) c.Choose(0);
        t.Tick(Dt); t.EndTrip();
        Check("lift scene: [Enter] skips the ride and only the ride", skipped && t.Planning);

        c.Interrupt(StoryData.Card(s, StoryData.Event("mercy_falls")));
        c.Choose(0); t.Tick(Dt);
        bool read = t.Outing == null && t.Away == null; // the card first
        while (c.Phase == DayPhase.Event) c.Choose(0);
        t.Tick(Dt);
        bool down = t.Outing is { Party.Count: 3 } && t.Outing.Party[0].IsCommander && t.Away == null;
        for (int i = 0; i < 20 * 30 && t.Away == null; i++) t.Tick(Dt);
        bool inside = t.Away != null && !t.Visible;
        if (inside) { t.Away.Begin(); for (int i = 0; i < 95 * 30 && t.Away != null; i++) t.Away.Tick((float)Dt); }
        bool up = t.Away == null && t.Visible && t.Outing is { Party.Count: 3 };
        for (int i = 0; i < 20 * 30 && t.Outing != null; i++) t.Tick(Dt);
        for (int i = 0; i < 5; i++) t.Tick(Dt);
        Check("lift scene: the rescue goes down on the lift with the Commander on it, and comes back up on it", read && down && inside && up && t.Outing == null && Up(), $"{read} {down} {inside} {up} {t.Outing == null}");
        t.ShowTrips = false;
    }
}
