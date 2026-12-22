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
        MercyRoll.Force = MercyRoll.Everyone();
        MercyRoll.Force.Alive.Remove("wick"); // one of them was dead before we came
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
        void Grab(Func<MercyLoot, bool> which)
        {
            if (away.Run.Loot.FirstOrDefault(which) is not { } it) return;
            bot.Go(it.Cell);
            away.DebugHold = false; Step(0.05f); away.DebugHold = true; Step(0.05f); away.DebugHold = false;
        }
        Step(1.2f);
        await shot("mercy_run_1_in");
        Grab(l => l.Def.Id == "spares"); Grab(l => l.Def.Id == "ration");
        Step(0.2f);
        await shot("mercy_run_1b_loot");
        bot.Go(MercyPlan.Hatch[1]); Step(0.2f);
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
        bot.Do("log"); bot.Do("goat");
        Grab(l => l.Def.Id == "shells" && l.Cell.Y < MercyPlan.Bulkhead);
        bot.Go(MercyPlan.Places["wick"].at + Vector2I.Down); Step(0.2f);
        await shot("mercy_run_5b_gone");
        bot.Go(MercyPlan.Places["ledger"].at); away.DebugHold = true; Step(1.5f);
        await shot("mercy_run_5c_chest");
        away.DebugHold = false;
        bot.Do("ledger"); bot.Do("marrow");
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
        s.Cheer("marrow", -30f); s.Cheer("goat", 40f);
        t.CareOpen = true;
        await Frames(3);
        await shot("mercy_10_care_sheet");
        t.CareOpen = false;
        t.Cycle.Interrupt(StoryData.Card(s, StoryData.Event("ledger_read")));
        await shot("mercy_11_ledger");
        t.Cycle.Choose(0); t.Cycle.Choose(0);
        t.Cycle.Interrupt(StoryData.Card(s, StoryData.Event("ledger_back_page")));
        await shot("mercy_12_back_page");
        t.Cycle.Choose(0); t.Cycle.Choose(0);
        Lore.Unlock(s);
        t.OpenCodex();
        await Frames(3);
        await shot("mercy_13_codex");
        MercyRoll.Force = null;
    }
}
