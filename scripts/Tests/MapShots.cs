using System;
using System.Linq;
using System.Threading.Tasks;
using IronCoffin.Phase2;

namespace IronCoffin.Tests;

/// <summary>`--map-only`: the sector map of each circle, with the hull part of the way along a bend.</summary>
public static class MapShots
{
    public static async Task Run(TankScene t, Func<string, Task> shot)
    {
        var s = t.Sim;
        while (t.Cycle.Phase == DayPhase.Event) t.Cycle.Choose(t.Cycle.Current.Options.FindLastIndex(o => o.Enabled));
        t.CloseSheets();
        t.Guide.Shut(s);
        foreach (var m in RouteData.Missions.Where(m => !m.Repeat || m.Id == "long_patrol"))
        {
            s.GiveMission(m.Id);
            if (m.Lure != "") s.March.Used.Add(m.Lure);
            s.March.Take(s.March.Map.Shortest);
            s.March.Underway = s.March.Committed = true;
            s.March.Walked = Math.Min(1, s.March.Leg.Watches - 1);
            if (!t.RouteOpen) t.ToggleRoute();
            await shot($"map_{m.Layer}_{m.Id}");
        }
    }
}
