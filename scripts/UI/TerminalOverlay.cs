using System.Linq;
using Godot;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>Morning event: full-screen A.E.G.I.S. CRT terminal. World is paused until it closes.
/// Shows status summary, overnight incidents, abandoned-crew distortion and today's directive (Obey / Defy / Defer).</summary>
public partial class TerminalOverlay : CanvasLayer
{
    public TankScene Tank;
    Control _root;
    Label _head, _status, _report, _comms, _order;
    Button _obey, _defy, _defer, _close;
    ColorRect _scan;

    public override void _Ready()
    {
        Layer = 20;
        _root = UiKit.FullRect(new Control());
        _root.MouseFilter = Control.MouseFilterEnum.Stop;
        AddChild(_root);
        var bg = UiKit.FullRect(new ColorRect { Color = new Color(0.01f, 0.03f, 0.015f, 0.97f) });
        _root.AddChild(bg);

        var frame = UiKit.Panel(UiKit.Phosphor, 24);
        frame.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        frame.OffsetLeft = 120; frame.OffsetRight = -120; frame.OffsetTop = 50; frame.OffsetBottom = -50;
        frame.AddThemeStyleboxOverride("panel", UiKit.Box(new Color(0.02f, 0.07f, 0.035f), UiKit.Phosphor, 3, 24));
        _root.AddChild(frame);

        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 10);
        frame.AddChild(v);
        _head = UiKit.Label("", 26);
        v.AddChild(_head);
        _status = UiKit.Label("", 16);
        v.AddChild(_status);
        v.AddChild(UiKit.Label("OVERNIGHT LOG ---------------------------------------------", 14, UiKit.PhosphorDim));
        _report = UiKit.Label("", 14);
        _report.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _report.CustomMinimumSize = new Vector2(0, 150);
        v.AddChild(_report);
        _comms = UiKit.Label("", 15, UiKit.Alarm);
        _comms.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        v.AddChild(_comms);
        v.AddChild(UiKit.Label("COMMAND DIRECTIVE -----------------------------------------", 14, UiKit.PhosphorDim));
        _order = UiKit.Label("", 18, UiKit.Amber);
        _order.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _order.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        v.AddChild(_order);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        _obey = UiKit.Button("OBEY", 18);
        _defy = UiKit.Button("DEFY", 18);
        _defer = UiKit.Button("DEFER (once)", 18);
        _close = UiKit.Button("[ENTER] WAKE THE CREW >", 18);
        _obey.Pressed += () => Reply(OrderReply.Obey);
        _defy.Pressed += () => Reply(OrderReply.Defy);
        _defer.Pressed += () => Reply(OrderReply.Defer);
        _close.Pressed += () => Tank.Cycle.CloseTerminal();
        foreach (var b in new[] { _obey, _defy, _defer }) { b.CustomMinimumSize = new Vector2(160, 44); row.AddChild(b); }
        var spacer = new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddChild(spacer);
        _close.CustomMinimumSize = new Vector2(300, 44);
        row.AddChild(_close);
        v.AddChild(row);

        _scan = UiKit.FullRect(new ColorRect { Color = new Color(0.4f, 1f, 0.5f, 0.03f) });
        _root.AddChild(_scan);
    }

    void Reply(OrderReply r)
    {
        Tank.Aegis.Answer(r);
        Tank.Sfx?.Play(r == OrderReply.Obey ? "bank" : "denied");
    }

    public override void _Process(double delta)
    {
        bool show = Tank.Cycle.Phase == DayPhase.Morning;
        _root.Visible = show;
        if (!show) return;
        var s = Tank.Sim;
        var a = Tank.Aegis;
        _head.Text = $"{AegisTerminal.Name} // COMMAND TERMINAL        {s.DayLabel}  0600  {(Mathf.PosMod(Tank.Anim, 1f) < 0.5f ? "_" : " ")}";
        _status.Text =
            $"HULL {s.Hull:0}%   REACTOR {s.Heat:0} (STABILITY {s.ReactorStability:0}%)   POWER {s.Power:0}%   NOISE {s.Noise:0}   COLD {s.Cold:0}\n" +
            $"RATIONS {s.Rations:0.#}   WATER {s.Water:0.#}   PUCKS {s.Pucks:0}   COOLANT {s.Coolant:0}   SHELLS {s.Shells:0}   STEWARD BATT {s.Batteries:0}\n" +
            $"CREW {s.Living.Count()}   MORALE {s.Morale:0}   COMPLIANCE {s.Compliance:0}   STEWARDS {s.StewardState}   " +
            $"ABANDONED {Tank.Run.Abandoned.Count()}";
        var lines = s.DayReport.Count == 0 ? new[] { "Quiet night. Nothing on the hull." } : s.DayReport.TakeLast(9).ToArray();
        _report.Text = string.Join("\n", lines.Select(l => "> " + l));
        _comms.Text = a.MorningComms == "" ? "" : "INCOMING ON CREW BAND (DISTORTED):\n" + a.MorningComms;
        var p = a.Pending;
        bool awaiting = a.AwaitingReply;
        _order.Text = p == null ? "> NO NEW DIRECTIVES. CARRY ON, COMMANDER."
            : awaiting ? $"> ORDER {p.Code}{(p.Deferrals > 0 ? "  [RE-TRANSMITTED]" : "")}\n> {p.Body}"
            : $"> ORDER {p.Code} DEFERRED UNTIL TOMORROW.";
        _obey.Visible = _defy.Visible = _defer.Visible = awaiting;
        _defer.Disabled = !a.CanDefer;
        _close.Disabled = awaiting;
        _close.Text = awaiting ? "ANSWER THE DIRECTIVE FIRST" : "[ENTER] WAKE THE CREW >";
        _scan.Color = new Color(0.4f, 1f, 0.5f, 0.02f + 0.015f * Mathf.Sin(Tank.Anim * 9f));
    }
}
