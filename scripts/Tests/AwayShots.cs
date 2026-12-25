using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using IronCoffin.Away;
using IronCoffin.Core;
using IronCoffin.Phase2;

namespace IronCoffin.Tests;

/// <summary>`--away-only --all-aboard` (v0.34): the sheet at the suit lockers, Medical Post 7 walked room by room, the fight at its door, and one of each kind of other place.</summary>
public static class AwayShots
{
    public static async Task Run(TankScene t, Func<string, Task> shot)
    {
        var (s, c) = (t.Sim, t.Cycle);
        t.SetProcess(false);
        (s.ContactChance, c.StoryChance, c.BroadcastChance) = (0f, 0f, 0f);
        if (t.Aegis.AwaitingReply) t.Aegis.Answer(OrderReply.Obey);
        c.CloseTerminal();
        for (int i = 0; i < 60; i++) t.Tick(1.0 / 30.0);
        while (c.Briefing.Current is { } line) c.Briefing.Answer(line, 0);
        c.EndBriefing();
        for (int i = 0; i < 20 && c.Phase == DayPhase.Event; i++) c.Choose(c.Current.Options.FindLastIndex(o => o.Enabled));
        t.CareOpen = false;
        s.March.Done.AddRange(RouteData.Missions.TakeWhile(m => m.Id != Ward.Mission).Select(m => m.Id));
        s.GiveMission(Ward.Mission);
        s.Lift.Mend();
        s.Story.Flags.UnionWith(new[] { "ward_met", "ward_tag", "ward_line", "ward_rigs", Expeditions.OpenFlag });
        t.ShowAway = true;
        s.Batteries = 4f; s.Rifles = 2f;

        async Task Frames(int n) { for (int i = 0; i < n; i++) { if (t.Trek == null) t.Tick(1.0 / 30.0); await t.ToSignal(t.GetTree(), SceneTree.SignalName.ProcessFrame); } }
        async Task Until(Func<bool> done, int most = 900) { for (int i = 0; i < most && !done(); i++) await Frames(1); }
        async Task Stop(string showing) => await Until(() => t.Trek == null || t.Trek.Showing == showing);

        // Medical Post 7, by the cards the story already has
        c.Interrupt(StoryData.Card(s, StoryData.Event("ward_porters")));
        await Frames(6);
        await shot("away_1_lockers");
        t.KitList.First(l => l.Id == "ferret").Going = true;
        t.KitGo();
        await Until(() => t.Trek != null);
        await Frames(20);
        await shot("away_2_front_walk");
        await Stop("node");
        await shot("away_3_cabinet");
        t.Trek.Pick(0);
        await Stop("node");
        await shot("away_4_door");
        t.Trek.Pick(0);
        await Stop("node");
        await Frames(10);
        await shot("away_5_jack");
        t.Trek.Pick(t.Trek.Run.Choices().FindIndex(x => x.Enabled));
        await Frames(14);
        await shot("away_5b_working");
        await Stop("card");
        await shot("away_6_porters_card");
        t.Trek.Pick(0);
        await Frames(8);
        await shot("away_6b_outcome");
        t.Trek.Pick(0);
        await Stop("node");
        await shot("away_7_switchboard");
        t.Trek.Pick(0);
        for (int i = 0; i < 4 && t.Trek.Run.Stage != AwayStage.Card; i++) { await Stop("node"); if (t.Trek.Showing == "node") t.Trek.Pick(t.Trek.Run.Choices().Count - 1); await Until(() => t.Trek.Showing != "node" || t.Trek.Run.Stage == AwayStage.Card, 200); }
        await Stop("card");
        await shot("away_8_jars_card");
        t.Trek.Pick(1); // turn the cold off
        await Frames(8);
        t.Trek.Pick(0);
        await Stop("node");
        await shot("away_9_breach");
        t.Trek.Pick(0); // hold the ward
        await Until(() => t.Trek.FightReady);
        t.Trek.Hover = t.Trek.Run.Fight.Theirs.First().At;
        await Frames(4);
        await shot("away_10_fight");
        var k = t.Trek.Run.Fight;
        var me = t.Trek.Picked;
        var foe = k.Theirs.OrderByDescending(u => k.OddsOf(me, u).Final).First();
        t.Trek.Hover = foe.At;
        t.Trek.FightClick(foe.At);
        await Frames(7);
        await shot("away_11_shot");
        for (int i = 0; i < 16 && !k.Over; i++)
        {
            await Until(() => t.Trek.FightReady);
            t.Trek.FightKey("a");
            await Frames(18);
            if (i == 0) await shot("away_12_their_turn");
            if (i == 1) { Settings.UiScale = 1.2f; Settings.ApplyAll(); await Frames(6); await shot("away_14_fight_large"); Settings.UiScale = 1f; Settings.ApplyAll(); }
        }
        await Until(() => t.Trek.FightReady);
        await Frames(10);
        await shot("away_15_fight_over");
        t.Trek.FightKey("enter");
        await Stop("card");
        await shot("away_16_debrief");
        t.Trek.Pick(0);
        await Frames(8);
        t.Trek.Pick(0);
        await Stop("report");
        await shot("away_17_report");
        t.Trek.Pick(0);
        await Until(() => t.Trek == null);
        await Frames(30);
        await shot("away_18_back_aboard");
        for (int i = 0; i < 200 && t.TripRunning; i++) await Frames(1);

        // one of each of the other places
        foreach (var site in AwayData.Sites.Where(x => !x.Story))
        {
            t.FastAway = false;
            s.Away.Pending = site.Id;
            await Until(() => t.KitFor != null, 60);
            if (t.KitFor == null) continue;
            foreach (var l in t.KitList.Where(l => l.Robot)) l.Going = true;
            if (site == AwayData.Sites.First(x => !x.Story)) { Settings.UiScale = 1.2f; Settings.ApplyAll(); await Frames(6); await shot("away_20_lockers_large"); Settings.UiScale = 1f; Settings.ApplyAll(); }
            t.KitGo();
            await Until(() => t.Trek != null);
            await Stop("node");
            await shot($"away_{site.Id}_1");
            int seen = 1;
            for (int i = 0; i < 60 && t.Trek != null; i++)
            {
                await Until(() => t.Trek == null || t.Trek.Showing != "", 600);
                if (t.Trek == null) break;
                string showing = t.Trek.Showing;
                var run = t.Trek.Run;
                if (showing == "fight") { await Until(() => t.Trek.FightReady); if (run.Fight.Round == 1 && !run.Fight.Over) await shot($"away_{site.Id}_fight"); if (run.Fight.Over) t.Trek.FightKey("enter"); else t.Trek.FightKey("a"); await Frames(16); continue; }
                if (showing == "node" && run.RoomIndex >= seen) { seen = run.RoomIndex + 1; await shot($"away_{site.Id}_{seen}"); }
                if (showing == "node") t.Trek.Pick(run.Choices().FindIndex(x => x.Enabled && x.Option.Fight != "") is >= 0 and var f ? f : run.Choices().FindIndex(x => x.Enabled)); else t.Trek.Pick(0);
                await Frames(6);
            }
            await Until(() => t.Trek == null && !t.TripRunning, 400);
        }
    }
}
