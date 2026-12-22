using System.Linq;
using Godot;
using IronCoffin.Audio;
using IronCoffin.Core;
using IronCoffin.UI;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>First smoke stage, run on the real main menu: entry point, options (apply + persist + reset), audio routing.
/// Ends by pressing NEW RUN, which carries the run into scenes/Main.tscn where the remaining stages continue.</summary>
public static class MenuTests
{
    static void Press(BaseButton b) => b.EmitSignal(BaseButton.SignalName.Pressed);
    static bool Near(float a, float b) => Mathf.Abs(a - b) < 0.02f;

    public static void Run(MainMenu menu)
    {
        if (CameFromMenu) return;
        GD.Print("=== IRON COFFIN SMOKE TESTS ===");
        Check("menu: main menu is the project's main scene",
            ProjectSettings.GetSetting("application/run/main_scene").AsString() == App.MenuScene && menu.SceneFilePath == App.MenuScene);
        Check("menu: NEW RUN, CONTINUE, OPTIONS and QUIT keys", new[] { menu.NewRunKey, menu.ContinueKey, menu.OptionsKey, menu.QuitKey }.All(b => b != null));
        Check("menu: ticker and live status readout", MainMenu.Ticker.Contains("A.E.G.I.S. STANDBY") && menu.StatusText.Contains("REACTOR CORE"));
        Check("menu: CONTINUE is disabled without a valid save", menu.ContinueKey.Disabled && !SaveGame.HasValidSave);
        Check("theme: one shared CRT theme on the root window", menu.GetTree().Root.Theme == CrtSkin.Theme && CrtSkin.Theme.DefaultFont == CrtSkin.Mono);

        // ---- options: every change applies at once ----
        var o = menu.Options;
        Press(menu.OptionsKey);
        Check("options: open from the main menu on defaults", o.IsVisibleInTree() && Settings.FpsCap == 60 && Settings.VSync && Settings.Crt);
        Check("fps lock: default cap of 60 is applied to the engine", Engine.MaxFps == 60);
        o.Steppers["fps"](1);
        Check("fps lock: stepping to 120 applies at once", Settings.FpsCap == 120 && Engine.MaxFps == 120);
        o.Steppers["fps"](1); o.Steppers["fps"](1);
        Check("fps lock: UNCAPPED removes the cap", Settings.FpsCap == 0 && Engine.MaxFps == 0);
        o.Steppers["fps"](-1);
        Check("fps lock: 144", Engine.MaxFps == 144);
        o.Steppers["window"](-1);
        Check("display: window mode BORDERLESS requested", Settings.WindowMode == 1 && Settings.AppliedMode == DisplayServer.WindowMode.Fullscreen);
        o.Steppers["window"](-1);
        Check("display: window mode FULLSCREEN requested", Settings.WindowMode == 0 && Settings.AppliedMode == DisplayServer.WindowMode.ExclusiveFullscreen);
        o.Steppers["resolution"](1);
        Check("display: resolution 1920 x 1080 requested", Settings.AppliedSize == new Vector2I(1920, 1080));
        Press(o.Toggles["vsync"]);
        Check("display: VSync off requested", !Settings.VSync && Settings.AppliedVSync == DisplayServer.VSyncMode.Disabled);
        o.Sliders["scanlines"].Value = 0.8;
        Check("crt: scanline slider reaches the shader", Near(App.I.Crt.Scanlines, 0.8f) && App.I.Crt.Showing);
        Press(o.Toggles["crt"]);
        Check("crt: Post-FX toggle hides the overlay", !Settings.Crt && !App.I.Crt.Showing);

        o.Sliders["master"].Value = 0.5; o.Sliders["sfx"].Value = 0.25; o.Sliders["ambience"].Value = 0; o.Sliders["ui"].Value = 1;
        Check("audio: sliders drive the Master / SFX / Ambience / UI buses",
            Near(AudioBuses.Level("Master"), 0.5f) && Near(AudioBuses.Level(AudioBuses.Sfx), 0.25f) && Near(AudioBuses.Level(AudioBuses.Ui), 1f)
            && AudioServer.IsBusMute(AudioServer.GetBusIndex(AudioBuses.Ambience)));
        string[] needed = { "hum", "groan", "farthud", "static", "carrier", "tune", "lock", "print", "printloop", "toggle", "click", "key", "servo", "stewardhum", "thud" };
        var sfx = Sfx.I;
        Check("audio: every synthesised sound is routed to an Options bus",
            needed.All(sfx.Has) && sfx.Names.All(n => sfx.BusOf(n) is AudioBuses.Sfx or AudioBuses.Ambience or AudioBuses.Ui),
            string.Join(",", needed.Where(n => !sfx.Has(n))));
        Check("audio: hum and hull groans on Ambience, relays and radio on UI, Stewards on SFX",
            sfx.BusOf("hum") == AudioBuses.Ambience && sfx.BusOf("groan") == AudioBuses.Ambience && sfx.BusOf("click") == AudioBuses.Ui
            && sfx.BusOf("static") == AudioBuses.Ui && sfx.BusOf("servo") == AudioBuses.Sfx);

        o.Sliders["pan"].Value = 2.0;
        o.Sliders["uiscale"].Value = 1.1;
        o.Sliders["uiscale"].EmitSignal(Slider.SignalName.DragEnded, true);
        var ui = menu.GetChildren().OfType<UiRoot>().First();
        Check("controls: UI scale resizes the interface layer", Near(Settings.UiScale, 1.1f) && Near(ui.Scale.X, 1.1f), $"{ui.Scale.X}");

        // ---- persistence ----
        Settings.Defaults();
        Settings.Load();
        Check("settings: persisted to user://settings.cfg and read back",
            FileAccess.FileExists(Settings.Path) && Settings.FpsCap == 144 && Settings.WindowMode == 0 && Settings.Resolution == 3 && !Settings.VSync
            && !Settings.Crt && Near(Settings.Scanlines, 0.8f) && Near(Settings.Master, 0.5f) && Near(Settings.Ambience, 0f)
            && Near(Settings.PanSpeed, 2f) && Near(Settings.UiScale, 1.1f));
        o.ResetDefaults();
        Settings.Load();
        Check("settings: RESET TO DEFAULTS applies and persists", Settings.FpsCap == 60 && Engine.MaxFps == 60 && Settings.WindowMode == 2 && Settings.VSync
            && Settings.Crt && App.I.Crt.Showing && Near(Settings.Master, 0.8f) && Near(AudioBuses.Level("Master"), 0.8f) && Near(ui.Scale.X, 1f));
        o.Close();
        Check("options: BACK returns to the menu", !o.IsVisibleInTree());

        // ---- who commands ----
        menu.NewRun();
        bool asks = menu.Picking && !menu.Pick.Female;
        menu.Pick.FemaleKey.EmitSignal(BaseButton.SignalName.Pressed);
        bool other = menu.Pick.Female;
        menu.Pick.Key(Key.Key1); bool one = !menu.Pick.Female;
        menu.Pick.Key(Key.Right); bool right = menu.Pick.Female;
        menu.Pick.Key(Key.Escape);
        Check("new run: asks MALE or FEMALE first, MALE lit by default, by mouse or by key, and ESC goes back", asks && other && one && right && !menu.Picking, $"{asks} {other} {one} {right}");
        menu.NewRun();
        Check("new run: backing out decides nothing", menu.Picking && !menu.Pick.Female && !App.FemaleHale);

        CameFromMenu = true;
        // pressed once the menu has finished entering the tree; the scene change lands next frame and Main carries on
        menu.Pick.BeginKey.CallDeferred(GodotObject.MethodName.EmitSignal, BaseButton.SignalName.Pressed);
    }
}
