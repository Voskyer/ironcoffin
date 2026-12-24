using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Audio;
using IronCoffin.Core;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>The hull's drawing ([B], or PLAN on the left panel): one deck at a time in green line, with a numbered mark at every place the drawing
/// names. A place nobody has checked is shown exactly as A.E.G.I.S. filed it, under static; one put right by hand is amber.
/// Levels that are only on the drawing have nothing but static. Words and rules: FloorLog, data/lore/*.json.</summary>
public partial class FloorLogPanel : CanvasLayer
{
    const int Wide = 470;
    const float K = 0.5f;
    static readonly Vector2 Sheet = new(560, 440);
    public TankScene Tank;
    UiRoot _root;
    Label _berths, _text;
    Control _view;
    VBoxContainer _list;
    readonly List<(int level, Button key)> _tabs = new();
    readonly List<(PlanEntry entry, Button key)> _rows = new();
    int _level = -1;
    PlanEntry _shown;

    /// <summary>What the sheet says now, and the lines of the level on show (for the tests).</summary>
    public string Shown => _text.Text;
    public string Rows => string.Join("|", _rows.Select(r => r.key.Text));

    public override void _Ready()
    {
        Layer = 13;
        _root = new UiRoot { Visible = false };
        AddChild(_root);
        var panel = UiKit.Panel(UiKit.Phosphor, 10);
        panel.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        panel.OffsetLeft = -530; panel.OffsetRight = 530; panel.OffsetTop = 90;
        _root.AddSheet(panel);
        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 12);
        panel.AddChild(row);

        var left = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        var tabs = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        tabs.AddThemeConstantOverride("separation", 5);
        foreach (int level in FloorLog.Levels)
        {
            var key = UiKit.Button($"DECK {level}", 13);
            key.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            key.Pressed += () => Turn(level);
            tabs.AddChild(key);
            _tabs.Add((level, key));
        }
        left.AddChild(tabs);
        _view = new Control { CustomMinimumSize = Sheet, ClipContents = true, MouseFilter = Control.MouseFilterEnum.Ignore };
        _view.Draw += DrawSheet;
        left.AddChild(_view);
        row.AddChild(left);

        var v = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        v.AddThemeConstantOverride("separation", 4);
        row.AddChild(v);
        v.AddChild(UiKit.Title(FloorLog.Line("title"), 15));
        v.AddChild(UiKit.Label(FloorLog.Line("source"), 12, UiKit.PhosphorDim));
        _berths = UiKit.Label("", 12, UiKit.Amber);
        _berths.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _berths.CustomMinimumSize = new Vector2(Wide, 32);
        v.AddChild(_berths);
        v.AddChild(UiKit.Chevrons(6f));
        _list = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _list.AddThemeConstantOverride("separation", 3);
        v.AddChild(_list);
        v.AddChild(new HSeparator());
        _text = UiKit.Label("", 13);
        _text.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _text.CustomMinimumSize = new Vector2(Wide, 170);
        _text.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        v.AddChild(_text);
        var close = UiKit.Button("[ENTER] ROLL IT UP, BACK TO THE DECK", 14, heavy: true);
        close.CustomMinimumSize = new Vector2(0, 32);
        close.Pressed += () => Tank.PlanOpen = false;
        v.AddChild(close);
    }

    /// <summary>Show one level of the drawing.</summary>
    public void Turn(int level)
    {
        if (_level != level) Sfx.I?.Play("toggle", -10f);
        _level = level;
        _shown = null;
        foreach (var (_, key) in _rows) key.QueueFree();
        _rows.Clear();
        foreach (var e in FloorLog.On(level))
        {
            var key = UiKit.Button("", 13);
            key.Alignment = HorizontalAlignment.Left;
            key.CustomMinimumSize = new Vector2(Wide, 24);
            int n = _rows.Count;
            key.Pressed += () => Press(n);
            _list.AddChild(key);
            _rows.Add((e, key));
        }
    }

    /// <summary>Read one line of the level on show.</summary>
    public void Press(int n)
    {
        _shown = _rows[n].entry;
        Sfx.I?.Play("print", -10f);
    }

    public override void _Process(double delta)
    {
        bool show = Tank.PlanOpen && Tank.AtInstruments;
        _root.Visible = show;
        if (!show) return;
        var s = Tank.Sim;
        if (_level < 0) Turn(Rooms.Main(Tank.CurrentDeck) + 1);
        _view.QueueRedraw();
        _berths.Text = FloorLog.BerthLine(s);
        foreach (var (level, key) in _tabs) UiKit.Lit(key, level == _level);
        for (int i = 0; i < _rows.Count; i++)
        {
            var (e, key) = _rows[i];
            var state = FloorLog.State(s, e);
            key.Text = $" {i + 1}  {FloorLog.Caption(s, e)}";
            UiKit.Lit(key, _shown == e, state == PlanState.True ? UiKit.Amber : UiKit.Phosphor);
        }
        _text.Text = _shown != null ? FloorLog.Text(s, _shown) : FloorLog.Line("hint");
    }

    // ---------- the drawing ----------
    static Vector2 Origin => new(Sheet.X / 2f - 8f, 78f);
    static Vector2 P(Vector2 c) => Origin + Iso.ToScreen(c) * K * 1.02f;

    void DrawSheet()
    {
        _view.DrawRect(new Rect2(Vector2.Zero, Sheet), CrtSkin.Glass);
        for (float x = 0; x < Sheet.X; x += 40f) _view.DrawLine(new(x, 0), new(x, Sheet.Y), new Color(UiKit.PhosphorDim, 0.12f), 1f);
        for (float y = 0; y < Sheet.Y; y += 40f) _view.DrawLine(new(0, y), new(Sheet.X, y), new Color(UiKit.PhosphorDim, 0.12f), 1f);
        if (_level < 0) return;
        if (!FloorLog.RealDeck(_level)) { DrawNoDeck(); return; }
        int d = _level - 1;
        var g = TankLayout.Plan[d];
        var ring = HullForm.Outline(d).Select(P).ToArray();
        _view.DrawColoredPolygon(ring, CrtSkin.Glass.Lerp(UiKit.PhosphorDim, 0.12f));
        _view.DrawPolyline(ring.Append(ring[0]).ToArray(), UiKit.PhosphorDim, 2f);
        for (int y = 0; y <= g.Height; y++)
        for (int x = 0; x <= g.Width; x++)
        {
            var c = new Vector2(x - 0.5f, y - 0.5f);
            if (Floor(g, x, y) != Floor(g, x, y - 1)) _view.DrawLine(P(c), P(c + Vector2.Right), UiKit.Phosphor, 1f);
            if (Floor(g, x, y) != Floor(g, x - 1, y)) _view.DrawLine(P(c), P(c + Vector2.Down), UiKit.Phosphor, 1f);
            if (g.At(x, y) == 'L') _view.DrawColoredPolygon(Cell(x, y, 0.5f), new Color(UiKit.Amber, 0.25f));
            else if (g.IsProp(x, y)) _view.DrawColoredPolygon(Cell(x, y, 0.42f), new Color(UiKit.PhosphorDim, 0.45f));
        }
        for (int i = 0; i < _rows.Count; i++) Mark(_rows[i].entry, i + 1);
    }

    static bool Floor(DeckGrid g, int x, int y) => g.At(x, y) is not ('#' or ' ');
    static Vector2[] Cell(float x, float y, float r) => new[] { P(new(x - r, y - r)), P(new(x + r, y - r)), P(new(x + r, y + r)), P(new(x - r, y + r)) };

    void Mark(PlanEntry e, int number)
    {
        var state = FloorLog.State(Tank.Sim, e);
        var at = P(e.At);
        var colour = state == PlanState.True ? UiKit.Amber : UiKit.Phosphor;
        if (state != PlanState.True) Static(new Rect2(at - new Vector2(34, 20), new Vector2(68, 40)), 26, e.Id.GetHashCode(System.StringComparison.Ordinal) ^ 7);
        _view.DrawColoredPolygon(Cell(e.At.X, e.At.Y, 0.62f), new Color(colour, state == PlanState.True ? 0.75f : 0.3f));
        if (_shown == e) _view.DrawArc(at, 21f, 0f, Mathf.Tau, 28, colour, 2f);
        var tag = new Rect2(at + new Vector2(-9, -30), new Vector2(18, 16));
        _view.DrawRect(tag, CrtSkin.Ink);
        _view.DrawRect(tag, colour, false, 1f);
        _view.DrawString(CrtSkin.Mono, tag.Position + new Vector2(0, 12), state == PlanState.Doubted ? "?" : number.ToString(), HorizontalAlignment.Center, 18, 13, colour);
    }

    /// <summary>Dead lines of a bad copy. They crawl slowly: never a flicker (lock 25).</summary>
    void Static(Rect2 box, int lines, int seed)
    {
        var rng = new System.Random(seed + (int)(Tank.Anim * 1.5f));
        for (int i = 0; i < lines; i++)
        {
            var a = box.Position + new Vector2((float)rng.NextDouble() * box.Size.X * 0.8f, (float)rng.NextDouble() * box.Size.Y);
            _view.DrawLine(a, a + new Vector2(4f + (float)rng.NextDouble() * box.Size.X * 0.25f, 0f), new Color(UiKit.PhosphorDim, 0.25f + 0.45f * (float)rng.NextDouble()), 2f);
        }
    }

    /// <summary>A level the hull has not got: static and a torn frame, and a cross through it once the crew know.</summary>
    void DrawNoDeck()
    {
        bool known = _rows.All(r => FloorLog.State(Tank.Sim, r.entry) == PlanState.True);
        var c = Sheet / 2f;
        var ring = new[] { c + new Vector2(0, -120), c + new Vector2(230, 0), c + new Vector2(0, 120), c + new Vector2(-230, 0) };
        for (int i = 0; i < 4; i++) _view.DrawDashedLine(ring[i], ring[(i + 1) % 4], UiKit.PhosphorDim, 2f, 10f);
        if (!known) { Static(new Rect2(c - new Vector2(200, 100), new Vector2(400, 200)), 170, _level); return; }
        _view.DrawLine(ring[0].Lerp(ring[3], 0.5f), ring[2].Lerp(ring[1], 0.5f), UiKit.Amber, 3f);
        _view.DrawLine(ring[0].Lerp(ring[1], 0.5f), ring[2].Lerp(ring[3], 0.5f), UiKit.Amber, 3f);
    }
}
