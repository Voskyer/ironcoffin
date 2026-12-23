using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;

namespace IronCoffin.Tests;

/// <summary>`--lift-only`: the crew lift on every deck and a ride in it, then the locked cargo room, its door, the lift in it broken and running, and a trip down and up (v0.25).</summary>
public static class LiftShots
{
    public static async Task Run(TankScene t, Func<string, Task> shot)
    {
        var (s, c) = (t.Sim, t.Cycle);
        t.SetProcess(false); // the pictures are stepped by hand
        s.ContactChance = 0f; c.StoryChance = 0f;
        if (t.Aegis.AwaitingReply) t.Aegis.Answer(OrderReply.Obey);
        c.CloseTerminal();
        while (c.Briefing.Current is { } line) c.Briefing.Answer(line, 0);
        c.EndBriefing();
        async Task Snap(string name) { t.QueueRedraw(); await shot(name); }
        void Go(float seconds) { for (float f = 0; f < seconds; f += 1f / 30f) t.Tick(1.0 / 30.0); }
        Go(0.5f);
        Input.WarpMouse(Vector2.One);
        while (c.Phase == DayPhase.Event) c.Choose(c.Current.Options.Count - 1);
        t.CareOpen = false;
        await Crew(t, Snap, Go);

        // the cargo lock: the door on Deck 3, the argument, the room, the lift in it
        s.March.Done.Add("live_fire");
        var door = Bulkheads.All.First(b => b.Id == CargoLift.Door);
        t.SetDeck(2); t.View.Zoom = 1.5f; t.View.LookAt(Iso.ToScreen(new Vector2(8.5f, 4.5f))); Go(0.3f);
        await Snap("cargo_1_deck3_locked_door");
        t.View.Zoom = 3f; t.View.LookAt(Iso.ToScreen(door.Cell) - new Vector2(0, 48));
        await Snap("cargo_2_door_close");
        c.Interrupt(Bulkheads.Card(s, door));
        await Snap("cargo_3_door_card");
        c.Choose(1);
        await Snap("cargo_4_debate");
        c.Choose(1);
        while (c.Phase == DayPhase.Event) c.Choose(0);
        DoorTests.Prepare(s, CargoLift.Door, 1);
        c.Interrupt(Bulkheads.Card(s, door));
        c.Choose(1);
        await Snap("cargo_5_opened");
        c.Choose(0);
        await Snap("cargo_6_lift_card");
        while (c.Phase == DayPhase.Event) c.Choose(0);
        foreach (string id in new[] { "reyes", "novak" }) if (t.Crew.FirstOrDefault(p => p.Id == id) is { } p) t.SetZone(p, Zone.Engineering);
        t.SetDeck(Outing.Deck); t.View.Zoom = 1.5f; t.View.LookAt(Iso.ToScreen(Outing.Middle));
        Go(9f);
        await Snap("cargo_7_room_broken");
        t.View.Zoom = 3f; t.View.LookAt(Iso.ToScreen(Outing.Middle));
        await Snap("cargo_8_broken_close");
        c.Interrupt(s.EncounterCard(RouteData.Encounters.First(e => e.Id == "derelict_colossus")));
        await Snap("cargo_9_gated_card");
        while (c.Phase == DayPhase.Event) c.Choose(c.Current.Options.FindLastIndex(o => o.Enabled));
        s.Lift.Mend();
        await Snap("cargo_10_running_close");
        t.View.Zoom = 1.5f;
        t.ShowTrips = true;
        c.Interrupt(s.EncounterCard(RouteData.Encounters.First(e => e.Id == "derelict_colossus")));
        c.Choose(0);
        Go(1.2f); await Snap("cargo_11_walking_on");
        Go(1.7f); await Snap("cargo_12_aboard");
        Go(0.95f); await Snap("cargo_13_sinking");
        Go(0.45f); await Snap("cargo_14_nearly_gone");
        Go(1.6f); await Snap("cargo_15_outside");
    }

    /// <summary>The crew lift: its cage on each deck, and one ride from Deck 3 to Deck 1 step by step.</summary>
    static async Task Crew(TankScene t, Func<string, Task> snap, Action<float> go)
    {
        go(8f);
        for (int d = 0; d < 3; d++) { t.SetDeck(d); t.View.Zoom = 1.5f; go(0.2f); await snap($"crewlift_{d + 1}_deck{d + 1}"); }
        var riders = t.Crew.Where(p => p.IsHuman && !p.IsDead).Take(3).ToList();
        foreach (var p in riders) { p.Zone = Zone.Engineering; p.PlaceAt(2, new Vector2I(11 + riders.IndexOf(p), 13)); p.Forced = null; }
        var gate = Iso.ToScreen(new Vector2(9.2f, 13.6f));
        void Close(int deck) { t.SetDeck(deck); t.View.Zoom = 3f; t.View.LookAt(gate); }
        Close(2); go(0.1f);
        foreach (var p in riders) t.Assign(p, t.StationById(new[] { "radar", "radio", "terminal" }[riders.IndexOf(p)]));
        for (int i = 0; i < 600 && t.Car.Aboard < 2; i++) go(0.034f);
        await snap("crewlift_4_stepping_in");
        for (int i = 0; i < 600 && t.Car.Aboard < 3; i++) go(0.034f);
        go(0.3f); await snap("crewlift_5_aboard");
        for (int i = 0; i < 200 && t.Car.Gap > 0.45f; i++) go(0.034f);
        await snap("crewlift_6_gate_closing");
        for (int i = 0; i < 200 && t.Car.Now != CrewLift.Stage.Moving; i++) go(0.034f);
        go(0.34f); await snap("crewlift_7_leaving");
        Close(0);
        for (int i = 0; i < 400 && t.Car.Below(0) > 0.2f; i++) go(0.034f);
        await snap("crewlift_8_arriving_deck1");
        for (int i = 0; i < 400 && t.Car.Gap < 0.6f; i++) go(0.034f);
        await snap("crewlift_9_gate_opening");
        go(0.55f); await snap("crewlift_10_stepping_out");
        go(6f);
        t.View.Zoom = 1.5f;
    }
}
