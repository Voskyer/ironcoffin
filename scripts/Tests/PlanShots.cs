using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;
using IronCoffin.UI;

namespace IronCoffin.Tests;

/// <summary>`--plans-only`: the two sheets that show the crew what they were not told: the hull's drawing (masked, doubted, put right) and the
/// hacked log with its depth marker at every circle; and the status lines of the deck beside them.</summary>
public static class PlanShots
{
    public static async Task Run(TankScene t, Func<string, Task> shot)
    {
        var s = t.Sim;
        while (t.Cycle.Phase == DayPhase.Event) t.Cycle.Choose(t.Cycle.Current.Options.FindLastIndex(o => o.Enabled));
        t.CloseSheets();
        t.Guide.Shut(s);
        t.Select(null);
        t.SetDeck(0);
        await shot("plan_hud");
        var plan = t.GetChildren().OfType<FloorLogPanel>().First();
        s.Story.Flags.RemoveWhere(f => f.StartsWith("door_open_"));
        s.Story.Flags.Add("listened_1c");
        t.TogglePlan();
        plan.Turn(1);
        await shot("plan_deck1_masked");
        plan.Turn(3);
        await shot("plan_deck3_masked");
        plan.Turn(4);
        await shot("plan_deck4_masked");
        foreach (var d in TankLayout.Doors) s.Story.Flags.Add(Rooms.Flag(d.id));
        foreach (var r in HackLog.Reels) s.Story.Flags.Add(HackLog.Flag(r));
        s.Story.Flags.UnionWith(new[] { "stewards_discovered", "log_open" });
        plan.Turn(2);
        plan.Press(1);
        await shot("plan_deck2_true");
        plan.Turn(0);
        plan.Press(0);
        await shot("plan_deck0_true");
        t.TogglePlan();

        foreach (var r in HackLog.Reels) s.Story.Flags.Remove(HackLog.Flag(r));
        var log = t.GetChildren().OfType<HackLogPanel>().First();
        t.ToggleLog();
        foreach (var m in RouteData.Missions.Where(m => !m.Repeat))
        {
            s.GiveMission(m.Id);
            if (m.Lure != "") s.March.Used.Add(m.Lure);
            foreach (var r in HackLog.Reels.Where(r => HackLog.InReach(s, r))) log.Press(r);
            t.LogOpen = true;
            await shot($"log_{s.March.Layer}_{m.Id}");
        }
    }
}
