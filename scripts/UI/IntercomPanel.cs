using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>The voice pipe ([I]): a key to call each deck, a key to go there, who answered and what was said lately. Also the small card
/// that drops from the top of the screen when another deck calls by itself.</summary>
public partial class IntercomPanel : CanvasLayer
{
    public TankScene Tank;
    UiRoot _root;
    readonly Label[] _who = new Label[3];
    readonly Button[] _call = new Button[3], _go = new Button[3];
    Label _log;
    Exchange _shown;
    PanelContainer _toast;
    HBoxContainer _toastRow, _said;
    Label _toastWords, _words, _reply;
    Exchange _toasted, _drawn;
    Button _answer;

    public override void _Ready()
    {
        Layer = 13;
        _root = new UiRoot();
        AddChild(_root);
        var panel = Sheet = UiKit.Panel(UiKit.Phosphor, 12);
        panel.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        panel.OffsetLeft = -430; panel.OffsetRight = 430; panel.OffsetTop = 100;
        _root.AddSheet(panel);
        var v = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        v.AddThemeConstantOverride("separation", 8);
        panel.AddChild(v);
        v.AddChild(UiKit.Title("INTERCOM", 18));
        v.AddChild(UiKit.Chevrons(6f));
        for (int i = 0; i < 3; i++)
        {
            int deck = i;
            var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            row.AddThemeConstantOverride("separation", 10);
            _call[i] = UiKit.Button($"CALL DECK {i + 1}", 15, heavy: true);
            _call[i].CustomMinimumSize = new Vector2(170, 44);
            _call[i].Pressed += () => { if (Tank.CallDeck(deck) is { } said) _shown = said; };
            _who[i] = UiKit.Label("", 13);
            _who[i].AutowrapMode = TextServer.AutowrapMode.WordSmart;
            _who[i].CustomMinimumSize = new Vector2(500, 0);
            _who[i].SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            _who[i].SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            _go[i] = UiKit.Button("GO THERE", 13);
            _go[i].CustomMinimumSize = new Vector2(110, 44);
            _go[i].Pressed += () => Tank.GoToCaller(deck);
            row.AddChild(_call[i]); row.AddChild(_who[i]); row.AddChild(_go[i]);
            v.AddChild(row);
        }
        v.AddChild(new HSeparator());
        _said = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(0, 100) };
        _said.AddThemeConstantOverride("separation", 14);
        v.AddChild(_said);
        v.AddChild(new HSeparator());
        v.AddChild(UiKit.Label("HEARD LATELY", 12, UiKit.AmberDim));
        _log = UiKit.Label("", 12, UiKit.PhosphorDim);
        _log.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _log.CustomMinimumSize = new Vector2(820, 118);
        v.AddChild(_log);
        var close = UiKit.Button("[ENTER] HANG UP", 15, heavy: true);
        close.CustomMinimumSize = new Vector2(0, 34);
        close.Pressed += () => Tank.ToggleIntercom();
        v.AddChild(close);

        // the card for a call that comes in by itself: above the deck, below the top strip, never over the side panels
        var above = new UiRoot();
        AddChild(above);
        _toast = UiKit.Panel(UiKit.Amber, 8);
        _toast.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        _toast.OffsetLeft = -320; _toast.OffsetRight = 320; _toast.OffsetTop = 104;
        above.AddChild(_toast);
        _toastRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _toastRow.AddThemeConstantOverride("separation", 12);
        _toast.AddChild(_toastRow);
    }

    public PanelContainer Sheet { get; private set; }
    /// <summary>What the panel and the call card are showing (for the tests).</summary>
    public string Said => _words?.Text ?? "";
    public bool ToastUp => _toast.Visible;

    static void Clear(Node box) { foreach (var c in box.GetChildren()) { box.RemoveChild(c); c.QueueFree(); } }

    /// <summary>A face, a name and a line. The words come out in time with the mouth.</summary>
    Label Fill(HBoxContainer box, Exchange e, int size, int width, out VBoxContainer lines)
    {
        Clear(box);
        lines = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        if (e.Who is { } who)
        {
            box.AddChild(new MoodPortrait(Tank.Sim, who, size) { Voice = () => Tank.VoiceOf(who) });
            lines.AddChild(UiKit.Label($"DECK {e.Deck + 1}  //  {who.Name.ToUpper()}", 12, UiKit.Amber));
        }
        var words = UiKit.Label(e.Who == null ? e.Text : $"\"{e.Text}\"", 15, e.Who == null ? UiKit.PhosphorDim : UiKit.Phosphor);
        words.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        words.CustomMinimumSize = new Vector2(width, 0);
        lines.AddChild(words);
        box.AddChild(lines);
        return words;
    }

    bool Talking(Exchange e) => e?.Who != null && Tank.VoiceOf(e.Who) is { On: true };

    public override void _Process(double delta)
    {
        bool can = Tank.Cycle.Phase is DayPhase.Planning or DayPhase.Resolving;
        _root.Visible = can && Tank.IntercomOpen;
        Toast(can && !Tank.IntercomOpen && !Tank.RouteOpen && Tank.FileOn == null ? Tank.Incoming : null);
        if (!_root.Visible) { _shown = null; return; }
        for (int i = 0; i < 3; i++)
        {
            var there = Tank.Intercom.On(i);
            _who[i].Text = $"{TankLayout.DeckNames[i]}\n{(there.Count == 0 ? "nobody there" : string.Join(", ", there.Select(TankSim.Last)))}{(Tank.Intercom.Heard(i) ? "" : "   first call today: they will be glad of it")}";
            UiKit.Lit(_go[i], Rooms.Main(Tank.CurrentDeck) == i);
        }
        var last = _shown ?? Tank.Intercom.Log.LastOrDefault();
        if (last != _drawn)
        {
            _drawn = last;
            if (last == null) { Clear(_said); _said.AddChild(UiKit.Label("Press a key. Somebody will pick up.", 14, UiKit.PhosphorDim)); _words = null; _reply = null; }
            else
            {
                _words = Fill(_said, last, 96, 690, out var lines);
                _reply = UiKit.Label(last.Reply == "" ? "" : $"YOU: \"{last.Reply}\"", 14, UiKit.AmberDim);
                _reply.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                _reply.CustomMinimumSize = new Vector2(690, 0);
                lines.AddChild(_reply);
            }
        }
        if (_words != null && last != null)
        {
            bool talking = Talking(last);
            _words.VisibleCharacters = talking ? Tank.VoiceOf(last.Who).Said + 2 : -1;
            _reply.Visible = !talking;
        }
        _log.Text = string.Join("\n", Tank.Intercom.Log.AsEnumerable().Reverse().Where(e => e != last).Take(5).Select(e => $"DAY {e.Day} DECK {e.Deck + 1}  {(e.Who == null ? "(no answer)" : $"{TankSim.Last(e.Who).ToUpper()}: {Short(e.Text)}")}"));
    }

    static string Short(string s) => s.Length <= 96 ? s : s[..94].TrimEnd() + "..";

    void Toast(Exchange e)
    {
        _toast.Visible = e != null;
        if (e == null) { _toasted = null; return; }
        if (e != _toasted)
        {
            _toasted = e;
            _toastWords = Fill(_toastRow, e, 64, 380, out var lines);
            _toastWords.AddThemeFontSizeOverride("font_size", 13);
            var keys = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            _answer = UiKit.Button("ANSWER [I]", 12);
            _answer.Pressed += () => Tank.ToggleIntercom();
            var go = UiKit.Button($"GO TO DECK {e.Deck + 1}", 12);
            go.Pressed += () => Tank.GoToCaller(e.Deck);
            keys.AddChild(_answer); keys.AddChild(go);
            _toastRow.AddChild(keys);
            _toast.Size = Vector2.Zero;
        }
        _toastWords.VisibleCharacters = Talking(e) ? Tank.VoiceOf(e.Who).Said + 2 : -1;
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (!_root.Visible || e is not InputEventKey { Pressed: true, Echo: false } k || k.PhysicalKeycode is < Key.Key1 or > Key.Key3) return;
        if (Tank.CallDeck((int)(k.PhysicalKeycode - Key.Key1)) is { } said) _shown = said;
        GetViewport().SetInputAsHandled();
    }
}
