using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;

namespace IronCoffin.Tests;

/// <summary>From the range on (`--mission-only`): the shot, the ping, the Small Mercy, the new course, the first supper, a full
/// personnel file, an ambush at the gunnery station, and the codex with earned pages.</summary>
public static class CampaignShots
{
    const float Dt = 1f / 30f;

    public static async Task Run(TankScene t, Func<string, Task> shot)
    {
        var s = t.Sim;
        void Pass(float seconds) { for (int i = 0; i < seconds * 30; i++) t.Tick(Dt); }
        var seen = new HashSet<string>();
        for (int i = 0; i < 6000 && !(t.Planning && s.MustPlot); i++)
        {
            if (t.Cycle.Phase == DayPhase.Event)
            {
                if (seen.Add(t.Cycle.Current.Title)) await shot($"twist_{seen.Count}");
                t.Cycle.Choose(t.Cycle.Current.Options.FindIndex(o => o.Enabled));
            }
            else if (t.Cycle.Phase == DayPhase.Action) { if (s.Sights.Now != null) Gunner.Fight(s, t.Cycle, t.Scope); if (t.Cycle.Phase == DayPhase.Action) t.CarryOn(); t.Tick(Dt); }
            else t.Tick(Dt);
        }
        await shot("new_course");
        t.TakeRoad(true);
        t.CommitRoad();
        t.SetDeck(1);
        Pass(12f); await shot("first_supper");
        while (t.Cycle.Briefing.Current is { } line) t.Cycle.Briefing.Answer(line, 0);
        t.Cycle.EndBriefing();
        for (int i = 0; i < 9000 && t.Cycle.Phase != DayPhase.Morning; i++)
        {
            t.Tick(Dt);
            if (t.Cycle.Phase == DayPhase.Event) t.Cycle.Choose(t.Cycle.Current.Options.FindIndex(o => o.Enabled));
            else if (t.Cycle.Phase == DayPhase.Action) t.CarryOn();
        }
        await shot("mission_2_morning");
        if (t.Aegis.AwaitingReply) t.Aegis.Answer(OrderReply.Obey);
        t.Cycle.CloseTerminal();
        while (t.Cycle.Briefing.Current is { } said) t.Cycle.Briefing.Answer(said, 0);
        t.Cycle.EndBriefing();
        t.CareOpen = false;
        s.Story.Flags.Add("stewards_discovered");
        t.SetDeck(0);
        t.OpenFile(t.Crew.First(c => c.Id == "kessler")); Pass(1f);
        await shot("file_full");
        t.CloseFile();
        s.Shells = 6f; s.Ammo = 9f;
        await GunneryShots.Ambush(t, shot);
        t.OpenCodex(); await shot("codex_earned");
    }
}
