using System.Linq;
using Godot;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>Breakfast conversation: every crewmate's line down the right side, the current speaker's replies below.
/// The deck stays visible on the left so you can see who is sitting at the table.</summary>
public partial class BriefingPanel : CanvasLayer
{
    public const float Width = 560f;
    public TankScene Tank;
    Control _root;
    VBoxContainer _cards, _replies;
    Label _title, _prompt;
    Button _done;
    string _shownKey = "";
    BriefingLine _picked;

    public override void _Ready()
    {
        Layer = 12;
        _root = UiKit.FullRect(new Control());
        AddChild(_root);
        var panel = UiKit.Panel(UiKit.Amber, 12);
        panel.SetAnchorsPreset(Control.LayoutPreset.RightWide);
        panel.OffsetLeft = -Width - 8; panel.OffsetRight = -8; panel.OffsetTop = 104; panel.OffsetBottom = -112;
        _root.AddChild(panel);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 7);
        panel.AddChild(v);
        _title = UiKit.Label("", 19, UiKit.Amber);
        v.AddChild(_title);
        _cards = new VBoxContainer();
        _cards.AddThemeConstantOverride("separation", 5);
        v.AddChild(_cards);
        _prompt = UiKit.Label("", 13, UiKit.PhosphorDim);
        v.AddChild(_prompt);
        _replies = new VBoxContainer();
        _replies.AddThemeConstantOverride("separation", 5);
        v.AddChild(_replies);
        v.AddChild(new Control { SizeFlagsVertical = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore });
        _done = UiKit.Button("", 15);
        _done.CustomMinimumSize = new Vector2(0, 40);
        _done.Pressed += () => Tank.Cycle.EndBriefing();
        v.AddChild(_done);
    }

    BriefingLine Active => _picked is { Answered: false } ? _picked : Tank.Cycle.Briefing.Current;

    public override void _Process(double delta)
    {
        bool show = Tank.Cycle.Phase == DayPhase.Briefing;
        _root.Visible = show;
        if (!show) { _shownKey = ""; _picked = null; return; }
        var b = Tank.Cycle.Briefing;
        string key = $"{Tank.Sim.Day}/{b.Unanswered}/{b.Lines.IndexOf(Active)}";
        if (key == _shownKey) return;
        _shownKey = key;
        Rebuild(b);
    }

    void Rebuild(Briefing b)
    {
        _title.Text = $"{Tank.Sim.DayLabel}  0630  -  BREAKFAST IN THE GALLEY";
        foreach (var c in _cards.GetChildren().Concat(_replies.GetChildren())) c.QueueFree();
        var active = Active;
        foreach (var line in b.Lines) _cards.AddChild(Card(line, line == active));
        if (b.Lines.Count == 0)
            _cards.AddChild(Wrapped("You pour one coffee and sit down at a table built for eight. Nobody else made it aboard.", 14, UiKit.Phosphor));

        _prompt.Text = active == null ? "" : $"YOUR ANSWER TO {active.Who.Name.ToUpper()}:";
        for (int i = 0; active != null && i < active.Options.Count; i++)
        {
            var o = active.Options[i];
            int idx = i;
            var btn = UiKit.Button($"{i + 1}. {o.Label}\n     {o.Hint}", 13);
            btn.Alignment = HorizontalAlignment.Left;
            btn.Pressed += () => Reply(idx);
            _replies.AddChild(btn);
        }
        _done.Text = b.Unanswered == 0 ? "[ENTER] BREAK HUDDLE, PLAN THE DAY >" : $"LEAVE THE TABLE  ({b.Unanswered} UNANSWERED: -TRUST)";
        _done.AddThemeColorOverride("font_color", b.Unanswered == 0 ? UiKit.Phosphor : UiKit.Alarm);
    }

    Control Card(BriefingLine line, bool active)
    {
        var c = line.Who;
        var card = UiKit.Panel(active ? UiKit.Amber : new Color(0.2f, 0.28f, 0.2f), 6);
        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 8);
        row.AddChild(new ColorRect { Color = c.Color, CustomMinimumSize = new Vector2(34, 40), SizeFlagsVertical = Control.SizeFlags.ShrinkBegin, MouseFilter = Control.MouseFilterEnum.Ignore });
        var v = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore };
        v.AddThemeConstantOverride("separation", 1);
        v.AddChild(UiKit.Label($"{c.Name}, {c.Role}   [{line.Tag}]   trust {c.Trust:0}  resentment {c.Resentment:0}", 11, active ? UiKit.Amber : UiKit.PhosphorDim));
        v.AddChild(Wrapped($"\"{line.Text}\"", 14, line.Answered ? UiKit.PhosphorDim : UiKit.Phosphor));
        if (line.Answered) v.AddChild(Wrapped("> " + line.Outcome, 12, UiKit.Amber));
        row.AddChild(v);
        card.AddChild(row);
        card.GuiInput += e =>
        {
            if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } && !line.Answered) _picked = line;
        };
        return card;
    }

    static Label Wrapped(string text, int size, Color color)
    {
        var l = UiKit.Label(text, size, color);
        l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        l.CustomMinimumSize = new Vector2(Width - 100, 0);
        return l;
    }

    void Reply(int index)
    {
        Tank.Cycle.Briefing.Answer(Active, index);
        Tank.Sfx?.Play("click");
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (Tank.Cycle.Phase != DayPhase.Briefing || e is not InputEventKey { Pressed: true, Echo: false } k) return;
        int n = (int)(k.PhysicalKeycode - Key.Key1);
        if (n is >= 0 and < 3) Reply(n);
        else if (k.PhysicalKeycode is Key.Enter or Key.KpEnter && Tank.Cycle.Briefing.Unanswered == 0) Tank.Cycle.EndBriefing();
        else return;
        GetViewport().SetInputAsHandled();
    }
}
