using Godot;

namespace IronCoffin.Core;

/// <summary>Player options. Every change applies at once and is written to user://settings.cfg.</summary>
public static class Settings
{
    public static string Path = "user://settings.cfg";
    public static readonly Vector2I[] Resolutions =
    {
        new(1280, 720), new(1366, 768), new(1600, 900), new(1920, 1080), new(2560, 1440), new(3840, 2160),
    };
    public static readonly string[] WindowModes = { "FULLSCREEN", "BORDERLESS", "WINDOWED" };
    public static readonly int[] FpsCaps = { 30, 60, 120, 144, 0 }; // 0 = uncapped

    // Display
    public static int Resolution, WindowMode, FpsCap;
    public static bool VSync, Crt;
    public static float Scanlines, Flicker;
    // Audio (0-1 per bus)
    public static float Master, Sfx, Ambience, Ui;
    // Controls
    public static float PanSpeed, ZoomSpeed, UiScale;
    /// <summary>Hull rumble and camera shake, 0 (off) to 1.</summary>
    public static float Rumble;
    /// <summary>How many seconds a watch of walking lasts.</summary>
    public static float WatchSeconds;
    public const float WatchShort = 10f, WatchLong = 120f;
    // Cold open: go on without a key, and how long a finished line stays up first
    public static bool AutoProceed;
    public static float ReadDelay;
    /// <summary>Who the last new run was played as. Only which key is lit first; the run itself is in its save.</summary>
    public static bool FemaleHale;
    public const float ReadDelayMin = 1f, ReadDelayMax = 8f;

    /// <summary>Raised after any change so open screens can follow (UI scale, CRT overlay).</summary>
    public static event System.Action Changed;
    /// <summary>What the last Apply() asked the window for; headless runs have no real window to read back.</summary>
    public static DisplayServer.WindowMode AppliedMode { get; private set; }
    public static Vector2I AppliedSize { get; private set; }
    public static DisplayServer.VSyncMode AppliedVSync { get; private set; }

    static Settings() => Defaults();

    public static void Defaults()
    {
        Resolution = 2; WindowMode = 2; FpsCap = 60; VSync = true;
        Crt = true; Scanlines = 0.35f; Flicker = 0.25f;
        Master = 0.8f; Sfx = 0.8f; Ambience = 0.6f; Ui = 0.7f;
        PanSpeed = 1f; ZoomSpeed = 1f; UiScale = 1f; Rumble = 0.6f; WatchSeconds = 45f;
        AutoProceed = false; ReadDelay = 2.5f; FemaleHale = false;
    }

    public static string FpsLabel(int cap) => cap == 0 ? "UNCAPPED" : cap.ToString();
    public static string ResolutionLabel(int i) => $"{Resolutions[i].X} x {Resolutions[i].Y}";

    public static void Load()
    {
        Defaults();
        var cfg = new ConfigFile();
        if (cfg.Load(Path) != Error.Ok) return;
        Resolution = Mathf.Clamp((int)cfg.GetValue("display", "resolution", Resolution), 0, Resolutions.Length - 1);
        WindowMode = Mathf.Clamp((int)cfg.GetValue("display", "window_mode", WindowMode), 0, WindowModes.Length - 1);
        VSync = (bool)cfg.GetValue("display", "vsync", VSync);
        int cap = (int)cfg.GetValue("display", "fps_cap", FpsCap);
        FpsCap = System.Array.IndexOf(FpsCaps, cap) >= 0 ? cap : 60;
        Crt = (bool)cfg.GetValue("display", "crt", Crt);
        Scanlines = Unit(cfg, "display", "scanlines", Scanlines);
        Flicker = Unit(cfg, "display", "flicker", Flicker);
        Master = Unit(cfg, "audio", "master", Master);
        Sfx = Unit(cfg, "audio", "sfx", Sfx);
        Ambience = Unit(cfg, "audio", "ambience", Ambience);
        Ui = Unit(cfg, "audio", "ui", Ui);
        PanSpeed = Mathf.Clamp((float)cfg.GetValue("controls", "pan_speed", PanSpeed), 0.4f, 2.5f);
        ZoomSpeed = Mathf.Clamp((float)cfg.GetValue("controls", "zoom_speed", ZoomSpeed), 0.4f, 2.5f);
        UiScale = Mathf.Clamp((float)cfg.GetValue("controls", "ui_scale", UiScale), 0.8f, 1.2f);
        Rumble = Unit(cfg, "controls", "rumble", Rumble);
        WatchSeconds = Mathf.Clamp((float)cfg.GetValue("controls", "watch_seconds", WatchSeconds), WatchShort, WatchLong);
        AutoProceed = (bool)cfg.GetValue("story", "auto_proceed", AutoProceed);
        FemaleHale = (bool)cfg.GetValue("story", "female_hale", FemaleHale);
        ReadDelay = Mathf.Clamp((float)cfg.GetValue("story", "read_delay", ReadDelay), ReadDelayMin, ReadDelayMax);
    }

    static float Unit(ConfigFile cfg, string section, string key, float fallback) =>
        Mathf.Clamp((float)cfg.GetValue(section, key, fallback), 0f, 1f);

    public static void Save()
    {
        var cfg = new ConfigFile();
        cfg.SetValue("display", "resolution", Resolution);
        cfg.SetValue("display", "window_mode", WindowMode);
        cfg.SetValue("display", "vsync", VSync);
        cfg.SetValue("display", "fps_cap", FpsCap);
        cfg.SetValue("display", "crt", Crt);
        cfg.SetValue("display", "scanlines", Scanlines);
        cfg.SetValue("display", "flicker", Flicker);
        cfg.SetValue("audio", "master", Master);
        cfg.SetValue("audio", "sfx", Sfx);
        cfg.SetValue("audio", "ambience", Ambience);
        cfg.SetValue("audio", "ui", Ui);
        cfg.SetValue("controls", "pan_speed", PanSpeed);
        cfg.SetValue("controls", "zoom_speed", ZoomSpeed);
        cfg.SetValue("controls", "ui_scale", UiScale);
        cfg.SetValue("controls", "rumble", Rumble);
        cfg.SetValue("controls", "watch_seconds", WatchSeconds);
        cfg.SetValue("story", "auto_proceed", AutoProceed);
        cfg.SetValue("story", "read_delay", ReadDelay);
        cfg.SetValue("story", "female_hale", FemaleHale);
        cfg.Save(Path);
    }

    /// <summary>Call after changing any field: applies it, saves it, tells the screens.</summary>
    public static void Commit(bool display = false)
    {
        if (display) ApplyDisplay(); else ApplyFrameRate();
        Audio.AudioBuses.ApplyVolumes();
        Save();
        Changed?.Invoke();
    }

    public static void ResetToDefaults()
    {
        Defaults();
        Commit(display: true);
    }

    public static void ApplyAll()
    {
        ApplyDisplay();
        Audio.AudioBuses.ApplyVolumes();
        Changed?.Invoke();
    }

    static void ApplyFrameRate()
    {
        Engine.MaxFps = FpsCap;
        AppliedVSync = VSync ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled;
        DisplayServer.WindowSetVsyncMode(AppliedVSync);
    }

    /// <summary>Fullscreen = exclusive, Borderless = desktop-sized borderless window, Windowed = the chosen resolution, centred.
    /// Both fullscreen modes use the monitor's own resolution; the game canvas stretches to fit.</summary>
    public static void ApplyDisplay()
    {
        ApplyFrameRate();
        AppliedMode = WindowMode switch
        {
            0 => DisplayServer.WindowMode.ExclusiveFullscreen,
            1 => DisplayServer.WindowMode.Fullscreen,
            _ => DisplayServer.WindowMode.Windowed,
        };
        AppliedSize = Resolutions[Resolution];
        if (DisplayServer.GetName() == "headless") return;
        if (DisplayServer.WindowGetMode() != AppliedMode) DisplayServer.WindowSetMode(AppliedMode);
        if (WindowMode != 2) return;
        if (DisplayServer.WindowGetSize() == AppliedSize) return;
        DisplayServer.WindowSetSize(AppliedSize);
        int screen = DisplayServer.WindowGetCurrentScreen();
        var area = DisplayServer.ScreenGetUsableRect(screen);
        DisplayServer.WindowSetPosition(area.Position + (area.Size - AppliedSize) / 2);
    }
}
