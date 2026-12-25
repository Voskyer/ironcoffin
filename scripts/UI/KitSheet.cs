using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Away;
using IronCoffin.Core;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>The sheet at the suit lockers in 3-D (v0.34): who goes down, in which suit, on how much air, with what in their hands, and which machines go with them.
/// It is filled in already, so ENTER alone is a sound answer. Nothing leaves the stores until the lift goes down.</summary>
public partial class KitSheet : CanvasLayer
{
    public TankScene Tank;
    UiRoot _root;
    VBoxContainer _rows;
    Label _head, _about, _cost, _problem;
    Button _go, _auto;
    SiteDef _site;
    string _drawn = "";

    public override void _Ready()
    {
        Layer = 22;
        _root = new UiRoot();
        AddChild(_root);
        _root.MouseFilter = Control.MouseFilterEnum.Stop;
        _root.AddChild(UiKit.FullRect(new ColorRect { Color = new Color(0, 0, 0, 0.6f) }));
        var panel = UiKit.Panel(UiKit.Amber, 16);
        panel.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        panel.OffsetLeft = -470; panel.OffsetRight = 470; panel.OffsetTop = 14;
        panel.GrowHorizontal = Control.GrowDirection.Both;
        _root.AddSheet(panel);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 6);
        panel.AddChild(v);
        v.AddChild(UiKit.Chevrons(8f, CrtSkin.Amber1));
        v.AddChild(UiKit.Title(AwayData.Line("kit_title"), 20, UiKit.Amber));
        v.AddChild(_head = Wrapped(13, UiKit.Phosphor));
        v.AddChild(_rows = new VBoxContainer());
        _rows.AddThemeConstantOverride("separation", 3);
        v.AddChild(_about = Wrapped(12, UiKit.PhosphorDim));
        _about.CustomMinimumSize = new Vector2(900, 34);
        v.AddChild(_cost = Wrapped(13, UiKit.Amber));
        v.AddChild(_problem = Wrapped(13, UiKit.Alarm));
        var keys = new HBoxContainer();
        keys.AddThemeConstantOverride("separation", 12);
        keys.AddChild(_go = UiKit.HardKey("[ENTER]  GO DOWN", UiKit.Amber, 16));
        keys.AddChild(_auto = UiKit.Button("[N]  SEND THEM, AND DO NOT WATCH", 13));
        _go.Pressed += () => Tank.KitGo();
        _auto.Pressed += () => Tank.KitUnwatched();
        v.AddChild(keys);
    }

    static Label Wrapped(int size, Color colour)
    {
        var l = UiKit.Label("", size, colour);
        l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        l.CustomMinimumSize = new Vector2(900, 0);
        return l;
    }

    public override void _Process(double delta)
    {
        _site = Tank.KitFor;
        _root.Visible = _site != null;
        if (_site == null) { _drawn = ""; return; }
        var sheet = Tank.KitList;
        string now = _site.Id + string.Join("|", sheet.Select(l => $"{l.Id}{l.Going}{l.Suit}{l.Tank}{l.Gun}{l.Hand}"));
        var s = Tank.Sim;
        var (ammo, fuel, rifles, batteries) = Kitting.Cost(sheet);
        _cost.Text = $"SIGNED OUT WHEN THE LIFT GOES DOWN:  AMMO {ammo:0.#} of {s.Ammo:0.#}   CUTTING FUEL {fuel:0.#} of {s.Fuel:0.#}   RIFLES {rifles:0} of {s.Rifles:0}   S-CELLS {batteries:0.#} of {s.Batteries:0.#}";
        string problem = Kitting.Problem(s, _site, sheet);
        _problem.Text = problem;
        _go.Disabled = problem != "";
        _auto.Visible = !_site.Story;
        if (now == _drawn) return;
        _drawn = now;
        _head.Text = $"{_site.Name.ToUpper()}. {s.Fill(_site.Brief)}\n\n{AwayData.Line("kit_text")}{(_site.Story ? " " + AwayData.Line("kit_story") : "")}";
        foreach (var child in _rows.GetChildren()) { _rows.RemoveChild(child); child.QueueFree(); }
        foreach (var l in sheet) _rows.AddChild(Row(l));
    }

    Control Row(Loadout l)
    {
        var s = Tank.Sim;
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 6);
        var go = UiKit.Button(l.Going ? "GOES" : "STAYS", 12);
        go.CustomMinimumSize = new Vector2(64, 26);
        UiKit.Lit(go, l.Going, UiKit.Amber);
        go.Pressed += () => l.Going = !l.Going;
        row.AddChild(go);
        if (l.Robot)
        {
            var bot = AwayData.Robot(l.Id);
            var name = UiKit.Label(RobotMemory.Name(s, bot).PadRight(12), 13, l.Going ? UiKit.Phosphor : UiKit.PhosphorDim);
            name.CustomMinimumSize = new Vector2(120, 0);
            row.AddChild(name);
            row.AddChild(UiKit.Label($"{bot.Role.ToUpper()}  HP {bot.Hp}  CARRIES {bot.Carry}  {(bot.Battery > 0 ? $"{bot.Battery:0.#} S-CELL" : "ITS OWN POWER")}", 12, UiKit.PhosphorDim));
            go.MouseEntered += () => _about.Text = s.Fill(bot.Text);
            return row;
        }
        var c = s.Living.First(x => x.Id == l.Id);
        var who = UiKit.Label(c.Surname.ToUpper(), 13, l.Going ? UiKit.Amber : UiKit.PhosphorDim);
        who.CustomMinimumSize = new Vector2(120, 0);
        row.AddChild(who);
        row.AddChild(Cycle(AwayData.Suit(l.Suit).Name, 150, "", AwayData.Suit(l.Suit).Text, () => l.Suit = Next(AwayData.Suits.Select(x => x.Id), l.Suit)));
        row.AddChild(Cycle($"{AwayData.Tank(l.Tank).Name} ({AwayData.Tank(l.Tank).O2})", 160, "", AwayData.Tank(l.Tank).Text, () => l.Tank = Next(AwayData.Tanks.Select(x => x.Id), l.Tank)));
        var gun = AwayData.Gun(l.Gun);
        row.AddChild(Cycle(gun?.Name ?? "NO GUN", 190, l.Gun, gun?.Text ?? "Hands free. Nothing is signed out.", () => l.Gun = Next(AwayData.Guns.Select(x => x.Id).Prepend(""), l.Gun)));
        row.AddChild(Cycle(AwayData.Hand(l.Hand).Name, 170, l.Hand, AwayData.Hand(l.Hand).Text, () => l.Hand = Next(AwayData.Melee.Select(x => x.Id), l.Hand)));
        row.AddChild(UiKit.Label($"HEALTH {c.Health:0}", 11, c.Health < 35f ? UiKit.Alarm : UiKit.PhosphorDim));
        return row;
    }

    Button Cycle(string text, float width, string icon, string about, System.Action next)
    {
        var b = UiKit.Button(text, 12);
        b.CustomMinimumSize = new Vector2(width, 26);
        b.Alignment = HorizontalAlignment.Left;
        if (icon != "" && Art.Exists("away/icons/" + icon)) { b.Icon = Art.Tex("away/icons/" + icon); b.ExpandIcon = true; b.AddThemeConstantOverride("icon_max_width", 22); }
        b.Pressed += () => next();
        b.MouseEntered += () => _about.Text = about;
        return b;
    }

    static string Next(IEnumerable<string> all, string now)
    {
        var list = all.ToList();
        return list[(list.IndexOf(now) + 1) % list.Count];
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (_site == null || e is not InputEventKey { Pressed: true, Echo: false } k) return;
        if (k.PhysicalKeycode is Key.Enter or Key.KpEnter) Tank.KitGo();
        else if (k.PhysicalKeycode == Key.N && !_site.Story) Tank.KitUnwatched();
        GetViewport().SetInputAsHandled();
    }
}
