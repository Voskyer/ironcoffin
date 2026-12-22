using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>Personnel dossier: click a portrait in the crew strip (or press [F] with somebody selected). A large picture, where they are
/// posted, how they are, who they are, and what the Commander can say to them today. It ends above the crew strip, so the next portrait is one click away.</summary>
public partial class DossierPanel : CanvasLayer
{
    const int TextWidth = 742;
    public TankScene Tank;
    UiRoot _root;
    Label _title, _mood, _why, _facts, _traits, _bio, _reply, _talkHead;
    CenterContainer _picture;
    GridContainer _bars, _talk;
    readonly List<Action> _refresh = new();
    CrewMember _shown;
    string _dealt = "";

    /// <summary>The talk keys now on show, by subject (for the tests).</summary>
    public readonly Dictionary<string, Button> TalkKeys = new();
    public bool Open => _root.Visible;

    public override void _Ready()
    {
        Layer = 16;
        _root = new UiRoot { Visible = false };
        AddChild(_root);
        // clicks beside the file close it; the strip below stays live
        var shade = new ColorRect { Color = new Color(0f, 0f, 0f, 0.55f), MouseFilter = Control.MouseFilterEnum.Stop };
        shade.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        shade.OffsetBottom = -160;
        shade.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true }) Tank.CloseFile(); };
        _root.AddChild(shade);
        var panel = UiKit.Panel(UiKit.Phosphor, 12);
        panel.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        panel.OffsetLeft = -550; panel.OffsetRight = 550; panel.OffsetTop = 92;
        _root.AddSheet(panel);
        var page = Stack(6);
        panel.AddChild(page);

        var head = Row(8);
        _title = UiKit.Title("", 17);
        _title.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _title.ClipText = true;
        head.AddChild(_title);
        head.AddChild(Turn("< PREV", -1));
        head.AddChild(Turn("NEXT >", 1));
        page.AddChild(head);
        page.AddChild(UiKit.Chevrons(6f));

        var body = Row(16);
        page.AddChild(body);
        var left = Stack(8);
        body.AddChild(left);
        _picture = new CenterContainer { CustomMinimumSize = new Vector2(300, 264), MouseFilter = Control.MouseFilterEnum.Ignore };
        left.AddChild(_picture);
        _mood = UiKit.Label("", 15, UiKit.Phosphor);
        _mood.HorizontalAlignment = HorizontalAlignment.Center;
        left.AddChild(_mood);
        _why = Words(12, UiKit.Phosphor, 300);
        _why.HorizontalAlignment = HorizontalAlignment.Center;
        left.AddChild(_why);
        _facts = Words(13, UiKit.Phosphor, 300);
        left.AddChild(_facts);
        _traits = Words(12, UiKit.Amber, 300);
        left.AddChild(_traits);

        var right = Stack(7);
        right.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        body.AddChild(right);
        _bars = new GridContainer { Columns = 2, MouseFilter = Control.MouseFilterEnum.Ignore };
        _bars.AddThemeConstantOverride("h_separation", 24);
        _bars.AddThemeConstantOverride("v_separation", 4);
        right.AddChild(_bars);
        right.AddChild(new HSeparator());
        _bio = Words(13, UiKit.PhosphorDim, TextWidth);
        _bio.CustomMinimumSize = new Vector2(TextWidth, 84);
        right.AddChild(_bio);
        right.AddChild(new HSeparator());
        _talkHead = UiKit.Label("", 12, UiKit.AmberDim);
        right.AddChild(_talkHead);
        var box = UiKit.Card(CrtSkin.Crt1, 8);
        _reply = Words(15, UiKit.Phosphor, TextWidth - 24);
        _reply.CustomMinimumSize = new Vector2(TextWidth - 24, 66);
        _reply.VerticalAlignment = VerticalAlignment.Center;
        box.AddChild(_reply);
        box.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true }) Tank.Voice?.Finish(); }; // in a hurry
        right.AddChild(box);
        _talk = new GridContainer { Columns = 2, MouseFilter = Control.MouseFilterEnum.Ignore };
        _talk.AddThemeConstantOverride("h_separation", 6);
        _talk.AddThemeConstantOverride("v_separation", 5);
        right.AddChild(_talk);

        var close = UiKit.Button("[ENTER] CLOSE THE FILE      [LEFT] [RIGHT] TURN THE PAGE", 14, heavy: true);
        close.CustomMinimumSize = new Vector2(0, 32);
        close.Pressed += () => Tank.CloseFile();
        page.AddChild(close);
    }

    Button Turn(string text, int step)
    {
        var b = UiKit.Button(text, 13);
        b.Pressed += () => Tank.TurnFile(step);
        return b;
    }

    /// <summary>Lay out the page for one person.</summary>
    void Deal(CrewMember c)
    {
        _refresh.Clear();
        TalkKeys.Clear();
        foreach (var old in _picture.GetChildren().Concat(_bars.GetChildren()).Concat(_talk.GetChildren())) { old.GetParent().RemoveChild(old); old.QueueFree(); }
        var picture = new MoodPortrait(Tank.Sim, c, 256) { Voice = () => Tank.VoiceOf(c) }; // every pixel of the 128px painting shown as a clean 2x2
        picture.TextureFilter = CanvasItem.TextureFilterEnum.Nearest;
        _picture.AddChild(picture);
        _title.Text = c.IsSteward ? $"UNIT FILE: {c.Name.ToUpper()[8..]}" : $"PERSONNEL FILE: {c.Name.ToUpper()}";
        _bio.Text = CrewTalk.Bio(c);

        if (c.IsSteward)
        {
            Gauge("BATTERY", CrtSkin.Amber2, () => c.Battery, low: 25f);
            Gauge("OIL", CrtSkin.Steel4, () => c.Oil, low: 25f);
        }
        else
        {
            Gauge("HEALTH", CrtSkin.Crt2, () => c.Health, low: 40f);
            Gauge("STRESS", CrtSkin.Blood2, () => c.Stress, high: 65f);
            Gauge("HUNGER", CrtSkin.Blood2, () => c.Hunger, high: 60f);
            Gauge("TIREDNESS", CrtSkin.Blood2, () => c.Fatigue, high: 75f);
            Gauge("THIRST", CrtSkin.Blood2, () => c.Thirst, high: 60f);
            Gauge("CLEAN", CrtSkin.Crt2, () => c.Hygiene, low: 25f);
            if (!c.IsCommander)
            {
                Gauge("TRUST IN YOU", CrtSkin.Crt2, () => c.Trust, low: 25f);
                Gauge("RESENTMENT", CrtSkin.Blood2, () => c.Resentment, high: 60f);
            }
        }

        int n = 0;
        foreach (var t in CrewTalk.For(Tank.Sim, c).ToList())
        {
            var b = UiKit.Button("", 13);
            b.CustomMinimumSize = new Vector2((TextWidth - 6) / 2f, 32);
            b.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            b.Alignment = HorizontalAlignment.Left;
            b.TooltipText = t.Hint;
            b.Pressed += () => Tank.Talk(t.Id);
            _talk.AddChild(b);
            TalkKeys[t.Id] = b;
            string label = $"{++n}  {t.Label}";
            _refresh.Add(() =>
            {
                bool spent = Tank.Sim.Talks.Spent(Tank.Sim, c, t);
                b.Text = spent ? label + "  (DONE TODAY)" : label;
                b.Disabled = spent || Tank.TalkRefusal(c) != null;
            });
        }
    }

    void Gauge(string name, Color fill, Func<float> value, float low = -1f, float high = 999f)
    {
        var row = Row(8);
        var label = UiKit.Label("", 13);
        label.CustomMinimumSize = new Vector2(140, 0);
        var bar = UiKit.Bar(fill, 200, 10);
        bar.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        row.AddChild(label);
        row.AddChild(bar);
        _bars.AddChild(row);
        _refresh.Add(() =>
        {
            float v = value();
            bar.Value = v;
            label.Text = $"{name,-13}{v,3:0}";
            label.AddThemeColorOverride("font_color", v < low || v > high ? UiKit.Alarm : UiKit.Phosphor);
        });
    }

    public override void _Process(double delta)
    {
        var c = Tank.FileOn;
        _root.Visible = c != null;
        if (c == null) { _shown = null; _dealt = ""; return; }
        string deal = c.Id + string.Join(",", CrewTalk.For(Tank.Sim, c).Select(t => t.Id));
        if (_shown != c || deal != _dealt) { _shown = c; _dealt = deal; Deal(c); }
        foreach (var r in _refresh) r();
        var s = Tank.Sim;
        var tone = MoodPortrait.ToneOf(s, c);
        _mood.Text = MoodSense.Label(s, c);
        _why.Text = MoodSense.Why(s, c);
        _mood.AddThemeColorOverride("font_color", tone);
        _why.AddThemeColorOverride("font_color", tone.Lerp(UiKit.PhosphorDim, 0.35f));
        string shift = c.IsSteward ? "ALL FOUR WATCHES" : c.Shift switch { ShiftKind.Day => "DAY (0600 + 1200)", ShiftKind.Night => "NIGHT (1800 + 0000)", _ => "DOUBLE (ALL FOUR)" };
        _facts.Text = $"HULL   {Lore.Designation}\nROLE   {(c.IsSteward ? StewardData.Of(c.Id)?.Model : c.Role.ToUpper())}\nZONE   {(c.IsSteward && c.Zone == Zone.OffDuty ? "IN ITS BAY" : c.Zone.Label())}\nWATCH  {shift}\nNOW    {Tank.Doing(c)}, {Rooms.Where(c.Deck)}";
        _traits.Text = c.IsSteward ? $"METHOD  {StewardData.Of(c.Id)?.Doctrine}\nPANEL   {s.Readout(c)}"
            : $"TRAIT   {c.Trait}\nFLAW    {CrewTalk.FlawOf(s, c)}\nBELIEF  {c.Belief}" + (s.RivalOf(c) is { } foe ? $"\nAT ODDS WITH {TankSim.Last(foe).ToUpper()}" : "");
        _talkHead.Text = c.IsCommander ? "THE COMMANDER" : "TALK  (each subject once a day; reassurance and a stern order share one turn)";
        if (c.IsSteward) _talkHead.Text = "TALK  (each subject once a day)";
        _reply.Text = Tank.FileReply != "" ? c.IsSteward || c.IsCommander ? Tank.FileReply : $"\"{Tank.FileReply}\"" : Tank.TalkRefusal(c) ?? "...";
        // the words arrive as they are said (one more for the opening quote)
        _reply.VisibleCharacters = Tank.FileReply != "" && Tank.VoiceOf(c) is { On: true } voice ? voice.Said + 1 : -1;
        _reply.AddThemeColorOverride("font_color", Tank.FileReply == "" ? UiKit.PhosphorDim : c.IsSteward ? UiKit.Amber : UiKit.Phosphor);
    }

    static Label Words(int size, Color colour, float width)
    {
        var l = UiKit.Label("", size, colour);
        l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        l.CustomMinimumSize = new Vector2(width, 0);
        return l;
    }

    static HBoxContainer Row(int gap)
    {
        var r = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        r.AddThemeConstantOverride("separation", gap);
        return r;
    }

    static VBoxContainer Stack(int gap)
    {
        var v = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        v.AddThemeConstantOverride("separation", gap);
        return v;
    }
}
