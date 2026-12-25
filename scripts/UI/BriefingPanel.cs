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
    UiRoot _root;
    VBoxContainer _cards, _replies;
    Label _title, _prompt;
    Button _done;
    string _shownKey = "";
    BriefingLine _picked, _heard;
    Label _words;

    public override void _Ready()
    {
        Layer = 12;
        _root = new UiRoot();
        AddChild(_root);
        var panel = UiKit.Panel(UiKit.Amber, 12);
        panel.SetAnchorsPreset(Control.LayoutPreset.RightWide);
        panel.OffsetLeft = -Width - 8; panel.OffsetRight = -8; panel.OffsetTop = 96; panel.OffsetBottom = -164; // ends above the crew strip
        _root.AddChild(panel);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 7);
        panel.AddChild(v);
        _title = UiKit.Title("", 15);
        v.AddChild(_title);
        v.AddChild(UiKit.Chevrons(6f));
        _cards = new VBoxContainer();
        _cards.AddThemeConstantOverride("separation", 5);
        _cards.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _list = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _list.AddChild(_cards);
        v.AddChild(_list);
        _prompt = UiKit.Label("", 13, UiKit.PhosphorDim);
        v.AddChild(_prompt);
        _replies = new VBoxContainer();
        _replies.AddThemeConstantOverride("separation", 5);
        v.AddChild(_replies);
        v.AddChild(new Control { SizeFlagsVertical = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore });
        _done = UiKit.Button("", 15, heavy: true);
        _done.CustomMinimumSize = new Vector2(0, 40);
        _done.Pressed += () => Tank.Cycle.EndBriefing();
        v.AddChild(_done);
    }

    ScrollContainer _list;
    Control _front, _seen;

    BriefingLine Active => _picked is { Answered: false } ? _picked : Tank.Cycle.Briefing.Current;

    public override void _Process(double delta)
    {
        bool show = Tank.Cycle.Phase == DayPhase.Briefing;
        _root.Visible = show;
        if (!show) { _shownKey = ""; _picked = _heard = null; return; }
        if (_words != null && IsInstanceValid(_words)) _words.VisibleCharacters = _heard != null && Tank.VoiceOf(_heard.Who) is { On: true } voice ? voice.Said + 1 : -1;
        FitList();
        var b = Tank.Cycle.Briefing;
        string key = $"{Tank.Sim.Day}/{b.Unanswered}/{b.Lines.IndexOf(Active)}";
        if (key == _shownKey) return;
        _shownKey = key;
        _words = null;
        if (Active is { } next && next != _heard) { _heard = next; Tank.Speak(next.Who, next.Text); }
        Rebuild(b);
    }

    /// <summary>The list is as tall as it needs to be, up to what the answers leave free; with a full house it scrolls and stays on whoever is speaking.</summary>
    void FitList()
    {
        float need = _cards.GetCombinedMinimumSize().Y, free = _list.GetParent<Control>().Size.Y - _replies.GetCombinedMinimumSize().Y - 150f;
        _list.CustomMinimumSize = new Vector2(0, Mathf.Clamp(need, 60f, Mathf.Max(120f, free)));
        if (_front != null && IsInstanceValid(_front) && _front != _seen && _front.Size.Y > 0f) { _list.EnsureControlVisible(_front); _seen = _front; }
    }

    void Rebuild(Briefing b)
    {
        _title.Text = Tank.Sim.StandingDown ? $"{Tank.Sim.DayLabel}  -  STAND-DOWN AT THE GALLEY TABLE" : $"{Tank.Sim.DayLabel}  0630  -  BREAKFAST IN THE GALLEY";
        foreach (var c in _cards.GetChildren().Concat(_replies.GetChildren())) c.QueueFree();
        var active = Active;
        if (b.Thought != "") _cards.AddChild(Wrapped($"(You, over the rim of the mug: {b.Thought})", 12, UiKit.AmberDim, Width - 60));
        _front = null;
        foreach (var line in b.Lines)
        {
            var card = Card(line, line == active);
            _cards.AddChild(card);
            if (line == active) _front = card;
        }
        if (b.Lines.Count == 0)
            _cards.AddChild(Wrapped("You pour one coffee and sit down at a table built for ten. Nobody else made it aboard.", 14, UiKit.Phosphor));

        _prompt.Text = active == null ? "" : $"YOUR ANSWER TO {active.Who.Name.ToUpper()}:";
        for (int i = 0; active != null && i < active.Options.Count; i++)
        {
            var o = active.Options[i];
            int idx = i;
            // short answers sit on one line, like the event cards; long ones keep the hint underneath
            var btn = UiKit.Button(o.Label.Length + o.Hint.Length <= 58 ? $"{i + 1}. {o.Label}   -   {o.Hint}" : $"{i + 1}. {o.Label}\n     {o.Hint}", 13);
            btn.Alignment = HorizontalAlignment.Left;
            btn.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            btn.Pressed += () => Reply(idx);
            _replies.AddChild(btn);
        }
        _done.Text = b.Unanswered == 0 ? Tank.Sim.StandingDown ? "[ENTER] LET THEM REST UNTIL MORNING >" : "[ENTER] BREAK HUDDLE, PLAN THE DAY >" : $"LEAVE THE TABLE  ({b.Unanswered} UNANSWERED: -TRUST)";
        _done.AddThemeColorOverride("font_color", b.Unanswered == 0 ? UiKit.Phosphor : UiKit.Alarm);
    }

    Control Card(BriefingLine line, bool active)
    {
        var c = line.Who;
        var card = UiKit.Card(active ? UiKit.Amber : CrtSkin.Crt1, active ? 4 : 1);
        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 8);
        // the speaker gets the room; everyone waiting (or answered) is one line you can click open
        row.AddChild(new MoodPortrait(Tank.Sim, c, active ? 64 : 20) { Voice = () => Tank.VoiceOf(c) });
        Control v;
        if (active)
        {
            v = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore };
            v.AddThemeConstantOverride("separation", 1);
            v.AddChild(UiKit.Label($"{c.Name}, {c.Role}   [{line.Tag}]   trust {c.Trust:0}  resentment {c.Resentment:0}", 11, UiKit.Amber));
            v.AddChild(_words = Wrapped($"\"{line.Text}\"", 14, UiKit.Phosphor));
        }
        else
        {
            v = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore };
            v.AddThemeConstantOverride("separation", 8);
            v.AddChild(UiKit.Label($"{c.Name.Split(' ').Last().ToUpper()} [{line.Tag}]", 11, UiKit.PhosphorDim));
            var peek = UiKit.Label(line.Answered ? "> " + line.Outcome : $"\"{line.Text}\"", 12, line.Answered ? UiKit.Amber : UiKit.Phosphor);
            peek.ClipText = true;
            peek.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            peek.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            peek.TooltipText = line.Answered ? line.Outcome : "";
            v.AddChild(peek);
        }
        row.AddChild(v);
        card.AddChild(row);
        card.GuiInput += e =>
        {
            if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } && !line.Answered) _picked = line;
        };
        return card;
    }

    static Label Wrapped(string text, int size, Color color, float width = Width - 164)
    {
        var l = UiKit.Label(text, size, color);
        l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        l.CustomMinimumSize = new Vector2(width, 0);
        return l;
    }

    void Reply(int index)
    {
        Tank.Cycle.Briefing.Answer(Active, index);
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (Tank.Cycle.Phase != DayPhase.Briefing || Tank.FileOn != null || e is not InputEventKey { Pressed: true, Echo: false } k) return;
        int n = (int)(k.PhysicalKeycode - Key.Key1);
        if (n is >= 0 and < 4) Reply(n);
        else if (k.PhysicalKeycode is Key.Enter or Key.KpEnter && Tank.Cycle.Briefing.Unanswered == 0) Tank.Cycle.EndBriefing();
        else return;
        GetViewport().SetInputAsHandled();
    }
}
