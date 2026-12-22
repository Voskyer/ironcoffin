using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase1;
using IronCoffin.Phase2;
using IronCoffin.UI;

namespace IronCoffin.Tests;

/// <summary>v0.16 screenshots: the alarm light at the bottom and the top of a breath, and the hologram on the sector map setting off,
/// between two places, halted and catching up. Part of `--mission-only`.</summary>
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
        var m = t.Sim.March;
        var view = t.GetChildren().OfType<RoutePanel>().First().View;
        void Walk(float seconds) { for (float s = 0; s < seconds; s += (float)Dt) view._Process(Dt); }
        string keep = Json.Stringify(m.Capture());
        t.ToggleRoute();
        Walk(0.1f);
        m.Walked = 1; Walk(0.7f); await shot("v16_map_walking");
        int stop = m.Plan[1];
        m.Step(); m.Rested.Add(stop); Walk(8f); await shot("v16_map_halted");
        m.Step(); Walk(1.3f); await shot("v16_map_catching_up");
        Walk(6f);
        t.ToggleRoute();
        m.Restore(Json.ParseString(keep).AsGodotDictionary());
        t.ToggleRoute(); Walk(0.1f); t.ToggleRoute();
    }
}
