using System.Linq;
using System.Threading.Tasks;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;
using IronCoffin.UI;

namespace IronCoffin.Tests;

/// <summary>Dev helper: `godot --path . -- --shots=<dir>` walks the menu, Phase 1 and the tank, saves PNGs, quits.
/// Add `--poses-only` to stop after the crew-pose shots, or `--stewards-only` for Phase 1 and the Steward states alone.
/// `--pods-only` stops after the hypersleep bay of the starting ship (v0.17).
/// `--gunnery-only` is Mission 1 at the gunnery station, a contact, an ambush and the country in the scope (v0.19).
/// `--work-only` catches the gunners, the cook and the medic at their trades (v0.24).
/// `--scope-only` is a contact sheet of every shape the scope can show, standing in its country (v0.24).
/// `--mercy-only` is the Small Mercy's distress call, the 90 seconds inside her and the people aboard afterwards (v0.21).
/// `--rooms-only` stops after the nine rooms behind the sealed doors (v0.19, 3-D in v0.25).
/// `--plans-only` stops after the hull drawing and the hacked log (v0.31).
/// `--map-only` is the sector map of every circle with the hull on the road (v0.32).
/// `--lab-only` is the science section, its sheet and a newcomer (v0.31), with `--all-aboard`.
/// `--polish-only` stops after the plates, drill pods, table and speaking portraits (v0.14).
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
        TankSim.FixedSeed = 1337;
        if (DarkShots.Full) CrewRoster.More = CapTests.Strangers;
        Phase2.CargoLift.StartsMended = !OS.GetCmdlineUserArgs().Contains("--lift-only");
        var menu = (MainMenu)GetTree().CurrentScene;
        if (ScopeShots.Only) { await ScopeShots.Run(menu, Shot); await ScopeShots.Air(menu, Shot); App.I.Quit(); return; }
        await Shot("main_menu");
        menu.ShowOptions(true);
        await Shot("options_display");
        menu.Options.Show(1);
        await Shot("options_audio");
        menu.Options.Show(2);
        await Shot("options_controls");
        menu.ShowOptions(false);
        menu.NewRun();
        await Shot("commander_select");
        menu.Begin(OS.GetCmdlineUserArgs().Contains("--female"));
        for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        var main = (Main)GetTree().CurrentScene;
        var ship = main.Ship;
        var st = main.State;
        bool looks = OS.GetCmdlineUserArgs().Contains("--looks-only");
        if (looks) await LookShots.Intro(ship, Shot);
        // the cold open: the mock battle, then the Commander asking ORTHO for something to do
        foreach (string scene in new[] { "drill", "ask" })
        {
            while (ship.Opening != null && ship.Opening.Beat.Id != scene) ship.Opening.Advance();
            while (ship.Opening?.Beat.Id == scene && ship.Opening.Shown < ship.Opening.Beat.Lines.Count) ship.Opening.Advance();
            for (int i = 0; i < 90; i++) ship.Tick(1.0 / 30.0);
            await Shot("phase1_cold_open_" + scene);
        }
        ship.SkipOpening();
        // the hypersleep bay, before and after the sleepers are pulled out of it
        var own = st.Commander.Pos;
        st.Commander.Pos = new Vector2(6, 3);
        for (int i = 0; i < 60; i++) ship.Tick(1.0 / 30.0);
        await Shot("phase1_pods_asleep");
        if (OS.GetCmdlineUserArgs().Contains("--pods-only"))
        {
            foreach (var c in st.Crew.Where(c => c.Status == CrewStatus.Asleep).ToList()) ship.Wake(c);
            for (int i = 0; i < 45; i++) ship.Tick(1.0 / 30.0);
            await Shot("phase1_pods_awake");
            App.I.Quit();
            return;
        }
        st.Commander.Pos = own;
        // stage: grab a few items, wake someone, mid-countdown
        ship.TryPickUp(ship.Loot.First(l => l.Def.Id == "shells"));
        ship.TryPickUp(ship.Loot.First(l => l.Def.Id == "pucks"));
        ship.Wake(st.Crew[2]);
        st.Commander.Pos = new Vector2(8, 9);
        for (int i = 0; i < 30 * 38; i++) ship.Tick(1.0 / 30.0);
        st.Commander.Pos = new Vector2(10, 12);
        await Shot("phase1_scramble");
        if (OS.GetCmdlineUserArgs().Contains("--mission-only")) await HoloShots.Light(ship, Shot);
        main.Pause.Toggle();
        await Shot("pause_menu");
        main.Pause.Toggle();

        main.InstantTransitions = true;
        st.Commander.PlaceAt(0, new Vector2I(27, 8));
        foreach (var c in st.Crew.Where(c => c.Id != "volkova" || looks || OS.GetCmdlineUserArgs().Contains("--all-aboard"))) c.Status = CrewStatus.Boarded;
        bool mission = OS.GetCmdlineUserArgs().Contains("--mission-only");
        main.PlayOpening = mission || OS.GetCmdlineUserArgs().Contains("--gunnery-only");
        ship.Seal();
        var t = main.Tank;
        if (OS.GetCmdlineUserArgs().Contains("--gunnery-only")) { await GunneryShots.Run(t, Shot); SaveGame.Delete(); App.I.Quit(); return; }
        if (OS.GetCmdlineUserArgs().Contains("--lift-only")) { await LiftShots.Run(t, Shot); SaveGame.Delete(); App.I.Quit(); return; }
        if (OS.GetCmdlineUserArgs().Contains("--work-only")) { await WorkShots.Run(t, Shot); SaveGame.Delete(); App.I.Quit(); return; }
        if (looks) { await LookShots.Run(t, Shot); SaveGame.Delete(); App.I.Quit(); return; }
        if (mission) { await MissionShots.Run(t, Shot); SaveGame.Delete(); App.I.Quit(); return; }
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
        t.Select(t.Crew.First(c => c.Id == "novak"));
        t.ToggleDuty();
        await Shot("phase2_duty_board");
        t.ToggleDuty();
        t.Select(null);
        t.OpenFile(t.Crew.First(c => c.Id == "novak"));
        t.Talk("holding");
        await Shot("phase2_personnel_file");
        t.CloseFile();
        for (int i = 0; i < 30 * 12; i++) t.Tick(1.0 / 30.0);
        for (int d = 0; d < 3; d++) { t.SetDeck(d); await Shot($"phase2_zones_deck{d + 1}"); }
        t.OpenCodex();
        await Shot("phase2_codex");
        t.ToggleRadio();
        t.SetDeck(0);
        t.Click(Iso.ToScreen(Bulkheads.All[0].Cell) + new Vector2(0, -30));
        await Shot("phase2_sealed_door");
        t.Cycle.Choose(0);
        await Shot("phase2_sealed_door_listen");
        while (t.Cycle.Phase == DayPhase.Event) t.Cycle.Choose(0);
        if (OS.GetCmdlineUserArgs().Contains("--mercy-only")) { await MercyShots.Run(main, t, Shot); SaveGame.Delete(); App.I.Quit(); return; }
        if (OS.GetCmdlineUserArgs().Contains("--rooms-only")) { await RoomShots.Run(t, Shot); SaveGame.Delete(); App.I.Quit(); return; }
        if (OS.GetCmdlineUserArgs().Contains("--plans-only")) { await PlanShots.Run(t, Shot); SaveGame.Delete(); App.I.Quit(); return; }
        if (OS.GetCmdlineUserArgs().Contains("--away-only")) { await AwayShots.Run(t, Shot); SaveGame.Delete(); App.I.Quit(); return; }
        if (OS.GetCmdlineUserArgs().Contains("--ward-only")) { await WardShots.Run(t, Shot); SaveGame.Delete(); App.I.Quit(); return; }
        if (OS.GetCmdlineUserArgs().Contains("--dark-only")) { await DarkShots.Run(t, Shot); SaveGame.Delete(); App.I.Quit(); return; }
        if (DarkShots.Full) { await DarkShots.Cap(t, Shot); SaveGame.Delete(); App.I.Quit(); return; }
        if (OS.GetCmdlineUserArgs().Contains("--map-only")) { await MapShots.Run(t, Shot); SaveGame.Delete(); App.I.Quit(); return; }
        if (OS.GetCmdlineUserArgs().Contains("--lab-only")) { await LabShots.Run(t, Shot); SaveGame.Delete(); App.I.Quit(); return; }
        if (OS.GetCmdlineUserArgs().Contains("--polish-only")) { await PolishShots.Run(t, Shot); SaveGame.Delete(); App.I.Quit(); return; }
        await HullShots.Run(t, Shot);
        if (OS.GetCmdlineUserArgs().Contains("--zones-only")) { SaveGame.Delete(); App.I.Quit(); return; }
        if (OS.GetCmdlineUserArgs().Contains("--stewards-only")) { await StewardShots.Run(t, Shot); SaveGame.Delete(); App.I.Quit(); return; }
        await LivingShots.Run(t, Shot);
        if (OS.GetCmdlineUserArgs().Contains("--poses-only")) { SaveGame.Delete(); App.I.Quit(); return; }
        t.Assign(t.Crew[1], t.StationById("radar"));
        t.Assign(t.Crew[0], t.StationById("reactor"));
        t.Assign(t.Crew[2], t.StationById("radio"));
        t.Assign(t.Crew[3], t.StationById("scope"));
        for (int i = 0; i < 30 * 20; i++) t.Tick(1.0 / 30.0);
        t.Select(t.Crew[0]);
        for (int d = 0; d < 3; d++) { t.SetDeck(d); await Shot($"phase2_planning_deck{d + 1}"); }
        t.Select(null);
        await Story(t);

        t.ToggleSilent();
        t.SetDeck(2);
        await Shot("phase2_silent_running");
        t.ToggleSilent();
        t.Sim.ContactChance = 1f;
        t.EndDay();
        for (int i = 0; i < 200 && t.Cycle.Phase is not (DayPhase.Event or DayPhase.Action); i++) t.Tick(1.0 / 30.0);
        await Shot("phase2_clock_stops_for_a_contact");
        // day 2: the galley has something to say about what was in the bays
        for (int i = 0; i < 4000 && t.Cycle.Phase != DayPhase.Morning && t.Cycle.Phase != DayPhase.GameOver; i++)
        {
            t.Tick(1.0 / 30.0);
            if (t.Cycle.Phase == DayPhase.Event) t.Cycle.Choose(t.Cycle.Current.Options.FindLastIndex(o => o.Enabled));
            else if (t.Cycle.Phase == DayPhase.Action) t.CarryOn();
        }
        for (int i = 0; i < 20; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        t.GetChildren().OfType<TerminalOverlay>().First().SkipPrint();
        await Shot("phase2_day2_terminal");
        if (t.Aegis.AwaitingReply) t.Aegis.Answer(OrderReply.Defy);
        t.Cycle.CloseTerminal();
        for (int i = 0; i < 30 * 12; i++) t.Tick(1.0 / 30.0);
        await Shot("phase2_day2_briefing_stewards");
        SaveGame.Delete();
        App.I.Quit();
    }

    /// <summary>The planning-phase story screens: radio and dossier, periscope, the hatch cards, the sealed bays.</summary>
    async Task Story(TankScene t)
    {
        // radio: half-tuned static, a locked carrier, then the dossier
        t.SetDeck(0);
        t.ToggleRadio();
        t.Radio.Tune(104.45f);
        await Shot("phase2_radio_static");
        foreach (float f in new[] { 91.3f, 98.2f, 104.7f })
        {
            t.Radio.Tune(f);
            for (int i = 0; i < 60; i++) t.Radio.Tick(1f / 30f);
        }
        for (int i = 0; i < 200; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await Shot("phase2_radio_locked");
        t.ToggleRadio();

        // periscope: a shape coming into focus, then resolved
        t.ToggleScope();
        t.Scope.Point(t.Scope.Visible().First().Bearing - 9f);
        await Shot("phase2_periscope_search");
        t.Scope.Point(t.Scope.Visible().First().Bearing);
        for (int i = 0; i < 240 && !t.Sim.Story.Has("used_scope"); i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await Shot("phase2_periscope_sighting");
        t.ToggleScope();

        // the forbidden hatch: approach, confirmation, what is outside
        t.SetDeck(2);
        t.Use(t.StationById("hullhatch"));
        await Shot("phase2_hatch_approach");
        t.Cycle.Choose(1);
        await Shot("phase2_hatch_confirm");
        t.Cycle.Choose(0);
        await Shot("phase2_hatch_outside");
        while (t.Cycle.Phase == DayPhase.Event) t.Cycle.Choose(t.Cycle.Current.Options.FindLastIndex(o => o.Enabled));

        // the sealed bays
        t.InspectBay();
        await Shot("phase2_bay_discovery");
        t.Cycle.Choose(0);
        await Shot("phase2_bay_activated");
        while (t.Cycle.Phase == DayPhase.Event) t.Cycle.Choose(t.Cycle.Current.Options.FindIndex(o => o.Enabled));
        await Shot("phase2_deck3_stewards_awake");

        // everything heard, seen and ordered, with A.E.G.I.S.'s version beside it
        t.SetDeck(0);
        t.OpenDossier();
        await Shot("phase2_dossier");
        t.ToggleRadio();
    }

    async Task Shot(string name)
    {
        // a walk through one thing alone does not wait for the pictures of everything on the way to it
        if (OS.GetCmdlineUserArgs().Contains("--map-only") && !name.StartsWith("map_")) return;
        if (OS.GetCmdlineUserArgs().Contains("--ward-only") && !name.StartsWith("ward_") || OS.GetCmdlineUserArgs().Contains("--dark-only") && !name.StartsWith("dark_") || DarkShots.Full && !name.StartsWith("cap_")) return;
        if (OS.GetCmdlineUserArgs().Contains("--rooms-only") && !name.StartsWith("room")) return;
        if (OS.GetCmdlineUserArgs().Contains("--away-only") && !name.StartsWith("away_")) return;
        if (OS.GetCmdlineUserArgs().Contains("--gunnery-only") && !name.StartsWith("gun_")) return;
        if (OS.GetCmdlineUserArgs().Contains("--mercy-only") && !name.StartsWith("mercy_")) return;
        for (int i = 0; i < 4; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var img = GetViewport().GetTexture().GetImage();
        DirAccess.MakeDirRecursiveAbsolute(Dir);
        img.SavePng($"{Dir}/{name}.png");
        GD.Print($"saved {name}");
    }
}
