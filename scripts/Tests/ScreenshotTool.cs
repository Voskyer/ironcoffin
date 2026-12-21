using System.Linq;
using System.Threading.Tasks;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;
using IronCoffin.UI;

namespace IronCoffin.Tests;

/// <summary>Dev helper: `godot --path . -- --shots=<dir>` walks the menu, Phase 1 and the tank, saves PNGs, quits.
/// It hangs off the root window so it survives the menu -> game scene change.</summary>
public partial class ScreenshotTool : Node
{
    public string Dir;

    public override async void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        Settings.Path = "user://shots_settings.cfg";
        SaveGame.Path = "user://shots_save.json";
        Settings.Defaults();
        Settings.ApplyAll();
        var menu = (MainMenu)GetTree().CurrentScene;
        await Shot("main_menu");
        menu.ShowOptions(true);
        await Shot("options_display");
        menu.Options.Show(1);
        await Shot("options_audio");
        menu.Options.Show(2);
        await Shot("options_controls");
        menu.ShowOptions(false);
        menu.NewRun();
        for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        var main = (Main)GetTree().CurrentScene;
        var ship = main.Ship;
        var st = main.State;
        // stage: grab a few items, wake someone, mid-countdown
        ship.TryPickUp(ship.Loot.First(l => l.Def.Id == "shells"));
        ship.TryPickUp(ship.Loot.First(l => l.Def.Id == "pucks"));
        ship.Wake(st.Crew[2]);
        st.Commander.Pos = new Vector2(8, 9);
        for (int i = 0; i < 30 * 38; i++) ship.Tick(1.0 / 30.0);
        st.Commander.Pos = new Vector2(10, 12);
        await Shot("phase1_scramble");
        main.Pause.Toggle();
        await Shot("pause_menu");
        main.Pause.Toggle();

        main.InstantTransitions = true;
        st.Commander.PlaceAt(0, new Vector2I(27, 8));
        foreach (var c in st.Crew.Where(c => c.Id != "volkova")) c.Status = CrewStatus.Boarded;
        ship.Seal();
        var t = main.Tank;
        t.Cycle.WatchDelay = 0.05f;
        t.SetDeck(2);
        for (int i = 0; i < 20; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await Shot("phase2_terminal_printing");
        t.GetChildren().OfType<TerminalOverlay>().First().SkipPrint();
        await Shot("phase2_morning_terminal");
        t.Aegis.Answer(OrderReply.Obey);
        // show a fuller table than one woken crewmate
        t.Cycle.CloseTerminal();
        for (int i = 0; i < 30 * 12; i++) t.Tick(1.0 / 30.0);
        t.Cycle.Briefing.Answer(t.Cycle.Briefing.Current, 0);
        await Shot("phase2_briefing");
        t.Cycle.EndBriefing();
        t.Crew[1].Food = Share.Extra;
        t.Crew[0].Food = Share.Reduced;
        t.Sim.SetCare(CareKind.Shower, t.Crew[1], toggle: false);
        await Shot("phase2_crew_care");
        t.CareOpen = false;
        t.Assign(t.Crew[1], t.StationById("radar"));
        t.Assign(t.Crew[0], t.StationById("reactor"));
        t.Assign(t.Crew[2], t.StationById("radio"));
        t.Assign(t.Crew[^1], t.StationById("scope"));
        for (int i = 0; i < 30 * 20; i++) t.Tick(1.0 / 30.0);
        t.Select(t.Crew[0]);
        for (int d = 0; d < 3; d++) { t.SetDeck(d); await Shot($"phase2_planning_deck{d + 1}"); }

        // radio: half-tuned static, a locked carrier, then the dossier
        t.Select(null);
        t.SetDeck(0);
        t.ToggleRadio();
        t.Radio.Tune(104.45f);
        await Shot("phase2_radio_static");
        foreach (float f in new[] { 91.3f, 96.1f, 104.7f })
        {
            t.Radio.Tune(f);
            for (int i = 0; i < 60; i++) t.Radio.Tick(1f / 30f);
        }
        for (int i = 0; i < 200; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await Shot("phase2_radio_locked");
        t.GetChildren().OfType<RadioPanel>().First().ShowDossier(true);
        await Shot("phase2_radio_dossier");
        t.ToggleRadio();

        t.ToggleSilent();
        t.SetDeck(2);
        await Shot("phase2_silent_running");
        t.ToggleSilent();
        t.Sim.ContactChance = 1f;
        t.EndDay();
        for (int i = 0; i < 200 && t.Cycle.Phase != DayPhase.Event; i++) t.Tick(1.0 / 30.0);
        await Shot("phase2_event_modal");
        SaveGame.Delete();
        GetTree().Quit();
    }

    async Task Shot(string name)
    {
        for (int i = 0; i < 4; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var img = GetViewport().GetTexture().GetImage();
        DirAccess.MakeDirRecursiveAbsolute(Dir);
        img.SavePng($"{Dir}/{name}.png");
        GD.Print($"saved {name}");
    }
}
