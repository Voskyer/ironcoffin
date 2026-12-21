using System.Linq;
using Godot;
using IronCoffin.Audio;
using IronCoffin.Core;
using IronCoffin.Phase1;
using IronCoffin.Phase2;
using IronCoffin.UI;

namespace IronCoffin;

/// <summary>Root: owns the run state, swaps Phase 1 (ship scramble) -> Phase 2 (tank), and runs smoke tests with `-- --smoke`.</summary>
public partial class Main : Node
{
    public GameState State { get; private set; }
    public ShipScene Ship { get; private set; }
    public TankScene Tank { get; private set; }
    public Sfx Sfx { get; private set; }
    public bool InstantTransitions;
    CanvasLayer _overlay;
    bool _awaitRestart;

    public override void _Ready()
    {
        Sfx = new Sfx();
        AddChild(Sfx);
        if (OS.GetCmdlineUserArgs().Contains("--smoke"))
        {
            InstantTransitions = true;
            int failures = Tests.SmokeTests.Run(this);
            GetTree().Quit(failures == 0 ? 0 : 1);
            return;
        }
        var shots = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--shots="));
        if (shots != null)
        {
            AddChild(new Tests.ScreenshotTool { Main = this, Dir = shots["--shots=".Length..] });
            return;
        }
        StartScramble();
    }

    public void StartScramble()
    {
        ClearScenes();
        State = GameState.NewRun();
        Ship = new ShipScene { State = State, Sfx = Sfx, Name = "ShipScene" };
        Ship.Finished += OnScrambleFinished;
        AddChild(Ship);
    }

    void OnScrambleFinished(bool commanderAboard)
    {
        if (!commanderAboard)
        {
            State.Phase = GamePhase.GameOver;
            ShowOverlay("THE HATCH SLAMS SHUT - WITHOUT YOU.\nThe Iron Coffin drops into the dark, commanderless.", true);
            return;
        }
        int aboard = State.Survivors.Count(), lost = State.Abandoned.Count();
        if (InstantTransitions) { StartTank(); return; }
        ShowOverlay($"HATCH SEALED.\n{aboard} crew aboard. {lost} ABANDONED.\nDropping into the Iron Coffin...", false);
        GetTree().CreateTimer(2.6).Timeout += StartTank;
    }

    public void StartTank()
    {
        HideOverlay();
        if (Ship != null) { Ship.QueueFree(); Ship = null; }
        State.Phase = GamePhase.Tank;
        Tank = new TankScene { Run = State, Sfx = Sfx, Name = "TankScene" };
        Tank.Lost += msg => { State.Phase = GamePhase.GameOver; ShowOverlay(msg, true); };
        AddChild(Tank);
    }

    void ClearScenes()
    {
        HideOverlay();
        Ship?.QueueFree(); Ship = null;
        Tank?.QueueFree(); Tank = null;
    }

    void ShowOverlay(string msg, bool restart)
    {
        HideOverlay();
        _overlay = new CanvasLayer { Layer = 50 };
        var bg = UiKit.FullRect(new ColorRect { Color = new Color(0, 0, 0, 0.88f) });
        _overlay.AddChild(bg);
        var label = UiKit.Label(msg + (restart ? "\n\n[R] RESTART" : ""), 28, restart ? UiKit.Alarm : UiKit.Phosphor);
        UiKit.FullRect(label);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        label.VerticalAlignment = VerticalAlignment.Center;
        _overlay.AddChild(label);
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
        if (e is not InputEventKey { Pressed: true, Echo: false } k) return;
        if (k.PhysicalKeycode == Key.F11)
            DisplayServer.WindowSetMode(DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen
                ? DisplayServer.WindowMode.Windowed : DisplayServer.WindowMode.Fullscreen);
        else if (k.PhysicalKeycode == Key.R && _awaitRestart)
            StartScramble();
    }
}
