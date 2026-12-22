using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;

namespace IronCoffin.Tests;

/// <summary>The v0.14 part of the screenshot walk: a gun drill in the pods, a full table close up, a file speaking (crew, CANTOR, WARDEN), every corner of the plates.</summary>
public static class PolishShots
{
    public static async Task Run(TankScene t, Func<string, Task> shot)
    {
        void Pass(float seconds) { for (int i = 0; i < seconds * 30; i++) t.Tick(1.0 / 30.0); }
        var humans = t.Crew.Where(c => c.IsHuman).ToList();
        t.CareOpen = false;
        void Send(CrewMember c, string station)
        {
            c.Forced = c.AssignedStation = null; c.Post = null;
            t.Assign(c, t.StationById(station));
        }
        foreach (var c in humans.Skip(1).Take(3)) Send(c, SimBay.Id);
        Pass(24f);
        t.Select(null);
        t.SetDeck(0);
        for (int i = 0; i < 8; i++) t.View.Step(1);
        t.View.Pan(new Vector2(-1f, 0.6f), 0.35f);
        await shot("v14_drill_pods");
        foreach (var (name, way) in new[] { ("port", new Vector2(-1, 0)), ("starboard", new Vector2(1, 0)) })
            for (int d = 0; d < 3; d++)
            {
                t.SetDeck(d);
                t.View.Pan(way, 3f);
                await shot($"v14_plates_deck{d + 1}_{name}");
            }
        foreach (var c in humans) { c.Forced = null; Send(c, "dining"); }
        Pass(30f);
        t.SetDeck(1);
        t.Select(null);
        for (int i = 0; i < 6; i++) { Pass(2.3f); await shot($"v14_table_{i}"); }
        for (int i = 0; i < 8; i++) t.View.Step(-1);

        async Task Say(CrewMember c, string subject, string name)
        {
            t.OpenFile(c);
            t.Talk(subject);
            for (int i = 0; i < 60 && t.Voice is { Mouth: < 3 }; i++) t.Tick(0.02);
            t.Voice?.Tick(0.7f);
            for (int i = 0; i < 60 && t.Voice is { Mouth: < 2 }; i++) t.Voice.Tick(0.02f);
            await shot(name);
            if (name.EndsWith("reyes")) for (int k = 0; k < 6; k++) { t.Voice?.Tick(0.05f); await shot($"{name}_{k}"); }
            t.CloseFile();
        }
        await Say(humans[1], "outside", "v14_speaking_okafor");
        await Say(humans[3], "outside", "v14_speaking_reyes");
        t.InspectBay();
        while (t.Cycle.Phase == DayPhase.Event) t.Cycle.Choose(t.Cycle.Current.Options.FindIndex(o => o.Enabled));
        Pass(6f);
        foreach (var unit in t.Crew.Where(c => c.IsSteward)) await Say(unit, "report", "v14_speaking_" + unit.Id);
        // the sheets at the largest UI scale: all of them end above the strip
        Settings.UiScale = 1.2f;
        Settings.Commit();
        t.CareOpen = true;
        await shot("v14_big_crew_care");
        t.OpenFile(humans[1]);
        await shot("v14_big_file");
        t.ToggleDuty();
        await shot("v14_big_duty");
        t.ToggleGuns();
        await shot("v14_big_guns");
        t.ToggleRadio();
        await shot("v14_big_radio");
    }
}
