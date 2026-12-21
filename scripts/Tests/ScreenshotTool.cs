using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Tests;

/// <summary>Dev helper: `godot --path . -- --shots=<dir>` stages Phase 1 and each tank deck, saves PNGs, quits.</summary>
public partial class ScreenshotTool : Node
{
    public Main Main;
    public string Dir;
    int _frame;

    public override async void _Ready()
    {
        Main.StartScramble();
        var ship = Main.Ship;
        var st = Main.State;
        // stage: grab a few items, wake someone, mid-countdown
        ship.TryPickUp(ship.Loot.First(l => l.Def.Id == "shells"));
        ship.TryPickUp(ship.Loot.First(l => l.Def.Id == "pucks"));
        ship.Wake(st.Crew[2]);
        st.Commander.Pos = new Vector2(8, 9);
        for (int i = 0; i < 30 * 38; i++) ship.Tick(1.0 / 30.0);
        st.Commander.Pos = new Vector2(10, 12);
        await Shot("phase1_scramble");

        Main.InstantTransitions = true;
        st.Commander.PlaceAt(0, new Vector2I(27, 8));
        ship.Seal();
        var t = Main.Tank;
        t.Assign(t.Crew[1], t.StationById("radar"));
        t.Assign(t.Crew[0], t.StationById("reactor"));
        t.Assign(t.Crew[^1], t.StationById("scope"));
        for (int i = 0; i < 30 * 30; i++) t.Tick(1.0 / 30.0);
        t.Mother.NextOrderIn = 0; t.Tick(0.1);
        t.Select(t.Crew[0]);
        for (int d = 0; d < 3; d++) { t.SetDeck(d); await Shot($"phase2_deck{d + 1}"); }
        t.Sim.SetSilentRunning(true);
        t.SetDeck(2);
        await Shot("phase2_silent_running");
        GetTree().Quit();
    }

    async System.Threading.Tasks.Task Shot(string name)
    {
        for (int i = 0; i < 4; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var img = GetViewport().GetTexture().GetImage();
        img.SavePng($"{Dir}/{name}.png");
        GD.Print($"saved {name}");
    }
}
