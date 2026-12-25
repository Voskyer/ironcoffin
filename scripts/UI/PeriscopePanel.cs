using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Audio;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>The gunnery station ([V], or click the scope): the glass on the left, the radar on the right on the same bearings, and under it the
/// firing keys. Nothing here tells the player what to do: ping, mark and fire are three separate things done by hand, and the lamps show which
/// of them the guns have to go on. Anything identified goes straight into the dossier.</summary>
public partial class PeriscopePanel : CanvasLayer
{
    public TankScene Tank;
    UiRoot _root;
    Label _bearing, _claim, _seen, _status, _report, _aim;
    Label _radarLamp, _scopeLamp;
    ProgressBar _charge, _focus;
    Button _ping, _mark, _tell;
    readonly Dictionary<string, Button> _keys = new();
    PeriscopeView _glass;
    public RadarDisplay Radar { get; private set; }
    public SonarEar Ear { get; private set; }
    Record _last;

    Periscope Scope => Tank.Scope;
    static readonly Dictionary<string, string> Names = new() { ["cannon"] = "MAIN GUN", ["salvo"] = "BOTH GUNS", ["mortar"] = "MORTAR", ["bolters"] = "BOLTERS", ["torpedo"] = "TORPEDO", ["mines"] = "MINE CHUTE" };
    /// <summary>What a firing key says (for the tests).</summary>
    public string KeyText(string key) => _keys[key].Text;
    public string ReportText => _report.Text;

    public override void _Ready()
    {
        Layer = 15;
        _root = new UiRoot { Visible = false };
        AddChild(_root);
        var panel = UiKit.Panel(UiKit.PhosphorDim, 10);
        panel.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        panel.OffsetLeft = -478; panel.OffsetRight = 478; panel.OffsetTop = 102;
        _root.AddSheet(panel);
        var v = Column(4);
        panel.AddChild(v);
        var head = Row(12);
        head.AddChild(UiKit.Title("GUNNERY STATION", 17));
        head.AddChild(_bearing = UiKit.Title("", 17, UiKit.Phosphor));
        head.AddChild(UiKit.Spacer());
        var close = UiKit.Button("[V] LEAVE THE STATION", 13);
        close.Pressed += () => Tank.ToggleScope();
        head.AddChild(close);
        v.AddChild(head);
        v.AddChild(UiKit.Chevrons(6f));
        var row = Row(12);
        v.AddChild(row);
        row.AddChild(Eyepiece());
        row.AddChild(Instruments());
        AddChild(Ear = new SonarEar { Open = () => Tank.AtInstruments && Tank.ScopeOpen, Radar = Radar, Sim = Tank.Sim });
        Tank.Sim.Thud += _glass.Jolt;
    }

    static VBoxContainer Column(int gap) { var c = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; c.AddThemeConstantOverride("separation", gap); return c; }
    static HBoxContainer Row(int gap) { var c = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; c.AddThemeConstantOverride("separation", gap); return c; }

    static Label Page(float width, float height, int size = 12, Color? colour = null)
    {
        var l = UiKit.Label("", size, colour);
        l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        l.CustomMinimumSize = new Vector2(width, height);
        l.ClipText = true;
        return l;
    }

    /// <summary>Left: the glass, its battery and focus, and what is claimed beside what is seen.</summary>
    Control Eyepiece()
    {
        var port = new SubViewport { Size = new Vector2I(PeriscopeView.Res, PeriscopeView.Res), Disable3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.WhenParentVisible };
        port.AddChild(_glass = new PeriscopeView { Scope = Scope, Sim = Tank.Sim });
        var glass = new TextureRect
        {
            CustomMinimumSize = new Vector2(PeriscopeView.Res * 2, PeriscopeView.Res * 2), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest, MouseFilter = Control.MouseFilterEnum.Stop,
        };
        glass.AddChild(port);
        glass.Texture = port.GetTexture();
        glass.GuiInput += e => { if (e is InputEventMouseMotion m && m.ButtonMask.HasFlag(MouseButtonMask.Left)) Scope.Turn(-m.Relative.X * 0.1f); };
        var left = Column(3);
        left.AddChild(glass);
        var bars = Row(8);
        bars.AddChild(UiKit.Label("MAST BATTERY", 10, UiKit.PhosphorDim));
        bars.AddChild(_charge = UiKit.Bar(CrtSkin.Amber2, 130, 8));
        bars.AddChild(UiKit.Label("FOCUS", 10, UiKit.PhosphorDim));
        bars.AddChild(_focus = UiKit.Bar(CrtSkin.Crt2, 130, 8));
        left.AddChild(bars);
        left.AddChild(_claim = Page(460, 30, 11, UiKit.Amber));
        left.AddChild(_seen = Page(460, 60));
        return left;
    }

    /// <summary>Right: the radar, the two lamps, the readout, and the keys.</summary>
    Control Instruments()
    {
        var side = Column(5);
        side.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        side.AddChild(Radar = new RadarDisplay { Sim = Tank.Sim, Scope = Scope, Detailed = true, MouseFilter = Control.MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(318, 318), SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter });
        var lamps = Row(10);
        lamps.AddChild(_radarLamp = UiKit.Label("", 12));
        lamps.AddChild(_scopeLamp = UiKit.Label("", 12));
        lamps.AddChild(UiKit.Spacer());
        lamps.AddChild(_aim = UiKit.Label("", 12, UiKit.Amber));
        side.AddChild(lamps);
        var hands = Row(5);
        hands.AddChild(_ping = Hand("[P] PING", () => Tank.PingRadar(), "One pulse of the radar: exact bearing and range. A little noise"));
        hands.AddChild(_mark = Hand("[E] MARK", () => Tank.MarkTarget(), "Hold the target steady in the ring until it is sharp, then mark it"));
        hands.AddChild(_tell = Hand("REPORT", () => Tank.OpenReport(), "Tell A.E.G.I.S. something without firing. Also at the terminal on Deck 1"));
        side.AddChild(hands);
        side.AddChild(_report = Page(430, 84, 12, UiKit.Phosphor));
        side.AddChild(UiKit.Chevrons(5f, CrtSkin.Blood2));
        var grid = new GridContainer { Columns = 3, MouseFilter = Control.MouseFilterEnum.Ignore };
        grid.AddThemeConstantOverride("h_separation", 5);
        grid.AddThemeConstantOverride("v_separation", 5);
        foreach (string key in TankSim.FireKeys)
        {
            var b = Hand("", () => Tank.Fire(key), "");
            b.CustomMinimumSize = new Vector2(0, 46);
            grid.AddChild(_keys[key] = b);
        }
        side.AddChild(grid);
        side.AddChild(_status = Page(430, 28, 10, UiKit.PhosphorDim));
        return side;
    }

    static Button Hand(string text, System.Action press, string tip)
    {
        var b = UiKit.Button(text, 12, heavy: true);
        b.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        b.ClipText = true;
        b.TooltipText = tip;
        b.Pressed += press;
        return b;
    }

    public override void _Process(double delta)
    {
        bool show = Tank.AtInstruments && Tank.ScopeOpen;
        if (_root.Visible && !show) { Sfx.I?.StopLoops("static"); _last = null; }
        _root.Visible = show;
        if (!show) return;
        if (!Scope.Raised) { Tank.CloseScope(); Tank.Hint = "PERISCOPE BATTERY FLAT. The mast drops on its own."; return; }
        float dt = (float)delta;
        float dir = Axis(Key.D, Key.Right) - Axis(Key.A, Key.Left);
        if (dir != 0f) Scope.Turn(dir * (Input.IsPhysicalKeyPressed(Key.Shift) ? 9f : 42f) * dt);
        Sfx.I?.Loop("static", dir != 0f ? 0.05f : 0.015f, 0.6f);
        if (Scope.Tick(dt) is { } page) { _last = page; Sfx.I?.Play("lock", -8f, 0.8f); }
        ShowGlass();
        ShowInstruments();
    }

    void ShowGlass()
    {
        _glass.Bob = Tank.Walk.Offset(0, IronCoffin.Core.Settings.Rumble).Y;
        var s = Tank.Sim;
        var fix = Scope.InReticle;
        _bearing.Text = $"BEARING {Scope.Bearing:000}";
        _charge.Value = Scope.Charge;
        _focus.Value = Scope.Focus * 100f;
        bool sharp = fix != null && Scope.Focus >= 1f;
        if (sharp && !Periscope.Targets.Contains(fix.What)) _last = s.Story.Dossier.Find(r => r.Kind == "SCOPE" && r.Id == fix.What.Id);
        if (!sharp) (_claim.Text, _seen.Text) = (fix != null ? "" : Says("NOTHING TO REPORT ON THIS BEARING."), fix != null ? "Something. Hold it in the ring." : "Ash. Fog. The edge of the lens.");
        else if (Periscope.Targets.Contains(fix.What)) (_claim.Text, _seen.Text) = (Says(s.Fill(fix.What.Claim)), $"{fix.What.Title.ToUpper()}. {s.Fill(fix.What.Text)}");
        else if (_last != null) (_claim.Text, _seen.Text) = (Says(_last.Claim), $"{_last.Title.ToUpper()}. {_last.Text}");
        _seen.TooltipText = _seen.Text;
    }

    /// <summary>What A.E.G.I.S. makes of it. In a hull without one there is only what was seen.</summary>
    string Says(string claim) => Tank.Sim.Dark || claim == "" ? "" : "A.E.G.I.S. SAYS: " + claim;

    void ShowInstruments()
    {
        var s = Tank.Sim;
        var sights = s.Sights;
        var target = sights.Now;
        static void Lamp(Label l, string text, bool on) { l.Text = (on ? "(#) " : "( ) ") + text; l.AddThemeColorOverride("font_color", on ? UiKit.Amber : UiKit.PhosphorDim); }
        Lamp(_radarLamp, "RADAR FIX", sights.Plotted);
        Lamp(_scopeLamp, "SCOPE MARK", sights.Marked);
        _aim.Text = target == null ? "NO TARGET" : Sights.Word(sights.Aim);
        _ping.Disabled = !s.RadarOnline;
        _mark.Disabled = !Scope.MarkReady;
        UiKit.Lit(_mark, Scope.MarkReady);
        _tell.Visible = s.OnRange;
        _report.Text = sights.Report == "" ? "NOTHING PLOTTED." : sights.Report;
        for (int i = 0; i < TankSim.FireKeys.Length; i++)
        {
            string key = TankSim.FireKeys[i], why = s.WhyNot(key);
            var b = _keys[key];
            b.Text = why == "" ? $"[{i + 1}] {Names[key]}\n{s.Odds(key) * 100f:0}%" : $"[{i + 1}] {Names[key]}\n-";
            b.TooltipText = why == "" ? $"{s.Odds(key) * 100f:0}% with what the guns know now. Costs {s.Cost(key)}" : why;
            b.Disabled = why != "";
        }
        string next = Tank.Cycle.Phase == DayPhase.Action ? "ENTER lets the clock run on.  " : "";
        string dead = target == null ? "" : TankSim.FireKeys.Take(2).Select(s.WhyNot).FirstOrDefault(w => w != "") is { } w ? $"  Main guns: {w}." : "";
        _status.Text = $"A D / ARROWS turn, SHIFT slow, or drag the glass. {next}{(Scope.Manned ? "Operator at the scope: focus is faster." : "")}{dead}";
    }

    static float Axis(Key a, Key b) => Input.IsPhysicalKeyPressed(a) || Input.IsPhysicalKeyPressed(b) ? 1f : 0f;

    public override void _UnhandledInput(InputEvent e)
    {
        if (!_root.Visible || e is not InputEventKey { Pressed: true, Echo: false } k) return;
        switch (k.PhysicalKeycode)
        {
            case Key.V: Tank.ToggleScope(); break;
            case Key.P: Tank.PingRadar(); break;
            case Key.E: Tank.MarkTarget(); break;
            case >= Key.Key1 and <= Key.Key6: Tank.Fire(TankSim.FireKeys[(int)(k.PhysicalKeycode - Key.Key1)]); break;
            case Key.Enter or Key.KpEnter: Tank.CloseScope(); if (Tank.Cycle.Phase == DayPhase.Action) Tank.CarryOn(); break;
            default: return;
        }
        GetViewport().SetInputAsHandled();
    }

    public override void _ExitTree() => Sfx.I?.StopLoops("static");
}
