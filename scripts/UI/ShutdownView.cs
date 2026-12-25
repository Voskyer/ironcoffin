using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Audio;
using IronCoffin.Core;
using IronCoffin.Phase2;
using Shutdown = IronCoffin.Phase2.Shutdown;

namespace IronCoffin.UI;

/// <summary>The crawlspace behind the terminal (v0.32): one drawer of A.E.G.I.S. at a time, instead of a card. What it says is typed out, slower and
/// worse with every drawer that is out; eight lamps go dark one after another; the choices only appear once it has finished speaking.
/// The words are data/aegis/events_dark.json, the captions data/lore/shutdown.json. It breathes and dims; it never flashes (lock 25).</summary>
public partial class ShutdownView : CanvasLayer
{
    /// <summary>Letters a second for each drawer. The last one hunts for every key.</summary>
    public static readonly float[] Pace = { 70f, 66f, 95f, 52f, 46f, 26f, 20f, 7f };
    const float OursPace = 90f; // what the crew do about it is told at the ordinary speed
    const int Wide = 760;

    public TankScene Tank;
    UiRoot _root;
    Label _where, _title, _body, _hint;
    TextureRect _core;
    VBoxContainer _voices, _options;
    Control _lamps;
    GameEvent _shown;
    float _typed, _age;
    int _ticked;

    public bool Open => _root is { Visible: true };
    public bool Typing => _shown != null && _typed < _body.Text.Length;
    /// <summary>What can be read now (for the tests).</summary>
    public string Reading => _body.Text;
    public int Keys => _options.GetChildCount();

    public override void _Ready()
    {
        Layer = 22;
        _root = new UiRoot { Visible = false };
        AddChild(_root);
        _root.MouseFilter = Control.MouseFilterEnum.Stop;
        _root.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) Finish(); };
        _root.AddChild(UiKit.FullRect(new ColorRect { Color = new Color("050505"), MouseFilter = Control.MouseFilterEnum.Ignore }));

        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        row.SetAnchorsPreset(Control.LayoutPreset.Center);
        row.OffsetLeft = -640; row.OffsetRight = 640; row.OffsetTop = -330; row.OffsetBottom = 330;
        row.GrowVertical = row.GrowHorizontal = Control.GrowDirection.Both;
        row.AddThemeConstantOverride("separation", 32);
        _root.AddChild(row);

        var left = Column(14);
        _core = new TextureRect { Texture = Art.Tex("rig/core"), CustomMinimumSize = new Vector2(480, 288), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, TextureFilter = CanvasItem.TextureFilterEnum.Nearest, MouseFilter = Control.MouseFilterEnum.Ignore };
        left.AddChild(_core);
        _lamps = new Control { CustomMinimumSize = new Vector2(480, 210), MouseFilter = Control.MouseFilterEnum.Ignore };
        _lamps.Draw += DrawLamps;
        left.AddChild(_lamps);
        row.AddChild(left);

        var right = Column(12);
        right.AddChild(_where = UiKit.Label("", 12, UiKit.PhosphorDim));
        right.AddChild(_title = UiKit.Title("", 22, UiKit.Amber));
        _body = UiKit.Label("", 16);
        _body.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _body.VisibleCharactersBehavior = TextServer.VisibleCharactersBehavior.CharsAfterShaping; // words do not jump to the next line as they are typed
        _body.CustomMinimumSize = new Vector2(Wide, 190);
        right.AddChild(_body);
        right.AddChild(_voices = Column(4));
        right.AddChild(_options = Column(6));
        right.AddChild(_hint = UiKit.Label("", 12, UiKit.PhosphorDim));
        row.AddChild(right);
    }

    static VBoxContainer Column(int gap)
    {
        var v = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        v.AddThemeConstantOverride("separation", gap);
        return v;
    }

    /// <summary>One key ends the sentence; only the next one can choose. Nobody pulls a drawer by hurrying.</summary>
    public void Finish() { if (Typing) _typed = _body.Text.Length; }

    public override void _Process(double delta)
    {
        var ev = Tank.Cycle.Phase == DayPhase.Event && !Tank.TripRunning && Tank.Cycle.Current is { Drawer: > 0 } now ? now : null;
        if (_root.Visible && ev == null) Sfx.I?.Loop("printloop", 0f);
        _root.Visible = ev != null;
        if (ev == null) { _shown = null; return; }
        if (ev != _shown) Show(ev);
        _age += (float)delta;
        bool ours = ev.Kind.EndsWith("_after");
        if (Typing)
        {
            _typed = Mathf.Min(_body.Text.Length, _typed + (ours ? OursPace : Pace[ev.Drawer - 1]) * (float)delta);
            if (!Typing) Answers(ev);
        }
        else if (_options.GetChildCount() == 0) Answers(ev);
        int at = (int)_typed;
        _body.VisibleCharacters = Typing ? at : -1;
        // the printer runs evenly at first; at the end each letter is a separate knock. Drawer six speaks out loud, and prints nothing.
        bool prints = !ours && Typing && ev.Drawer != 6;
        Sfx.I?.Loop("printloop", prints && ev.Drawer < 8 ? 0.30f - 0.02f * ev.Drawer : 0f, 1f - 0.05f * ev.Drawer);
        if (prints && ev.Drawer == 8 && at > _ticked && at <= _body.Text.Length && !char.IsWhiteSpace(_body.Text[at - 1])) Tank.Sfx?.Play("print", -14f, 0.7f);
        _ticked = at;
        // the lens: a slow breath that sinks as the drawers come out
        float life = Tank.Sim.Dark ? 0f : 1f - Tank.Sim.Shutdown.Pulled / (Shutdown.Drawers + 1f);
        float breath = 0.5f + 0.5f * Mathf.Sin(_age * Mathf.Tau / Mathf.Lerp(9f, 4.8f, life));
        _core.Modulate = new Color(1f, 1f, 1f).Darkened(0.72f - 0.62f * life + 0.10f * breath * life);
        _lamps.QueueRedraw();
    }

    void Show(GameEvent ev)
    {
        _shown = ev; _typed = _ticked = 0;
        bool ours = ev.Kind.EndsWith("_after");
        _where.Text = $"{Tank.Sim.DayLabel}  //  {Shutdown.Line("view_title")}  //  {Shutdown.Line("view_drawer").Replace("%N%", ev.Drawer.ToString())}";
        _title.Text = ev.Title.ToUpperInvariant();
        _body.Text = ev.Body;
        _body.VisibleCharacters = 0;
        _body.AddThemeColorOverride("font_color", ours ? CrtSkin.Amber3 : UiKit.Phosphor.Darkened(0.05f * (ev.Drawer - 1)));
        _hint.Text = Shutdown.Line("view_hint");
        foreach (var c in _options.GetChildren().Concat(_voices.GetChildren()).ToList()) { c.GetParent().RemoveChild(c); c.QueueFree(); }
        if (ours) Tank.Sfx?.Play(Tank.Sim.Shutdown.Pulled > 0 ? "thud" : "click", -8f, 0.8f);
    }

    /// <summary>It has finished speaking: what the crew say, and what can be done.</summary>
    void Answers(GameEvent ev)
    {
        foreach (var said in ev.Voices) _voices.AddChild(EventModal.VoiceRow(Tank.Sim, said, Wide, "", UiKit.Amber));
        for (int i = 0; i < ev.Options.Count; i++)
        {
            var o = ev.Options[i];
            int n = i;
            var b = UiKit.Button(ev.Options.Count == 1 ? Shutdown.Line("view_continue") : $"{i + 1}. {o.Label}{(o.Hint != "" ? "   -  " + o.Hint : "")}", 14, heavy: true);
            b.Alignment = HorizontalAlignment.Left;
            b.Disabled = !o.Enabled;
            b.CustomMinimumSize = new Vector2(Wide, 36);
            b.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            b.Pressed += () => Tank.Cycle.Choose(n);
            _options.AddChild(b);
        }
    }

    void DrawLamps()
    {
        string[] names = Shutdown.Lines("lamps");
        var sd = Tank.Sim.Shutdown;
        for (int i = 0; i < names.Length; i++)
        {
            var r = new Rect2(i % 4 * 120f + 2f, i / 4 * 100f + 4f, 114f, 90f);
            bool lit = !Tank.Sim.Dark && i >= sd.Pulled;
            _lamps.DrawRect(r, CrtSkin.Steel1);
            _lamps.DrawRect(r, CrtSkin.Ink, false, 3f);
            _lamps.DrawRect(r.Grow(-4f), CrtSkin.Steel2, false, 1f);
            var c = r.Position + new Vector2(57f, 36f);
            _lamps.DrawCircle(c, 17f, CrtSkin.Ink);
            _lamps.DrawCircle(c, 14f, lit ? CrtSkin.Blood2 : CrtSkin.Steel0);
            if (lit) { _lamps.DrawCircle(c, 26f, new Color(CrtSkin.BloodLit, 0.10f)); _lamps.DrawCircle(c + new Vector2(-4, -4), 4f, CrtSkin.BloodLit); }
            float w = CrtSkin.Mono.GetStringSize(names[i], fontSize: 12).X;
            _lamps.DrawString(CrtSkin.Mono, r.Position + new Vector2(57f - w / 2f, 78f), names[i], HorizontalAlignment.Left, -1, 12, lit ? CrtSkin.Steel6 : CrtSkin.Steel3);
        }
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (!Open || _shown == null || e is not InputEventKey { Pressed: true, Echo: false } k) return;
        int n = (int)(k.PhysicalKeycode - Key.Key1);
        bool on = k.PhysicalKeycode is Key.E or Key.Space or Key.Enter or Key.KpEnter;
        if (!on && n is < 0 or > 8) return;
        GetViewport().SetInputAsHandled();
        if (Typing) { Finish(); return; }
        if (on && _shown.Options.Count == 1) n = 0;
        if (n >= 0 && n < _shown.Options.Count) Tank.Cycle.Choose(n);
    }

    public override void _ExitTree() => Sfx.I?.Loop("printloop", 0f);
}
