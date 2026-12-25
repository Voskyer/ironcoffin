using System.Linq;
using System.Text;
using Godot;
using IronCoffin.Audio;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>Morning event: the A.E.G.I.S. command terminal, a full-screen CRT monitor. The world is paused until it closes.
/// The day's status, overnight log, abandoned-crew distortion and directive print out dot-matrix style; the directive is
/// answered on three hardware keys (OBEY / DEFY / DEFER).</summary>
public partial class TerminalOverlay : CanvasLayer
{
    public const float CharsPerSecond = 300f;
    public TankScene Tank;
    Control _root;
    CrtBezel _bezel;
    Label _head, _clock, _sender;
    RichTextLabel _print;
    Button _obey, _defy, _defer, _close;
    string _plain = "";
    float _shown;

    public bool Printing => _shown < _plain.Length;

    public override void _Ready()
    {
        Layer = 20;
        _root = new UiRoot();
        AddChild(_root);
        _root.MouseFilter = Control.MouseFilterEnum.Stop;
        _root.AddChild(UiKit.FullRect(new ColorRect { Color = new Color(0.008f, 0.012f, 0.010f, 0.985f) }));

        _bezel = new CrtBezel { Nameplate = "A.E.G.I.S.  COMMAND TERMINAL  //  UNIT 01", Rim = 40f, Lip = 62f };
        _bezel.Leds.Add(("PWR", CrtSkin.Crt3, () => 1));
        _bezel.Leds.Add(("LINK", CrtSkin.Amber3, () => Tank.Sim.Dark ? 0 : Printing ? 2 : 1));
        _bezel.Leds.Add(("ORDER", CrtSkin.BloodLit, () => Tank.Aegis.AwaitingReply ? 2 : 0));
        _bezel.Leds.Add(("AUX", CrtSkin.Crt3, () => !Tank.Sim.StewardsKnown ? 0 : Tank.Sim.StewardsCalm ? 1 : 2));
        _bezel.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _bezel.OffsetLeft = 70; _bezel.OffsetRight = -70; _bezel.OffsetTop = 24; _bezel.OffsetBottom = -24;
        _root.AddChild(_bezel);
        _bezel.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true }) SkipPrint(); };

        var v = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        v.AddThemeConstantOverride("separation", 8);
        _bezel.Body.AddChild(v);
        var top = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _head = UiKit.Title($"{AegisTerminal.Name} // COMMAND TERMINAL", 22, UiKit.Phosphor);
        _clock = UiKit.Label("", 22, UiKit.Phosphor);
        top.AddChild(_head); top.AddChild(UiKit.Spacer()); top.AddChild(_clock);
        v.AddChild(top);
        v.AddChild(_sender = UiKit.Label("", 12, UiKit.AmberDim)); // who sends the orders, and to which hull
        v.AddChild(new HSeparator { MouseFilter = Control.MouseFilterEnum.Ignore });

        _print = new RichTextLabel
        {
            BbcodeEnabled = true, ScrollActive = false, MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill, AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        _print.AddThemeFontSizeOverride("normal_font_size", 15);
        _print.AddThemeConstantOverride("line_separation", 3);
        v.AddChild(_print);

        v.AddChild(UiKit.Chevrons(6f, CrtSkin.Amber1));
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 14);
        _obey = UiKit.HardKey("OBEY", CrtSkin.Crt3);
        _defy = UiKit.HardKey("DEFY", CrtSkin.BloodLit);
        _defer = UiKit.HardKey("DEFER (ONCE)", CrtSkin.Amber3);
        _close = UiKit.Button("[ENTER] WAKE THE CREW >", 18, heavy: true);
        _obey.Pressed += () => Reply(OrderReply.Obey);
        _defy.Pressed += () => Reply(OrderReply.Defy);
        _defer.Pressed += () => Reply(OrderReply.Defer);
        _close.Pressed += () => Tank.Cycle.CloseTerminal();
        foreach (var b in new[] { _obey, _defy, _defer }) { b.CustomMinimumSize = new Vector2(190, 52); row.AddChild(b); }
        row.AddChild(UiKit.Spacer());
        _close.CustomMinimumSize = new Vector2(340, 52);
        row.AddChild(_close);
        v.AddChild(row);
    }

    void Reply(OrderReply r)
    {
        Tank.Aegis.Answer(r);
        Tank.Sfx?.Play(r == OrderReply.Obey ? "bank" : "denied");
    }

    public void SkipPrint() => _shown = _plain.Length;

    public override void _Process(double delta)
    {
        bool show = Tank.Cycle.Phase == DayPhase.Morning;
        if (_root.Visible && !show) Sfx.I?.Loop("printloop", 0f);
        _root.Visible = show;
        if (!show) { _plain = ""; _shown = 0f; return; }
        var s = Tank.Sim;
        var a = Tank.Aegis;
        _clock.Text = $"{s.DayLabel}  0600 {(Mathf.PosMod(Tank.Anim, 1f) < 0.5f ? "_" : " ")}";

        // with the terminal out, the same desk holds a log that the crew keep by hand: nobody sends it, and nothing in it is an order
        bool dark = s.Dark;
        _bezel.Nameplate = dark ? Shutdown.Line("plate") : "A.E.G.I.S.  COMMAND TERMINAL  //  UNIT 01";
        _head.Text = dark ? Shutdown.Line("plate") : $"{AegisTerminal.Name} // COMMAND TERMINAL";
        _sender.Text = dark ? Shutdown.Line("plate_sub") : Lore.Hull("terminal");

        var bb = new StringBuilder();
        var plain = new StringBuilder();
        void Line(string text, Color c, int size = 15)
        {
            plain.Append(text).Append('\n');
            bb.Append($"[font_size={size}][color=#{c.ToHtml(false)}]{text.Replace("[", "[lb]")}[/color][/font_size]\n");
        }
        Line($"HULL {s.Hull:0}%   REACTOR {s.Heat:0} (STABILITY {s.ReactorStability:0}%)   POWER {s.Power:0}%   NOISE {s.Noise:0}   COLD {s.Cold:0}", UiKit.Phosphor, 16);
        Line($"RATIONS {s.Rations:0.#}   WATER {s.Water:0.#}   PUCKS {s.Pucks:0}   COOLANT {s.Coolant:0}   SHELLS {s.Shells:0}   {(s.StewardsKnown ? "STEWARD BATT" : "S-CELLS")} {s.Batteries:0}", UiKit.Phosphor, 16);
        Line($"CREW {s.Living.Count()}   MORALE {s.Morale:0}{(dark ? "" : $"   COMPLIANCE {s.Compliance:0}")}{(s.StewardsKnown ? "   STEWARDS " + s.StewardState : "")}   ABANDONED {Tank.Run.Abandoned.Count()}", UiKit.Phosphor, 16);
        Line("", UiKit.Phosphor, 6);
        Line("OVERNIGHT LOG " + new string('-', 60), UiKit.PhosphorDim, 13);
        var lines = s.DayReport.Count == 0 ? new[] { dark ? Shutdown.Line("log_empty") : "Quiet night. Nothing on the hull." } : s.DayReport.TakeLast(7).ToArray();
        foreach (var l in lines) Line("> " + l, UiKit.Phosphor, 14);
        if (a.Traffic.Count > 0)
        {
            Line("", UiKit.Phosphor, 6);
            Line((dark ? Shutdown.Line("log_notes") : "COMMAND TRAFFIC") + " " + new string('-', 58), UiKit.PhosphorDim, 13);
            foreach (var l in a.Traffic) Line("> " + l, UiKit.Amber, 14);
        }
        if (a.MorningComms != "")
        {
            Line("", UiKit.Phosphor, 6);
            Line("INCOMING ON CREW BAND (DISTORTED):", UiKit.Alarm);
            Line(a.MorningComms, UiKit.Alarm);
        }
        Line("", UiKit.Phosphor, 6);
        if (!dark) Line("COMMAND DIRECTIVE " + new string('-', 56), UiKit.PhosphorDim, 13);
        var p = a.Pending;
        bool awaiting = a.AwaitingReply;
        if (dark) Line("> " + Shutdown.Line("log_none"), UiKit.Amber, 17);
        else if (p == null) Line("> NO NEW DIRECTIVES. CARRY ON, COMMANDER.", UiKit.Amber, 19);
        else if (awaiting) { Line($"> ORDER {p.Code}{(a.Deferrals > 0 ? "  [RE-TRANSMITTED]" : "")}  //  {s.Fill(p.Title).ToUpper()}", UiKit.Amber, 18); Line("> " + s.Fill(p.Body), UiKit.Amber, 17); }
        else Line($"> ORDER {p.Code} DEFERRED UNTIL TOMORROW.", UiKit.Amber, 19);

        // dot-matrix printout: text that is already on the paper stays, anything new is typed after it
        string now = plain.ToString();
        if (now != _plain)
        {
            int same = 0;
            while (same < now.Length && same < _plain.Length && now[same] == _plain[same]) same++;
            _shown = Mathf.Min(_shown, same);
            _plain = now;
            _print.Text = bb.ToString();
        }
        bool printing = Printing;
        if (printing) _shown = Mathf.Min(_plain.Length, _shown + CharsPerSecond * (float)delta);
        _print.VisibleCharacters = Printing ? (int)_shown : -1;
        Sfx.I?.Loop("printloop", printing ? 0.4f : 0f);

        _obey.Visible = _defy.Visible = _defer.Visible = awaiting;
        _defer.Disabled = !a.CanDefer;
        _close.Disabled = awaiting;
        _close.Text = awaiting ? "ANSWER THE DIRECTIVE FIRST" : "[ENTER] WAKE THE CREW >";
    }

    public override void _ExitTree() => Sfx.I?.Loop("printloop", 0f);
}
