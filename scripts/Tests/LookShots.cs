using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase1;
using IronCoffin.Phase2;

namespace IronCoffin.Tests;

/// <summary>`--looks-only` (add `--female` for the other Hale): Hale's introduction, then the first morning in uniform on every deck, the
/// table, a personnel file, and the mortar, periscope and drill seats close up.</summary>
public static class LookShots
{
    public static async Task Intro(ShipScene ship, Func<string, Task> shot)
    {
        while (ship.Opening.Beat.Id == "hale" && ship.Opening.Shown < 3) ship.Opening.Advance();
        for (int i = 0; i < 150; i++) ship.Tick(1.0 / 30.0);
        await shot("look_hale_intro");
    }

    public static async Task Run(TankScene t, Func<string, Task> shot)
    {
        var s = t.Sim;
        void Wait(int frames) { for (int i = 0; i < frames; i++) t.Tick(1.0 / 30.0); }
        void Skip() { while (t.Cycle.Phase == DayPhase.Event) t.Cycle.Choose(t.Cycle.Current.Options.FindLastIndex(o => o.Enabled)); }
        t.Cycle.WatchDelay = 0.05f; t.Cycle.StoryChance = 0f; s.ContactChance = 0f;
        if (t.Aegis.AwaitingReply) t.Aegis.Answer(OrderReply.Obey);
        t.Cycle.CloseTerminal();
        while (t.Cycle.Briefing.Current is { } line) t.Cycle.Briefing.Answer(line, 0);
        t.Cycle.EndBriefing();
        t.CareOpen = false;
        Wait(200);
        t.SetDeck(0);
        async Task Close(Vector2I cell, Vector2 off, string name)
        {
            float zoom = t.View.Node.Zoom.X;
            t.View.Node.Position = Iso.ToScreen(cell) + off;
            t.View.Node.Zoom = Vector2.One * 3f;
            await shot(name);
            t.View.Node.Zoom = Vector2.One * zoom;
        }
        var rider = t.Crew.First(c => c.Id == "brandt");
        t.Assign(rider, t.StationById(SimBay.Id));
        Wait(500);
        await shot("look_day1_deck1");
        await Close(new(3, 12), new(20, -40), "look_mortar");
        await Close(new(7, 6), new(0, -40), "look_periscope");
        await Close(SimBay.Cells[0], new(0, -30), "look_drill_seats");
        t.Assign(rider, null);
        t.EndDay();
        for (int i = 0; i < 9000 && t.Cycle.Phase != DayPhase.Morning; i++) { Wait(1); t.CarryOn(); Skip(); }
        await shot("look_day2_terminal");
        if (t.Aegis.AwaitingReply) t.Aegis.Answer(OrderReply.Obey);
        t.Cycle.CloseTerminal();
        t.SetDeck(1);
        Wait(400);
        await shot("look_day2_breakfast");
        while (t.Cycle.Briefing.Current is { } line) t.Cycle.Briefing.Answer(line, 0);
        t.Cycle.EndBriefing();
        t.CareOpen = false;
        Wait(300);
        for (int d = 0; d < 3; d++) { t.SetDeck(d); await shot($"look_day2_deck{d + 1}"); }
        foreach (string id in new[] { "hale", "brandt" }) { t.OpenFile(t.Crew.First(c => c.Id == id)); await shot("look_file_" + id); }
        t.CloseFile();
    }
}
