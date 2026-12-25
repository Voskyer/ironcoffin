using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Audio;
using IronCoffin.Core;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>The hacked log ([H], or the terminal once its service drum has been opened): the survey plate of the way down with the hull's own
/// depth marked on it, the reels within reach, and whatever has been pulled off them. Everything it says is data/lore/hacklog.json.</summary>
public partial class HackLogPanel : CanvasLayer
{
    const int Wide = 700;
    /// <summary>Where the nine circles lie on the plate, top to bottom, in its own pixels (measured on the picture).</summary>
    public static readonly float[] Levels = { 62f, 126f, 173f, 220f, 268f, 316f, 360f, 405f, 485f };
    public TankScene Tank;
    UiRoot _root;
    Label _state, _text;
    Control _mark;
    readonly List<(Reel reel, Button key)> _keys = new();
    Reel _shown;

    /// <summary>What the sheet says now, and the keys' captions (for the tests).</summary>
    public string Shown => _text.Text;
    public string Keys => string.Join("|", _keys.Select(k => k.key.Text));

    public override void _Ready()
    {
        Layer = 13;
        _root = new UiRoot { Visible = false };
        AddChild(_root);
        var panel = UiKit.Panel(UiKit.Phosphor, 10);
        panel.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        panel.OffsetLeft = -520; panel.OffsetRight = 520; panel.OffsetTop = 90;
        _root.AddSheet(panel);
        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 14);
        panel.AddChild(row);

        var plate = new TextureRect { Texture = Art.Tex("log/shaft"), StretchMode = TextureRect.StretchModeEnum.Keep, CustomMinimumSize = new Vector2(256, 544), MouseFilter = Control.MouseFilterEnum.Ignore };
        _mark = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        _mark.Draw += DrawMark;
        plate.AddChild(UiKit.FullRect(_mark));
        row.AddChild(plate);

        var v = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        v.AddThemeConstantOverride("separation", 4);
        row.AddChild(v);
        var head = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        head.AddThemeConstantOverride("separation", 12);
        head.AddChild(new TextureRect { Texture = Art.Tex("log/drum"), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspect, CustomMinimumSize = new Vector2(168, 96), MouseFilter = Control.MouseFilterEnum.Ignore });
        var names = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        names.AddChild(UiKit.Title(HackLog.Line("title"), 16));
        _state = UiKit.Label("", 12, UiKit.Amber);
        _state.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _state.CustomMinimumSize = new Vector2(Wide - 180, 0);
        names.AddChild(_state);
        head.AddChild(names);
        v.AddChild(head);
        v.AddChild(UiKit.Chevrons(6f));
        // two columns, so that every reel and the longest text fit under the crew strip without a scroll bar
        var grid = new GridContainer { Columns = 2, MouseFilter = Control.MouseFilterEnum.Ignore };
        grid.AddThemeConstantOverride("h_separation", 6);
        grid.AddThemeConstantOverride("v_separation", 3);
        v.AddChild(grid);
        foreach (var reel in HackLog.Reels)
        {
            var key = UiKit.Button("", 12);
            key.Alignment = HorizontalAlignment.Left;
            key.CustomMinimumSize = new Vector2((Wide - 6) / 2, 22);
            key.ClipText = true;
            key.Pressed += () => Press(reel);
            grid.AddChild(key);
            _keys.Add((reel, key));
        }
        v.AddChild(new HSeparator());
        _text = UiKit.Label("", 12);
        _text.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _text.CustomMinimumSize = new Vector2(Wide, 210);
        v.AddChild(_text);
        var close = UiKit.Button("[ENTER] SHUT THE CASING, BACK TO THE DECK", 14, heavy: true);
        close.CustomMinimumSize = new Vector2(0, 32);
        close.Pressed += () => Tank.LogOpen = false;
        v.AddChild(close);
    }

    /// <summary>A reel that has been read is shown again; one within reach is pulled, which is a choice and has its price.</summary>
    public void Press(Reel reel)
    {
        var s = Tank.Sim;
        if (!HackLog.Pulled(s, reel) && !HackLog.Pull(s, reel)) { _shown = null; _text.Text = HackLog.WhyNot(s, reel); Sfx.I?.Play("denied"); return; }
        _shown = reel;
        Sfx.I?.Play("print", -8f);
    }

    void DrawMark()
    {
        int layer = Mathf.Clamp(Tank.Sim.March.Layer, 1, Levels.Length);
        float y = Levels[layer - 1], pulse = 0.55f + 0.45f * Mathf.Sin(Tank.Anim * 3f);
        _mark.DrawLine(new Vector2(6, y), new Vector2(250, y), new Color(UiKit.Amber, 0.35f + 0.3f * pulse), 1f);
        _mark.DrawColoredPolygon(new[] { new Vector2(2, y - 6), new Vector2(14, y), new Vector2(2, y + 6) }, new Color(UiKit.Amber, pulse));
        // one short bar for each reel, beside the circle it came from: lit once it has been read
        foreach (var level in HackLog.Reels.GroupBy(r => r.Depth))
            foreach (var (reel, i) in level.Select((r, i) => (r, i)))
                _mark.DrawRect(new Rect2(238, Levels[Mathf.Clamp(level.Key, 1, Levels.Length) - 1] + 4 + i * 5, 10, 3), HackLog.Pulled(Tank.Sim, reel) ? UiKit.Phosphor : new Color(UiKit.Phosphor, 0.22f));
    }

    public override void _Process(double delta)
    {
        bool show = Tank.LogOpen && Tank.AtInstruments && HackLog.Known(Tank.Sim);
        _root.Visible = show;
        if (!show) return;
        var s = Tank.Sim;
        _mark.QueueRedraw();
        _state.Text = $"{(HackLog.Spliced(s) ? HackLog.Line("live") : HackLog.Line("sealed"))}\n{s.March.Depth}   REELS READ {HackLog.Read(s)} OF {HackLog.Reels.Count}";
        foreach (var (reel, key) in _keys)
        {
            bool read = HackLog.Pulled(s, reel), reach = HackLog.InReach(s, reel);
            key.Text = read ? $" READ  {reel.Label}" : reach && HackLog.Spliced(s) ? $" PULL  {reel.Label}" : $" ----  CIRCLE {March.Roman(reel.Depth)}: {(reach ? HackLog.Line("sealed_short") : HackLog.Line("out_of_reach"))}";
            key.Disabled = !read && !(reach && HackLog.Spliced(s));
            UiKit.Lit(key, _shown == reel);
        }
        if (_shown != null) _text.Text = $"{_shown.Text}{(Tank.Sim.Dark ? "" : "\n\nA.E.G.I.S. SAYS: " + _shown.Claim)}\n\n{_shown.Note}";
        else if (_text.Text == "") _text.Text = HackLog.Line("hint");
    }
}
