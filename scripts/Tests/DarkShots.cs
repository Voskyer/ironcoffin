using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;
using IronCoffin.UI;
using Shutdown = IronCoffin.Phase2.Shutdown;

namespace IronCoffin.Tests;

/// <summary>`--dark-only --all-aboard` (v0.32): the science rig on the map and on its cards, the vote, the drawers being pulled, and what the hull looks like
/// once the terminal is dark. `--cap-only --all-aboard` is the same hull with twenty people aboard (see <see cref="CapTests"/>).</summary>
public static class DarkShots
{
    public static bool Full => OS.GetCmdlineUserArgs().Contains("--cap-only");

    static void Morning(TankScene t, float seconds)
    {
        if (t.Aegis.AwaitingReply) t.Aegis.Answer(OrderReply.Obey);
        t.Cycle.CloseTerminal();
        for (float f = 0; f < seconds; f += 1f / 30f) t.Tick(1.0 / 30.0);
    }

    static void Plan(TankScene t)
    {
        var c = t.Cycle;
        while (c.Briefing.Current is { } line) c.Briefing.Answer(line, 0);
        c.EndBriefing();
        for (int i = 0; i < 20 && c.Phase == DayPhase.Event; i++) c.Choose(c.Current.Options.FindLastIndex(o => o.Enabled));
        t.CareOpen = false;
    }

    public static async Task Cap(TankScene t, Func<string, Task> shot)
    {
        t.SetProcess(false);
        async Task Snap(string name) { t.QueueRedraw(); await shot(name); }
        (t.Sim.ContactChance, t.Cycle.StoryChance) = (0f, 0f);
        t.Sim.DiscoverStewards(); t.Sim.ActivateStewards();
        if (t.Cycle.Phase == DayPhase.Planning) t.EndDay();
        for (int i = 0; i < 9000 && t.Cycle.Phase != DayPhase.Morning; i++)
        {
            t.Tick(1.0 / 30.0);
            if (t.Cycle.Phase == DayPhase.Event) t.Cycle.Choose(t.Cycle.Current.Options.FindLastIndex(o => o.Enabled));
            else if (t.Cycle.Phase == DayPhase.Action) t.CarryOn();
        }
        Morning(t, 30f);
        await Snap("cap_01_breakfast");
        Plan(t);
        for (int i = 0; i < 300; i++) t.Tick(1.0 / 30.0);
        t.SetDeck(1); await Snap("cap_02_deck");
        t.CareOpen = true; await Snap("cap_03_care");
        t.CareOpen = false; t.ToggleDuty(); await Snap("cap_04_duty");
        t.ToggleDuty();
    }

    public static async Task Run(TankScene t, Func<string, Task> shot)
    {
        var (s, c) = (t.Sim, t.Cycle);
        t.SetProcess(false);
        async Task Snap(string name) { t.QueueRedraw(); await shot(name); }
        (s.ContactChance, c.StoryChance, c.BroadcastChance) = (0f, 0f, 0f);
        void Go(float seconds) { for (float f = 0; f < seconds; f += 1f / 30f) t.Tick(1.0 / 30.0); }
        Morning(t, 2f);
        Plan(t);

        s.March.Done.AddRange(new[] { "live_fire", "relay_mast", "blind_zone", "long_table", "bone_yard" });
        s.GiveMission("salt_cistern");
        s.March.Take(s.March.Map.Shortest);
        s.March.Underway = s.March.Committed = true;
        s.Story.Flags.UnionWith(new[] { "rig_seen", "rig_boarded", "rig_memo", "rig_spawn", "rook_turned", "proof_hunger", "proof_hazards", "vault_found" });
        foreach (var id in new[] { "rig_lock", "rig_hall", "rig_rook", "aegis_vote" }) await Card(id, "dark_1_" + id);
        t.ToggleRoute(); Go(0.5f); await Snap("dark_2_map_rig"); t.ToggleRoute();

        var view = t.GetChildren().OfType<ShutdownView>().First();
        s.Shutdown.Do("start");
        c.Interrupt(StoryData.Card(s, StoryData.Event("drawer_1")));
        for (int n = 1; n <= Shutdown.Drawers; n++)
        {
            view._Process(0.03);
            if (n == 1) { for (int i = 0; i < 90; i++) view._Process(1.0 / 30.0); await Snap("dark_3_drawer_1_typing"); }
            view.Finish(); view._Process(0.03);
            if (n is 1 or 3 or 6 or 8) await Snap($"dark_3_drawer_{n}");
            for (int i = 0; i < 9 && !s.Dark && c.Current?.Drawer != n + 1; i++) { if (c.Phase == DayPhase.Event) c.Choose(0); else c.Tick(0.1); }
        }
        while (c.Phase == DayPhase.Event) c.Choose(c.Current.Options.Count - 1);
        Go(1f); t._Process(0.03);
        t.SetDeck(0); await Snap("dark_4_deck1");
        t.ToggleRoute(); await Snap("dark_5_map_silent"); t.ToggleRoute();
        t.EndDay();
        for (int i = 0; i < 9000 && c.Phase != DayPhase.Morning; i++)
        {
            t.Tick(1.0 / 30.0);
            if (c.Phase == DayPhase.Event) c.Choose(c.Current.Options.FindLastIndex(o => o.Enabled));
            else if (c.Phase == DayPhase.Action) t.CarryOn();
        }
        await Snap("dark_6_log_typing");
        for (int i = 0; i < 240; i++) await t.ToSignal(t.GetTree(), SceneTree.SignalName.ProcessFrame);
        await Snap("dark_7_log");

        async Task Card(string id, string name)
        {
            c.Interrupt(StoryData.Card(s, StoryData.Event(id)));
            await Snap(name);
            while (c.Phase == DayPhase.Event) c.Choose(c.Current.Options.FindLastIndex(o => o.Enabled));
            s.Events.Clear();
        }
    }
}
