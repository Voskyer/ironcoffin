using System;
using System.Linq;
using System.Threading.Tasks;
using IronCoffin.Core;
using IronCoffin.Phase2;

namespace IronCoffin.Tests;

/// <summary>The Steward part of the screenshot walk: sealed, dormant, booting, awake, at work, hostile.</summary>
public static class StewardShots
{
    public static async Task Run(TankScene t, Func<string, Task> shot)
    {
        void Pass(float seconds) { for (int i = 0; i < seconds * 30; i++) t.Tick(1.0 / 30.0); }
        var two = t.Crew.Where(c => c.IsSteward).ToArray();
        t.CareOpen = false;
        t.Select(null);
        t.SetDeck(2);
        await shot("steward_1_sealed");
        t.Sim.DiscoverStewards();
        Pass(0.5f);
        await shot("steward_2_dormant");
        t.Sim.ActivateStewards();
        Pass(1.6f);
        await shot("steward_3_boot");
        Pass(4f);
        await shot("steward_4_awake");
        t.OpenFile(two[1]);
        t.Talk("trial");
        await shot("steward_4b_unit_file");
        t.CloseFile();
        t.Assign(two[0], t.StationById("hullhatch"));
        t.Assign(two[1], t.StationById("coolant"));
        Pass(2.5f);
        await shot("steward_5_walking");
        Pass(15f);
        await shot("steward_6_working");
        t.Assign(two[0], t.StationById("radar"));
        t.Assign(two[1], t.StationById("scope"));
        Pass(30f);
        t.SetDeck(0);
        await shot("steward_7_deck1");
        t.SetDeck(2);
        t.Assign(two[0], t.StationById("bay1"));
        t.MoveTo(two[1], GridPos.Of(2, new Godot.Vector2I(12, 11)));
        Pass(30f);
        t.Sim.Story.Stage = StewardStage.Interfering;
        Pass(1.5f);
        await shot("steward_8_hostile");
        // both on the same deck, each with its own panel text, and the board that posts them
        t.SetZone(two[0], Zone.Engineering);
        t.SetZone(two[1], Zone.Engineering);
        t.Select(two[1]);
        t.ToggleDuty();
        await shot("steward_9_duty_board");
        t.ToggleDuty();
        t.Select(null);
    }
}
