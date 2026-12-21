using Godot;
using IronCoffin.Audio;
using IronCoffin.Core;
using IronCoffin.UI;

namespace IronCoffin;

public enum LaunchMode { NewRun, Continue }

/// <summary>Autoload (Project Settings > Globals). Lives for the whole session, across the menu and the game:
/// loads and applies the options, installs the shared CRT theme, owns the audio and the CRT overlay.</summary>
public partial class App : Node
{
    public static App I { get; private set; }
    /// <summary>What the main menu asked the game scene to do.</summary>
    public static LaunchMode Launch = LaunchMode.NewRun;
    public const string MenuScene = "res://scenes/MainMenu.tscn", GameScene = "res://scenes/Main.tscn";

    public Sfx Sfx { get; private set; }
    public Ambience Ambience { get; private set; }
    public CrtOverlay Crt { get; private set; }

    public override void _Ready()
    {
        I = this;
        ProcessMode = ProcessModeEnum.Always;
        if (Tests.SmokeTests.Requested)
        {
            // the checks use their own files, so a player's settings and save are never touched
            Settings.Path = "user://smoke_settings.cfg";
            SaveGame.Path = "user://smoke_save.json";
            SaveGame.Delete();
            if (FileAccess.FileExists(Settings.Path)) DirAccess.RemoveAbsolute(Settings.Path);
        }
        AudioBuses.Ensure();
        Settings.Load();
        GetTree().Root.Theme = CrtSkin.Theme;
        Sfx = new Sfx { Name = "Sfx" };
        AddChild(Sfx);
        Ambience = new Ambience { Name = "Ambience" };
        AddChild(Ambience);
        Crt = new CrtOverlay { Name = "CrtOverlay" };
        AddChild(Crt);
        Settings.ApplyAll();
    }

    public void GoTo(string scene)
    {
        GetTree().Paused = false;
        GetTree().ChangeSceneToFile(scene);
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.F11 }) return;
        Settings.WindowMode = Settings.WindowMode == 2 ? 1 : 2;
        Settings.Commit(display: true);
    }
}
