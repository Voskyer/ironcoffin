using System.Collections.Generic;
using Godot;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>Resolution pause: a centred decision card. Nothing advances until an option is chosen.</summary>
public partial class EventModal : CanvasLayer
{
    public TankScene Tank;
    UiRoot _root;
    Label _title, _body, _watch;
    VBoxContainer _options;
    GameEvent _shown;

    public override void _Ready()
    {
        Layer = 21;
        _root = new UiRoot();
        AddChild(_root);
        _root.MouseFilter = Control.MouseFilterEnum.Stop;
        _root.AddChild(UiKit.FullRect(new ColorRect { Color = new Color(0, 0, 0, 0.55f) }));

        var card = UiKit.Panel(UiKit.Alarm, 18);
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
        _body.CustomMinimumSize = new Vector2(620, 90);
        _options = new VBoxContainer();
        _options.AddThemeConstantOverride("separation", 6);
        v.AddChild(UiKit.Chevrons(8f, CrtSkin.Blood2));
        v.AddChild(_watch); v.AddChild(_title); v.AddChild(_body); v.AddChild(_options);
    }

    public override void _Process(double delta)
    {
        var ev = Tank.Cycle.Phase == DayPhase.Event ? Tank.Cycle.Current : null;
        _root.Visible = ev != null;
        if (ev == null || ev == _shown) return;
        _shown = ev;
        Tank.Sfx?.Play(ev.Kind == "impact" ? "thud" : ev.Kind.EndsWith("_after") ? "click" : ev.Kind is "hatch" or "story" or "broadcast" ? "groan" : "klaxon", -6f);
        _watch.Text = $"{Tank.Sim.DayLabel}  //  {Tank.Cycle.WatchLabel}  //  THE DAY WAITS FOR YOU";
        _title.Text = ev.Title.ToUpper();
        _body.Text = ev.Body;
        foreach (var child in _options.GetChildren()) child.QueueFree();
        for (int i = 0; i < ev.Options.Count; i++)
        {
            var o = ev.Options[i];
            int idx = i;
            var b = UiKit.Button($"{i + 1}. {o.Label}{(o.Hint != "" ? "   -  " + o.Hint : "")}", 14, heavy: true);
            b.Alignment = HorizontalAlignment.Left;
            b.Disabled = !o.Enabled;
            b.CustomMinimumSize = new Vector2(620, 38);
            b.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            b.Pressed += () => Tank.Cycle.Choose(idx);
            _options.AddChild(b);
        }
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
