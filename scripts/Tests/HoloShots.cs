using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase1;
using IronCoffin.Phase2;
using IronCoffin.UI;

namespace IronCoffin.Tests;

/// <summary>v0.16 screenshots: the alarm light at the bottom and the top of a breath, and the hologram on the sector map standing by, held
/// by Silent Running, walking and halted. Part of `--mission-only`.</summary>
public static class HoloShots
{
    const double Dt = 1.0 / 30.0;

    public static async Task Light(ShipScene ship, Func<string, Task> shot)
    {
        foreach (var (name, at) in new[] { ("low", 1f), ("high", 0.5f) })
        {
            float want = Mathf.Ceil((ShipScene.Duration - ship.TimeLeft) / AlertGlow.Period) + at;
            while (ShipScene.Duration - ship.TimeLeft < want * AlertGlow.Period) ship.Tick(Dt);
            await shot("v16_scramble_light_" + name);
        }
    }

    public static async Task Run(TankScene t, Func<string, Task> shot)
    {
        var (s, c) = (t.Sim, t.Cycle);
        var m = s.March;
        string keep = Json.Stringify(m.Capture());
        void Walk(float seconds) { for (float x = 0; x < seconds; x += (float)Dt) t._Process(Dt); }
        // held by Silent Running, on the deck and on the map
        t.ToggleSilent(); Walk(0.5f);
        await shot("v18_silent_held");
        t.ToggleRoute(); await shot("v18_map_silent"); t.ToggleRoute();
        t.ToggleSilent();
        t.ToggleRoute(); await shot("v18_map_standing_by"); t.ToggleRoute();
        // a watch in progress, then the same place with work under way
        c.WatchDelay = 12f; c.StoryChance = 0f; c.BroadcastChance = 0f; s.ContactChance = 0f;
        t.EndDay(); t.ToggleRoute(); Walk(7.7f);
        await shot("v18_map_walking");
        m.Step(); m.Rested.Add(m.At); m.Delay = 1; Walk(1f);
        await shot("v18_map_halted");
        t.ToggleRoute();
        m.Restore(Json.ParseString(keep).AsGodotDictionary());
        c.WatchDelay = 0f;
        for (int i = 0; i < 2000 && !t.Planning; i++) { t.Tick(Dt); t.CarryOn(); if (c.Phase == DayPhase.Event) c.Choose(c.Current.Options.FindLastIndex(o => o.Enabled)); }
        m.Restore(Json.ParseString(keep).AsGodotDictionary());
        c.WatchDelay = 2.4f;
    }
}
