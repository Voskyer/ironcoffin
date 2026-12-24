using System.Linq;
using Godot;
using IronCoffin.Audio;
using IronCoffin.Core;
using IronCoffin.Phase1;
using IronCoffin.Phase2;
using IronCoffin.UI;

namespace IronCoffin;

/// <summary>The game scene (scenes/Main.tscn), entered from the main menu. NEW RUN starts Phase 1 (ship scramble) and swaps
/// to Phase 2 (the hull) when the hatch seals; CONTINUE loads the save straight into Phase 2. Owns the pause menu and autosave.</summary>
public partial class Main : Node
{
    public GameState State { get; private set; }
    public ShipScene Ship { get; private set; }
    public TankScene Tank { get; private set; }
    public PauseMenu Pause { get; private set; }
    public Sfx Sfx => App.I?.Sfx;
    public bool InstantTransitions;
    /// <summary>Play the dispatch and battle stations although transitions are instant (the checks and the screenshots of them).</summary>
    public bool PlayOpening;
    /// <summary>True when this run began from the save file.</summary>
    public bool Continued { get; private set; }
    CanvasLayer _overlay;
    bool _awaitRestart;
    /// <summary>Seconds until the hatch card gives way to the hull. Counted here, not by a tree timer, so it dies with the scene.</summary>
    float _boarding;

    public override void _Ready()
    {
        Pause = new PauseMenu { Main = this, Name = "PauseMenu" };
        AddChild(Pause);
        if (Tests.SmokeTests.Requested)
        {
            InstantTransitions = true;
            Begin();
            int failures = Tests.SmokeTests.Run(this);
            App.I.Quit(failures == 0 ? 0 : 1);
            return;
        }
        if (Tests.Soak.SoakRun.Requested)
        {
            InstantTransitions = true;
            Tests.Soak.SoakRun.Run(this);
            App.I.Quit(0);
            return;
        }
        Begin();
    }

    void Begin()
    {
        if (App.Launch == LaunchMode.Continue && ContinueRun()) return;
        StartScramble(coldOpen: !InstantTransitions);
    }

    /// <summary>`coldOpen` plays the opening scenes first: a new run from the menu does, a restart with [R] does not.</summary>
    public void StartScramble(bool coldOpen = false)
    {
        ClearScenes();
        Continued = false;
        State = GameState.NewRun(App.FemaleHale);
        if (App.I != null) App.I.Ambience.Mood = AmbienceMood.Ship;
        Ship = new ShipScene { State = State, Sfx = Sfx, Name = "ShipScene", ColdOpen = coldOpen };
        Ship.Finished += OnScrambleFinished;
        AddChild(Ship);
    }

    /// <summary>Load the save into Phase 2. False (and nothing changes) if there is no valid save.</summary>
    public bool ContinueRun()
    {
        var data = SaveGame.Read();
        if (data == null) return false;
        ClearScenes();
        State = SaveGame.RestoreRun(data);
        App.FemaleHale = State.Commander.Body == Wardrobe.FemaleHale; // a restart later keeps the same Commander
        Continued = true;
        StartTank(data);
        return true;
    }

    void OnScrambleFinished(bool commanderAboard)
    {
        if (!commanderAboard)
        {
            State.Phase = GamePhase.GameOver;
            ShowOverlay("THE HATCH SLAMS SHUT - WITHOUT YOU.\n" + Lore.Hull("left_behind"), true);
            return;
        }
        int aboard = State.Survivors.Count(), lost = State.Abandoned.Count();
        if (InstantTransitions) { StartTank(); return; }
        ShowOverlay($"HATCH SEALED.\n{aboard} crew aboard. {lost} ABANDONED.\n{Lore.Hull("boarding")}", false);
        _boarding = 2.6f;
    }

    public void StartTank(Godot.Collections.Dictionary loaded = null)
    {
        HideOverlay();
        if (Ship != null) { Ship.QueueFree(); Ship = null; }
        State.Phase = GamePhase.Tank;
        if (App.I != null) App.I.Ambience.Mood = AmbienceMood.Tank;
        Tank = new TankScene { Run = State, Sfx = Sfx, Name = "TankScene", Loaded = loaded, DayStarted = AutoSave, Paced = !InstantTransitions, OpenOnDispatch = loaded == null && (PlayOpening || !InstantTransitions) };
        Tank.Lost += msg => { State.Phase = GamePhase.GameOver; ShowOverlay(msg, true); };
        AddChild(Tank);
        Tank.Sim.OnLeave = () => App.I?.CallDeferred(nameof(App.GoTo), App.MenuScene);
    }

    /// <summary>Start of every day, once the morning terminal is up: write the save.</summary>
    void AutoSave()
    {
        if (Tank == null) return;
        if (!SaveGame.Write(Tank)) GD.PushWarning("autosave failed: " + SaveGame.LastError);
    }

    public override void _Process(double delta)
    {
        if (_boarding <= 0f || GetTree().Paused) return;
        _boarding -= (float)delta;
        if (_boarding <= 0f && Ship != null) StartTank();
    }

    void ClearScenes()
    {
        _boarding = 0f;
        HideOverlay();
        Ship?.QueueFree(); Ship = null;
        Tank?.QueueFree(); Tank = null;
    }

    void ShowOverlay(string msg, bool restart)
    {
        HideOverlay();
        _overlay = new CanvasLayer { Layer = 50 };
        var root = new UiRoot();
        _overlay.AddChild(root);
        root.AddChild(UiKit.FullRect(new ColorRect { Color = new Color(0, 0, 0, 0.88f) }));
        var centre = UiKit.FullRect(new CenterContainer());
        root.AddChild(centre);
        var card = UiKit.Panel(restart ? UiKit.Alarm : UiKit.PhosphorDim, 22);
        centre.AddChild(card);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 14);
        card.AddChild(v);
        v.AddChild(UiKit.Chevrons(10f, restart ? CrtSkin.Blood2 : CrtSkin.Amber2));
        var label = UiKit.Label(msg + (restart ? "\n\n[R] NEW RUN     [ESC] MENU" : ""), 24, restart ? UiKit.Alarm : UiKit.Phosphor);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        label.CustomMinimumSize = new Vector2(900, 0);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        v.AddChild(label);
        v.AddChild(UiKit.Chevrons(10f, restart ? CrtSkin.Blood2 : CrtSkin.Amber2));
        AddChild(_overlay);
        _awaitRestart = restart;
    }

    void HideOverlay()
    {
        _overlay?.QueueFree();
        _overlay = null;
        _awaitRestart = false;
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.R } && _awaitRestart) StartScramble();
    }
}
