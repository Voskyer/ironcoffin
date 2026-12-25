using System;
using System.Linq;
using System.Threading.Tasks;
using IronCoffin.Core;
using IronCoffin.Phase2;

namespace IronCoffin.Tests;

/// <summary>`--ward-only --all-aboard` (v0.33): the cards of Medical Post 7, with their paintings, as the Commander sees them.</summary>
public static class WardShots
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
        s.Story.Flags.UnionWith(new[] { "ward_met", "ward_tag", "ward_line" });
        await Show("0_call", s.EncounterCard(RouteData.Encounters.First(e => e.Id == "ward_call")));
        foreach (var (id, n) in new[] { "books", "bells", "back", "porters", "jars", "face", "ask", "debrief", "new_bed" }.Select((id, n) => (id, n + 1)))
            await Show($"{n}_{id}", StoryData.Card(s, StoryData.Event("ward_" + id)));

        Settings.UiScale = 1.2f; Settings.ApplyAll();
        await Show("large_jars", StoryData.Card(s, StoryData.Event("ward_jars")));
        await Show("large_face", StoryData.Card(s, StoryData.Event("ward_face")));

        async Task Show(string name, GameEvent card)
        {
            c.Interrupt(card);
            for (int i = 0; i < 8; i++) await t.ToSignal(t.GetTree(), Godot.SceneTree.SignalName.ProcessFrame);
            var modal = t.GetChildren().OfType<UI.EventModal>().First();
            foreach (var b in modal.FindChildren("*", "Button", true, false).OfType<Godot.Button>().Where(b => b.IsVisibleInTree()))
                if (b.GetGlobalTransform().Origin.Y + b.Size.Y * b.GetGlobalTransform().Scale.Y > t.GetViewport().GetVisibleRect().Size.Y - UI.UiRoot.Strip * Settings.UiScale) Godot.GD.PrintErr($"OFF THE SCREEN: {name}: {b.Text}");
            t.QueueRedraw();
            await shot("ward_" + name);
            card.Then = null;
            for (int i = 0; i < 9 && c.Phase == DayPhase.Event; i++) { c.Current.Then = null; c.Choose(c.Current.Options.FindLastIndex(o => o.Enabled)); }
            s.Events.Clear();
        }
    }
}
