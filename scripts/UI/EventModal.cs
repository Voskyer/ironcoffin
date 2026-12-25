using System.Linq;
using Godot;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>Resolution pause: a centred decision card. Nothing advances until an option is chosen.</summary>
public partial class EventModal : CanvasLayer
{
    public TankScene Tank;
    UiRoot _root;
    PanelContainer _card;
    const float StripRoom = 172f;
    Label _title, _body, _watch;
    TextureRect _picture;
    VBoxContainer _options, _voices, _reading;
    /// <summary>What is said on the card scrolls when there is no room for all of it (v0.33). The choices never do: every one is always on the screen.</summary>
    ScrollContainer _scroll;
    const float Narrow = 620f, Wide = 860f, PictureHeight = 170f, LeastPicture = 110f, LeastRead = 90f;
    float _width = Narrow;
    Label _more;
    GameEvent _shown;

    public override void _Ready()
    {
        Layer = 21;
        _root = new UiRoot();
        AddChild(_root);
        _root.MouseFilter = Control.MouseFilterEnum.Stop;
        _root.AddChild(UiKit.FullRect(new ColorRect { Color = new Color(0, 0, 0, 0.55f) }));

        var card = _card = UiKit.Panel(UiKit.Alarm, 18);
        card.SetAnchorsPreset(Control.LayoutPreset.Center);
        card.OffsetLeft = -330; card.OffsetRight = 330; card.OffsetTop = -210; card.OffsetBottom = 210;
        card.GrowVertical = Control.GrowDirection.Both; card.GrowHorizontal = Control.GrowDirection.Both;
        _root.AddChild(card);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 10);
        card.AddChild(v);
        _watch = UiKit.Label("", 12, UiKit.PhosphorDim);
        _title = UiKit.Title("", 22, UiKit.Alarm);
        _body = UiKit.Label("", 15);
        _body.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _body.CustomMinimumSize = new Vector2(Narrow, 90);
        _options = new VBoxContainer();
        _options.AddThemeConstantOverride("separation", 6);
        v.AddChild(UiKit.Chevrons(8f, CrtSkin.Blood2));
        _voices = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _voices.AddThemeConstantOverride("separation", 4);
        _picture = new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, CustomMinimumSize = new Vector2(620, 0), TextureFilter = CanvasItem.TextureFilterEnum.Nearest, MouseFilter = Control.MouseFilterEnum.Ignore };
        v.AddChild(_watch); v.AddChild(_title); v.AddChild(_picture);
        _reading = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Pass, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _reading.AddThemeConstantOverride("separation", 10);
        _reading.AddChild(_body); _reading.AddChild(_voices);
        _scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _scroll.AddChild(_reading);
        v.AddChild(_scroll);
        _more = UiKit.Label("", 11, UiKit.AmberDim);
        v.AddChild(_more); v.AddChild(_options);
    }

    public override void _Process(double delta)
    {
        var ev = Tank.Cycle.Phase == DayPhase.Event && !Tank.TripRunning && !Tank.AwayBusy ? Tank.Cycle.Current : null;
        if (ev is { Drawer: > 0 }) ev = null; // behind the terminal it is ShutdownView that speaks
        _root.Visible = ev != null;
        if (ev != null) // a tall card slides up rather than cover the crew strip
        {
            float read = _reading.GetCombinedMinimumSize().Y, picture = _picture.Visible ? _picture.CustomMinimumSize.Y : 0f;
            float room = _root.Size.Y - StripRoom - 6f - (_card.GetCombinedMinimumSize().Y - _scroll.CustomMinimumSize.Y - picture);
            // the painting gives way to the words first, and goes altogether where the UI scale leaves no room for both
            float tall = _picture.Visible ? Mathf.Clamp(room - read, room >= LeastPicture + LeastRead ? LeastPicture : 0f, PictureHeight) : 0f;
            if (!Mathf.IsEqualApprox(picture, tall)) _picture.CustomMinimumSize = new Vector2(_width, tall);
            float shown = Mathf.Min(read, Mathf.Max(LeastRead, room - tall));
            _more.Text = shown < read - 1f && _scroll.ScrollVertical + shown < read - 4f ? "MORE BELOW: MOUSE WHEEL OVER THE TEXT" : "";
            if (!Mathf.IsEqualApprox(_scroll.CustomMinimumSize.Y, shown)) _scroll.CustomMinimumSize = new Vector2(_width + (shown < read ? 14f : 0f), shown);
            var min = _card.GetCombinedMinimumSize();
            var at = new Vector2((_root.Size.X - min.X) / 2f, Mathf.Max(6f, Mathf.Min((_root.Size.Y - min.Y) / 2f, _root.Size.Y - StripRoom - min.Y)));
            if (!_card.Size.IsEqualApprox(min)) _card.Size = min;
            if (!_card.Position.IsEqualApprox(at)) _card.Position = at;
        }
        if (ev == null || ev == _shown) return;
        _shown = ev;
        Tank.Sfx?.Play(ev.Kind == "impact" ? "thud" : ev.Kind.EndsWith("_after") ? "click" : ev.Kind is "hatch" or "story" or "broadcast" or "anomaly" or "breakdown" ? "groan" : ev.Kind is "halt" or "hail" or "target" ? "squelch" : "klaxon", -6f);
        _watch.Text = $"{Tank.Sim.DayLabel}  //  {Tank.Cycle.WatchLabel}  //  THE DAY WAITS FOR YOU";
        _title.Text = ev.Title.ToUpper();
        _body.Text = ev.Body;
        // a card with a painting, or with a lot to say, is a wide one
        _width = ev.Picture != "" || ev.Body.Length + ev.Voices.Sum(x => x.Text.Length) > 800 ? Wide : Narrow;
        _body.CustomMinimumSize = new Vector2(_width, 60);
        _scroll.CustomMinimumSize = new Vector2(_width, 60);
        _scroll.ScrollVertical = 0;
        _picture.Visible = ev.Picture != "";
        if (ev.Picture != "") { _picture.Texture = Core.Art.Tex(ev.Picture); _picture.CustomMinimumSize = new Vector2(_width, PictureHeight); }
        foreach (var child in _options.GetChildren().Concat(_voices.GetChildren())) { child.GetParent().RemoveChild(child); child.QueueFree(); }
        _voices.Visible = ev.Voices.Count > 0;
        foreach (var said in ev.Voices) _voices.AddChild(VoiceRow(Tank.Sim, said, (int)_width, said.Favours >= 0 ? $"WANTS {said.Favours + 1}" : "", UiKit.Amber));
        for (int i = 0; i < ev.Options.Count; i++)
        {
            var o = ev.Options[i];
            int idx = i;
            var b = UiKit.Button($"{i + 1}. {o.Label}{(o.Hint != "" ? "   -  " + o.Hint : "")}", 14, heavy: true);
            b.Alignment = HorizontalAlignment.Left;
            b.Disabled = !o.Enabled;
            b.CustomMinimumSize = new Vector2(_width, 38);
            b.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            b.Pressed += () => Tank.Cycle.Choose(idx);
            _options.AddChild(b);
        }
    }

    /// <summary>One of the crew saying their piece: face, name, words, and which way they lean.</summary>
    public static Control VoiceRow(TankSim sim, Counsel said, int width, string lean, Color colour)
    {
        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 10);
        row.AddChild(new MoodPortrait(sim, said.Who, 44));
        var words = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        words.AddThemeConstantOverride("separation", 0);
        var head = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        head.AddThemeConstantOverride("separation", 12);
        head.AddChild(UiKit.Label(said.Who.Name.ToUpper(), 11, UiKit.AmberDim));
        head.AddChild(UiKit.Label(lean, 11, colour));
        var text = UiKit.Label($"\"{said.Text}\"", 13);
        text.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        text.CustomMinimumSize = new Vector2(width - 54, 0);
        words.AddChild(head); words.AddChild(text);
        row.AddChild(words);
        return row;
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (!_root.Visible || e is not InputEventKey { Pressed: true, Echo: false } k) return;
        int n = (int)(k.PhysicalKeycode - Key.Key1);
        if (k.PhysicalKeycode is Key.Enter or Key.KpEnter && _shown?.Options.Count == 1) n = 0;
        if (n >= 0 && n < 9 && _shown != null && n < _shown.Options.Count)
        {
            Tank.Cycle.Choose(n);
            GetViewport().SetInputAsHandled();
        }
    }
}
