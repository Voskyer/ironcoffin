using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using IronCoffin.Core;
using IronCoffin.Mercy;
using IronCoffin.Phase2;

namespace IronCoffin.Tests;

/// <summary>`--mercy-only`: the call, the march off the road, the cards at the dry lock, the 90 seconds inside the Small Mercy, and the
/// people on Deck 2 afterwards.</summary>
public static class MercyShots
{
    public static async Task Run(Main main, TankScene t, Func<string, Task> shot)
    {
        var s = t.Sim;
        async Task Frames(int n) { for (int i = 0; i < n; i++) await t.ToSignal(t.GetTree(), SceneTree.SignalName.ProcessFrame); }
        t.CloseFile();
        t.CareOpen = false;
        t.Guide.Shut(s);
        t.Select(null);
        while (t.Cycle.Phase == DayPhase.Event) t.Cycle.Choose(t.Cycle.Current.Options.Count - 1);
        s.Story.Flags.UnionWith(new[] { "ally_met", "ally_talking" });
        s.Rations = 40f; s.Water = 40f; s.Shells = 6f;
        t.SetDeck(0);
        t.Cycle.Interrupt(StoryData.Card(s, StoryData.Event("ally_distress")));
        await shot("mercy_1_distress");
        t.Cycle.Choose(0);
        await shot("mercy_2_answered");
        while (t.Cycle.Phase == DayPhase.Event) t.Cycle.Choose(0);
        await shot("mercy_3_off_the_road");
        s.March.Detour = 0; s.March.DetourThen = "";
        t.Cycle.Interrupt(StoryData.Card(s, StoryData.Event("mercy_arrival")));
        await shot("mercy_4_arrival");
        t.Cycle.Choose(1);
        t.Cycle.Choose(0);
        await shot("mercy_5_one_step");
        t.Cycle.Choose(0);
        await shot("mercy_6_go");
        t.Cycle.Choose(0);
        await Frames(4);
        var away = t.Away;
        await shot("mercy_run_0_brief");
        away.Begin();
        var bot = new MercyTests.Bot(away.Run);
        // the scene's own clock is running as well, so the bot only steers and the frames are taken as they come
        void Step(float seconds) { for (float x = 0f; x < seconds; x += 1f / 30f) away.Tick(1f / 30f); }
        Step(1.2f);
        await shot("mercy_run_1_in");
        bot.Do("hask");
        Step(0.3f);
        await shot("mercy_run_2_hask");
        bot.Go(MercyPlan.Door + Vector2I.Down);
        away.DebugHold = true; Step(6f);
        await shot("mercy_run_3_cutting");
        bot.Hold(() => away.Run.DoorOpen);
        away.DebugHold = false; Step(0.4f);
        await shot("mercy_run_4_door_open");
        bot.Go(MercyPlan.Places["renn"].at);
        away.DebugHold = true; Step(1.5f);
        await shot("mercy_run_5_renn");
        bot.Hold(() => away.Run.Job("renn").Finished);
        away.DebugHold = false;
        bot.Do("wick"); bot.Do("goat"); bot.Do("log"); bot.Do("marrow");
        bot.Go(new Vector2I(6, 5));
        Step(0.2f);
        await shot("mercy_run_6_carrying");
        bot.Go(MercyPlan.Hatch[1]);
        bot.Wait(() => away.Run.Wait == "");
        Step(0.2f);
        await shot("mercy_run_7_hatch");
        away.Run.Seal();
        for (int i = 0; i < 60 && t.Away != null; i++) away.Tick(1f / 30f);
        await Frames(4);
        await shot("mercy_7_after");
        t.Cycle.Choose(0);
        await shot("mercy_8_taken_in");
        while (t.Cycle.Phase == DayPhase.Event) t.Cycle.Choose(0);
        t.SetDeck(Passengers.Deck);
        t.View.Frame(t.Decks[Passengers.Deck], false, recentre: true);
        await Frames(3);
        await shot("mercy_9_deck2");
        t.Click(Iso.ToScreen(Passengers.Cells["renn"]) + new Vector2(0, -20));
        await shot("mercy_9_talk");
        while (t.Cycle.Phase == DayPhase.Event) t.Cycle.Choose(1);
    }
}
