using System;
using System.Collections.Generic;
using Godot;
using IronCoffin.Audio;
using IronCoffin.Core;

namespace IronCoffin.UI;

/// <summary>The Options sheet, shared by the main menu and the in-game pause menu. Three pages: Display, Audio, Controls.
/// Every control writes straight into Settings and commits (apply + save), so there is no Apply button.</summary>
public partial class OptionsPanel : PanelContainer
{
    public event Action Closed;
    /// <summary>Selector rows by id ("resolution", "window", "fps"): call with -1 / +1 to step, as the arrow keys do.</summary>
    public readonly Dictionary<string, Action<int>> Steppers = new();
    public readonly Dictionary<string, Button> Toggles = new();
    public readonly Dictionary<string, HSlider> Sliders = new();
    readonly List<Action> _refresh = new();
    readonly List<(Button tab, Control page)> _pages = new();

    public override void _Ready()
    {
        AddThemeStyleboxOverride("panel", CrtSkin.Frame(UiKit.AmberDim, 14));
        CustomMinimumSize = new Vector2(860, 0);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 10);
        AddChild(v);
        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", 8);
        head.AddChild(UiKit.Title("OPTIONS", 22));
        head.AddChild(UiKit.Spacer());
        v.AddChild(head);
        v.AddChild(UiKit.Chevrons(6f));
        var pages = new Control { CustomMinimumSize = new Vector2(0, 416) };
        v.AddChild(pages);
        AddPage(head, pages, "DISPLAY", Display());
        AddPage(head, pages, "AUDIO", AudioPage());
        AddPage(head, pages, "CONTROLS", Controls());
        Show(0);

        var foot = new HBoxContainer();
        var reset = UiKit.Button("RESET TO DEFAULTS", 14, heavy: true);
        reset.Pressed += ResetDefaults;
        var back = UiKit.Button("[ESC] BACK", 15, heavy: true);
        back.CustomMinimumSize = new Vector2(200, 40);
        back.Pressed += Close;
        foot.AddChild(reset); foot.AddChild(UiKit.Spacer());
        foot.AddChild(UiKit.Label("Changes apply and save as you make them.", 12, UiKit.PhosphorDim));
        foot.AddChild(UiKit.Spacer()); foot.AddChild(back);
        v.AddChild(foot);
        Refresh();
    }

    public void Close() => Closed?.Invoke();
    public void ResetDefaults() { Settings.ResetToDefaults(); Refresh(); }
    public void Refresh() { foreach (var r in _refresh) r(); }

    void AddPage(HBoxContainer head, Control host, string name, Control page)
    {
        int index = _pages.Count;
        var tab = UiKit.Button(name, 14);
        tab.CustomMinimumSize = new Vector2(130, 34);
        tab.Pressed += () => Show(index);
        head.AddChild(tab);
        page.SetAnchorsPreset(LayoutPreset.FullRect);
        host.AddChild(page);
        _pages.Add((tab, page));
    }

    public void Show(int index)
    {
        for (int i = 0; i < _pages.Count; i++)
        {
            _pages[i].page.Visible = i == index;
            UiKit.Lit(_pages[i].tab, i == index);
        }
    }

    // ---------- pages ----------
    Control Display()
    {
        var p = Page();
        p.AddChild(Row("RESOLUTION", Stepper("resolution", Settings.Resolutions.Length, Settings.ResolutionLabel,
            () => Settings.Resolution, i => Settings.Resolution = i, display: true)));
        p.AddChild(Row("WINDOW MODE", Stepper("window", Settings.WindowModes.Length, i => Settings.WindowModes[i],
            () => Settings.WindowMode, i => Settings.WindowMode = i, display: true)));
        p.AddChild(Row("VSYNC", Toggle("vsync", () => Settings.VSync, b => Settings.VSync = b)));
        p.AddChild(Row("FPS LOCK", Stepper("fps", Settings.FpsCaps.Length, i => Settings.FpsLabel(Settings.FpsCaps[i]),
            () => Array.IndexOf(Settings.FpsCaps, Settings.FpsCap), i => Settings.FpsCap = Settings.FpsCaps[i])));
        p.AddChild(Row("CRT POST-FX", Toggle("crt", () => Settings.Crt, b => Settings.Crt = b)));
        p.AddChild(Row("SCANLINES", Slide("scanlines", 0f, 1f, 0.05f, () => Settings.Scanlines, f => Settings.Scanlines = f, Percent)));
        p.AddChild(Row("FLICKER", Slide("flicker", 0f, 1f, 0.05f, () => Settings.Flicker, f => Settings.Flicker = f, Percent)));
        p.AddChild(Row("HULL RUMBLE / SHAKE", Slide("rumble", 0f, 1f, 0.05f, () => Settings.Rumble, f => Settings.Rumble = f, f => f <= 0.001f ? "OFF" : Percent(f))));
        p.AddChild(Note("RESOLUTION sets the window size. FULLSCREEN and BORDERLESS use the monitor's own resolution. [F11] swaps windowed / borderless."));
        return p;
    }

    Control AudioPage()
    {
        var p = Page();
        p.AddChild(Row("MASTER", Slide("master", 0f, 1f, 0.05f, () => Settings.Master, f => Settings.Master = f, Percent, "click")));
        p.AddChild(Row("SFX", Slide("sfx", 0f, 1f, 0.05f, () => Settings.Sfx, f => Settings.Sfx = f, Percent, "bank")));
        p.AddChild(Row("AMBIENCE / HUM", Slide("ambience", 0f, 1f, 0.05f, () => Settings.Ambience, f => Settings.Ambience = f, Percent, "farthud")));
        p.AddChild(Row("UI / TERMINAL", Slide("ui", 0f, 1f, 0.05f, () => Settings.Ui, f => Settings.Ui = f, Percent, "key")));
        p.AddChild(Note("SFX: hull impacts, guns, klaxons, Stewards.  AMBIENCE: reactor hum, the hull settling, footfalls and walking machinery (they change with the deck you are on; HULL RUMBLE on the Display page sets how much sub-bass is under each step).  UI: keys, relays, printer, radio, intercom."));
        return p;
    }

    /// <summary>The key list shown on the Controls page, one string per column. New keys go here so the page and the checks stay in step.</summary>
    public static readonly string[] KeyColumns =
    {
            "SCRAMBLE (PHASE 1)\n" +
            "WASD / ARROWS   sprint\n" +
            "E / CLICK       grab, bark orders\n" +
            "ENTER           seal hatch early\n\n" +
            "COLD OPEN\n" +
            "E SPACE CLICK   next line\n" +
            "A               auto-proceed\n" +
            "ENTER           skip to the alarm\n\n" +
            "ANYWHERE\n" +
            "ESC             pause menu\n" +
            "F11             window / borderless",
            "ABOARD THE HULL (PHASE 2)\n" +
            "1 2 3 / UP DOWN deck select\n" +
            "TAB / SHIFT+TAB next / previous deck\n" +
            "CLICK + CLICK   person, then deck: post\n" +
            "SHIFT+CLICK     station: emergency order\n" +
            "Z               duty board (zones)\n" +
            "C               crew care sheet\n" +
            "T               radio console\n" +
            "V               periscope\n" +
            "M               sector map (route)\n" +
            "I               intercom\n" +
            "L               comms log / dossier\n" +
            "K               codex (hull, Titan tiers)\n" +
            "SPACE           silent running\n" +
            "ENTER           end day / confirm",
            "\n" +
            "WASD            pan camera\n" +
            "WHEEL           zoom\n" +
            "RIGHT CLICK     deselect\n" +
            "1 2 3           answers\n" +
            "A D             tune radio, turn scope\n" +
            "R               restart (lost)",
    };

    Control Controls()
    {
        var p = Page();
        p.AddChild(Row("CAMERA PAN SPEED", Slide("pan", 0.4f, 2.5f, 0.1f, () => Settings.PanSpeed, f => Settings.PanSpeed = f, Times)));
        p.AddChild(Row("SCROLL / ZOOM SPEED", Slide("zoom", 0.4f, 2.5f, 0.1f, () => Settings.ZoomSpeed, f => Settings.ZoomSpeed = f, Times)));
        p.AddChild(Row("TRAVEL TIME PER WATCH", Slide("travel", Settings.WatchShort, Settings.WatchLong, 5f, () => Settings.WatchSeconds, f => Settings.WatchSeconds = f, f => $"{f:0} s")));
        p.AddChild(Row("UI SCALE", Slide("uiscale", 0.8f, 1.2f, 0.05f, () => Settings.UiScale, f => Settings.UiScale = f, Percent, onRelease: true)));
        var pace = new HBoxContainer();
        pace.AddThemeConstantOverride("separation", 12);
        pace.AddChild(Toggle("auto", () => Settings.AutoProceed, b => Settings.AutoProceed = b));
        pace.AddChild(UiKit.Label("READ DELAY", 13, UiKit.Amber));
        pace.AddChild(Slide("readdelay", Settings.ReadDelayMin, Settings.ReadDelayMax, 0.5f, () => Settings.ReadDelay, f => Settings.ReadDelay = f, f => $"{f:0.0} s", width: 180));
        p.AddChild(Row("COLD OPEN AUTO-PROCEED", pace));
        p.AddChild(new HSeparator());
        var keys = new HBoxContainer();
        keys.AddThemeConstantOverride("separation", 28);
        foreach (var column in KeyColumns) keys.AddChild(UiKit.Label(column, 12, UiKit.Phosphor));
        p.AddChild(keys);
        return p;
    }

    // ---------- widgets ----------
    static VBoxContainer Page()
    {
        var p = new VBoxContainer();
        p.AddThemeConstantOverride("separation", 9);
        return p;
    }

    static string Percent(float f) => $"{Mathf.RoundToInt(f * 100f)}%";
    static string Times(float f) => $"x{f:0.0}";

    static Control Row(string label, Control widget)
    {
        var r = new HBoxContainer();
        r.AddThemeConstantOverride("separation", 12);
        var l = UiKit.Label(label, 15, UiKit.Amber);
        l.CustomMinimumSize = new Vector2(250, 34);
        l.VerticalAlignment = VerticalAlignment.Center;
        r.AddChild(l);
        r.AddChild(widget);
        return r;
    }

    static Label Note(string text)
    {
        var l = UiKit.Label(text, 12, UiKit.PhosphorDim);
        l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        l.CustomMinimumSize = new Vector2(820, 0);
        return l;
    }

    Control Stepper(string id, int count, Func<int, string> text, Func<int> get, Action<int> set, bool display = false)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 6);
        var value = UiKit.Label("", 15);
        value.CustomMinimumSize = new Vector2(230, 34);
        value.HorizontalAlignment = HorizontalAlignment.Center;
        value.VerticalAlignment = VerticalAlignment.Center;
        var well = new PanelContainer();
        well.AddThemeStyleboxOverride("panel", UiKit.Box(CrtSkin.Ink, CrtSkin.Crt1, 1, 2));
        well.AddChild(value);
        void Step(int dir)
        {
            set(Mathf.PosMod(get() + dir, count));
            Settings.Commit(display);
            Refresh();
        }
        Steppers[id] = Step;
        var prev = UiKit.Button("<", 16);
        var next = UiKit.Button(">", 16);
        prev.CustomMinimumSize = next.CustomMinimumSize = new Vector2(40, 34);
        prev.Pressed += () => Step(-1);
        next.Pressed += () => Step(1);
        row.AddChild(prev); row.AddChild(well); row.AddChild(next);
        _refresh.Add(() => value.Text = text(Mathf.Clamp(get(), 0, count - 1)));
        return row;
    }

    Control Toggle(string id, Func<bool> get, Action<bool> set)
    {
        var b = UiKit.Button("", 15);
        b.CustomMinimumSize = new Vector2(120, 34);
        b.Pressed += () =>
        {
            set(!get());
            Sfx.I?.Play("toggle", -6f);
            Settings.Commit();
            Refresh();
        };
        Toggles[id] = b;
        _refresh.Add(() => { b.Text = get() ? "ON" : "OFF"; UiKit.Lit(b, get(), UiKit.Phosphor); });
        return b;
    }

    Control Slide(string id, float min, float max, float step, Func<float> get, Action<float> set, Func<float, string> text,
        string test = null, bool onRelease = false, float width = 320)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        var value = UiKit.Label("", 15);
        value.CustomMinimumSize = new Vector2(70, 0);
        HSlider s = null;
        s = UiKit.Slider(min, max, step, get(), f =>
        {
            value.Text = text(f);
            if (onRelease || Mathf.IsEqualApprox(get(), f)) return;
            set(f);
            Settings.Commit();
        });
        s.CustomMinimumSize = new Vector2(width, 24);
        s.DragEnded += _ =>
        {
            if (onRelease && !Mathf.IsEqualApprox(get(), (float)s.Value)) { set((float)s.Value); Settings.Commit(); }
            if (test != null) Sfx.I?.Play(test, -6f);
        };
        Sliders[id] = s;
        row.AddChild(s); row.AddChild(value);
        _refresh.Add(() => { s.SetValueNoSignal(get()); value.Text = text(get()); });
        return row;
    }
}
