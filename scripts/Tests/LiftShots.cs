using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;

namespace IronCoffin.Tests;

/// <summary>`--lift-only`: the cargo lift broken, its repair card, running, and a trip down and up (v0.24).</summary>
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
        if (c.Phase == DayPhase.Event) await Snap("lift_1_card");
        while (c.Phase == DayPhase.Event) c.Choose(c.Current.Options.Count - 1);
        t.CareOpen = false;
        t.SetDeck(2);
        foreach (string id in new[] { "reyes", "novak" }) if (t.Crew.FirstOrDefault(p => p.Id == id) is { } p) t.SetZone(p, Zone.Engineering);
        Go(6f);
        await Snap("lift_2_broken_deck");
        t.View.Zoom = 3f; t.View.LookAt(Iso.ToScreen(new Vector2(4.8f, 11.6f)));
        await Snap("lift_3_broken_close");
        c.Interrupt(s.EncounterCard(RouteData.Encounters.First(e => e.Id == "derelict_colossus")));
        await Snap("lift_4_gated_card");
        while (c.Phase == DayPhase.Event) c.Choose(c.Current.Options.FindLastIndex(o => o.Enabled));
        s.Lift.Mend();
        await Snap("lift_5_running_close");
        t.ShowTrips = true;
        c.Interrupt(s.EncounterCard(RouteData.Encounters.First(e => e.Id == "derelict_colossus")));
        c.Choose(0);
        Go(1.2f); await Snap("lift_6_walking_on");
        Go(1.7f); await Snap("lift_7_aboard");
        Go(0.95f); await Snap("lift_8_sinking");
        Go(0.45f); await Snap("lift_9_nearly_gone");
        Go(1.6f); await Snap("lift_10_outside");
    }
}
