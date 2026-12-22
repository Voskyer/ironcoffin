using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;

namespace IronCoffin.Tests;

/// <summary>The v0.15 screenshot walk (`--shots=DIR --mission-only`): the dispatch, battle stations, the sector map empty and drawn, an
/// encounter, a halt, the firing card, the intercom and an incoming call.</summary>
public static class MissionShots
{
    public static async Task Run(TankScene t, Func<string, Task> shot)
    {
        void Pass(float seconds) { for (int i = 0; i < seconds * 30; i++) t.Tick(1.0 / 30.0); }
        var s = t.Sim;
        Pass(1.2f); await shot("v15_dispatch_printing");
        t.Opening.Next(); await shot("v15_dispatch");
        t.Opening.Next(); Pass(5f); t.Opening.Next();
        while (t.Opening.Now is { Who: not "" } && t.Opening.Line < 6) { t.Opening.Next(); }
        Pass(1.4f); await shot("v15_battle_stations");
        t.Opening.Skip(); await shot("v15_map_empty");
        t.TakeRoad(true); await shot("v15_map_safest");
        t.TakeRoad(false); await shot("v15_map_shortest");
        t.TakeRoad(true);
        t.CommitRoad();
        t.Aegis.Answer(OrderReply.Obey);
        t.Cycle.CloseTerminal();
        t.Cycle.EndBriefing();
        t.CareOpen = false;
        Pass(10f);
        t.SetDeck(0);
        await shot("v15_deck1_walking");
        t.ToggleIntercom(); t.CallDeck(2); Pass(9f); t.CallDeck(1); Pass(9f);
        await shot("v15_intercom");
        t.ToggleIntercom();
        t.ToggleRoute(); await shot("v15_map_under_way"); t.ToggleRoute();
        await HoloShots.Run(t, shot);
        s.ContactChance = 0f; t.Cycle.StoryChance = 0f; t.Cycle.WatchDelay = 1.5f;
        foreach (string id in new[] { "own_call_sign", "hip_bearing", "walker_ridge" })
        {
            t.Cycle.Interrupt(s.EncounterCard(RouteData.Encounters.First(e => e.Id == id)));
            await shot("v15_encounter_" + id);
            t.Cycle.Choose(t.Cycle.Current.Options.FindLastIndex(o => o.Enabled));
            while (t.Cycle.Phase == DayPhase.Event) t.Cycle.Choose(0);
        }
        s.Hull = 70f; s.Heat = 60f;
        t.Cycle.Interrupt(s.HaltCard(s.March.Map.Nodes.First(n => n.Halt == "market"), new()));
        await shot("v15_halt");
        t.Cycle.Choose(t.Cycle.Current.Options.Count - 1);
        while (t.Cycle.Phase == DayPhase.Event) t.Cycle.Choose(0);
        s.Heat = 80f;
        t.EndDay();
        for (int i = 0; i < 1200 && t.Incoming == null && t.Cycle.Phase != DayPhase.Morning; i++)
        {
            t.Tick(1.0 / 30.0);
            if (t.Cycle.Phase == DayPhase.Event) t.Cycle.Choose(t.Cycle.Current.Options.FindLastIndex(o => o.Enabled));
        }
        Pass(1f);
        await shot("v15_incoming_call");
        while (s.March.Plan.Count > 1) s.March.Plan.RemoveAt(0);
        s.March.OnTarget = true; s.Events.Clear();
        for (int i = 0; i < 6000 && !(t.Cycle.Phase == DayPhase.Event && t.Cycle.Current.Kind == "target"); i++)
        {
            t.Tick(1.0 / 30.0);
            if (t.Cycle.Phase == DayPhase.Event && t.Cycle.Current.Kind != "target") t.Cycle.Choose(t.Cycle.Current.Options.FindLastIndex(o => o.Enabled));
            else if (t.Cycle.Phase == DayPhase.Morning) { if (t.Aegis.AwaitingReply) t.Aegis.Answer(OrderReply.Obey); t.Cycle.CloseTerminal(); t.Cycle.EndBriefing(); t.EndDay(); }
        }
        await shot("v15_firing_card");
    }
}
