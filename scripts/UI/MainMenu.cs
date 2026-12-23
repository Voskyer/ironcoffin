using System.Linq;
using Godot;
using IronCoffin.Audio;
using IronCoffin.Core;

namespace IronCoffin.UI;

/// <summary>The F5 entry point (scenes/MainMenu.tscn): a hull terminal showing IRON COFFIN, a live status readout, a ticker,
/// and four keys: NEW RUN, CONTINUE (only with a valid save), OPTIONS, QUIT.</summary>
public partial class MainMenu : Control
{
    public const string Ticker = "SECTOR: UNKNOWN  //  HULL SEALED  //  A.E.G.I.S. STANDBY  //  CREW: 9 IN HYPERSLEEP ROTATION  //  " +
                                 "DECK 3 BAYS A / B: SEALED, NO RECORD  //  REACTOR: IDLE 3,650 DAYS  //  LAST ORDER RECEIVED: NONE  //  ";
    public Button NewRunKey { get; private set; }
    public Button ContinueKey { get; private set; }
    public Button OptionsKey { get; private set; }
    public Button QuitKey { get; private set; }
    public OptionsPanel Options { get; private set; }
    /// <summary>MALE or FEMALE Hale, asked once at the start of every new run.</summary>
    public CommanderPanel Pick { get; private set; }
    public bool Picking => Pick.IsVisibleInTree();
    public string StatusText => _status.Text;

    Label _status, _ticker, _record;
    Control _dim, _pickDim;
    float _t, _tickerX;
    Godot.Collections.Dictionary _save;

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        if (App.I != null) App.I.Ambience.Mood = AmbienceMood.Menu;
        _save = SaveGame.Read();
        AddChild(UiKit.FullRect(new ColorRect { Color = CrtSkin.Ink }));
        var root = new UiRoot();
        AddChild(root);

        var bezel = new CrtBezel { Nameplate = "IRON COFFIN  //  HULL TERMINAL 00", Rim = 44f, Lip = 66f };
        bezel.Leds.Add(("PWR", CrtSkin.Crt3, () => 1));
        bezel.Leds.Add(("SEAL", CrtSkin.Crt3, () => 1));
        bezel.Leds.Add(("A.E.G.I.S. STANDBY", CrtSkin.Amber3, () => 2));
        bezel.Leds.Add(("TAPE", CrtSkin.Crt3, () => _save != null ? 1 : 0));
        bezel.SetAnchorsPreset(LayoutPreset.FullRect);
        bezel.OffsetLeft = 16; bezel.OffsetRight = -16; bezel.OffsetTop = 14; bezel.OffsetBottom = -14;
        root.AddChild(bezel);

        var frame = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        bezel.Body.AddChild(frame);
        var cols = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
        cols.AddThemeConstantOverride("separation", 40);
        frame.AddChild(cols);

        // ---- left: title and keys ----
        var left = new VBoxContainer { CustomMinimumSize = new Vector2(720, 0), MouseFilter = MouseFilterEnum.Ignore };
        left.AddThemeConstantOverride("separation", 10);
        cols.AddChild(left);
        left.AddChild(UiKit.Label(Phase2.Lore.Hull("menu"), 15, UiKit.AmberDim));
        var title = UiKit.Title("IRON COFFIN", 78, UiKit.Phosphor);
        title.AddThemeColorOverride("font_shadow_color", new Color(UiKit.PhosphorDim, 0.55f));
        title.AddThemeConstantOverride("shadow_offset_x", 0);
        title.AddThemeConstantOverride("shadow_offset_y", 0);
        title.AddThemeConstantOverride("shadow_outline_size", 14);
        left.AddChild(title);
        left.AddChild(UiKit.Chevrons(10f));
        left.AddChild(UiKit.Label("NINETY SECONDS TO BOARD. THEN YOU LIVE IN IT.", 15, UiKit.PhosphorDim));
        left.AddChild(UiKit.Spacer(vertical: true));

        NewRunKey = Key(left, "01", "NEW RUN", "the 90-second ship scramble", NewRun);
        ContinueKey = Key(left, "02", "CONTINUE", "", Continue);
        ContinueKey.Disabled = _save == null;
        _record = UiKit.Label(_save == null ? "    NO TAPE ON FILE" : "    LAST RECORD: " + SaveGame.Describe(_save), 12, _save == null ? CrtSkin.Steel4 : UiKit.AmberDim);
        left.AddChild(_record);
        OptionsKey = Key(left, "03", "OPTIONS", "display, audio, controls", () => ShowOptions(true));
        QuitKey = Key(left, "04", "QUIT", "", () => App.I.Quit());
        left.AddChild(UiKit.Spacer(vertical: true));

        // ---- right: deck schematic and status ----
        var right = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
        cols.AddChild(right);
        right.AddChild(new DeckSchematic { SizeFlagsVertical = SizeFlags.ExpandFill });
        _status = UiKit.Label("", 14, UiKit.Phosphor);
        right.AddChild(_status);

        // ---- ticker ----
        frame.AddChild(new HSeparator { MouseFilter = MouseFilterEnum.Ignore });
        var strip = new Control { ClipContents = true, CustomMinimumSize = new Vector2(0, 26), MouseFilter = MouseFilterEnum.Ignore };
        string tape = Ticker + Phase2.Lore.Hull("ticker");
        _ticker = UiKit.Label(tape + tape + tape, 16, UiKit.Amber);
        strip.AddChild(_ticker);
        frame.AddChild(strip);

        // ---- options overlay ----
        _dim = UiKit.FullRect(new ColorRect { Color = new Color(0, 0, 0, 0.78f), Visible = false });
        _dim.MouseFilter = MouseFilterEnum.Stop;
        root.AddChild(_dim);
        var centre = UiKit.FullRect(new CenterContainer());
        _dim.AddChild(centre);
        Options = new OptionsPanel();
        Options.Closed += () => ShowOptions(false);
        centre.AddChild(Options);

        // ---- who commands ----
        _pickDim = UiKit.FullRect(new ColorRect { Color = new Color(0, 0, 0, 0.84f), Visible = false });
        _pickDim.MouseFilter = MouseFilterEnum.Stop;
        root.AddChild(_pickDim);
        var middle = UiKit.FullRect(new CenterContainer());
        _pickDim.AddChild(middle);
        Pick = new CommanderPanel();
        Pick.Closed += () => _pickDim.Visible = false;
        Pick.Chosen += Begin;
        middle.AddChild(Pick);

        Tick(0f);
        if (Tests.SmokeTests.Requested) Tests.MenuTests.Run(this);
        else if (Tests.Soak.SoakRun.Requested) { App.Launch = LaunchMode.NewRun; GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, "res://scenes/Main.tscn"); }
        else if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--shots=")) is { } shots)
            GetTree().Root.CallDeferred(Node.MethodName.AddChild, new Tests.ScreenshotTool { Dir = shots["--shots=".Length..] });
    }

    Button Key(Container into, string index, string text, string note, System.Action act)
    {
        var b = UiKit.Button($" {index}   {text}{(note == "" ? "" : "    " + note.ToUpper())}", 19, heavy: true);
        b.Alignment = HorizontalAlignment.Left;
        b.CustomMinimumSize = new Vector2(560, 54);
        b.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        b.Pressed += act;
        into.AddChild(b);
        return b;
    }

    /// <summary>NEW RUN asks who commands first; the run begins from there.</summary>
    public void NewRun() { Pick.Pick(Settings.FemaleHale); _pickDim.Visible = true; }

    public void Begin(bool female)
    {
        App.FemaleHale = female;
        App.Launch = LaunchMode.NewRun;
        App.I.GoTo(App.GameScene);
    }

    public void Continue()
    {
        if (ContinueKey.Disabled) return;
        App.Launch = LaunchMode.Continue;
        App.I.GoTo(App.GameScene);
    }

    public void ShowOptions(bool on)
    {
        _dim.Visible = on;
        if (on) Options.Refresh();
    }

    public override void _Process(double delta) => Tick((float)delta);

    void Tick(float dt)
    {
        _t += dt;
        _tickerX -= dt * 70f;
        float loop = _ticker.GetMinimumSize().X / 3f;
        if (loop > 0f && _tickerX < -loop) _tickerX += loop;
        _ticker.Position = new Vector2(_tickerX, 2);
        float core = 31.5f + 0.6f * Mathf.Sin(_t * 0.7f) + 0.2f * Mathf.Sin(_t * 3.1f);
        int idle = (int)_t;
        bool blink = _t % 1.2f < 0.7f;
        _status.Text =
            $"REACTOR CORE     {core:00.0}  IDLE\n" +
            $"HULL PRESSURE    1.00 ATM  SEALED\n" +
            $"COMMAND LINK     {(blink ? "NO CARRIER" : "          ")}\n" +
            $"DRIFT CLOCK      3650 D  {idle / 3600 % 24:00}:{idle / 60 % 60:00}:{idle % 60:00}\n" +
            $"TAPE             {(_save == null ? "EMPTY" : "DAY " + Sv.I(_save, "day") + " ON FILE")}";
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (Picking)
        {
            if (e is InputEventKey { Pressed: true, Echo: false } k && Pick.Key(k.PhysicalKeycode)) GetViewport()?.SetInputAsHandled();
            return;
        }
        if (e is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Godot.Key.Escape } && _dim.Visible)
        {
            ShowOptions(false);
            GetViewport().SetInputAsHandled();
        }
    }
}
