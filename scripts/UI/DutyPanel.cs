using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>The Duty Board (planning, [Z]): one column per zone, one card per person. Click a person, click a column: posted. SWAP trades two
/// people in one click. What they do in the zone is their business; the emergency row at the bottom is the only way to name a station.</summary>
public partial class DutyPanel : CanvasLayer
{
    const int Inner = 1146, Column = 282;
    static readonly Zone[] Zones = { Zone.Command, Zone.Habitat, Zone.Engineering, Zone.OffDuty };
    static readonly string[] Work =
    {
        "Radar, scope, two cannons, mortar, bolters, magazine, radio", "Kitchen, medbay, keeping the place fit to live in",
        "Core and coolant when hot, torpedoes, suits, or rounds", "Bunks, food, a wash, the corner with the tapes",
    };
    public TankScene Tank;
    UiRoot _root;
    readonly VBoxContainer[] _lists = new VBoxContainer[4];
    readonly Button[] _posts = new Button[4];
    readonly Dictionary<string, Button> _orders = new();
    readonly List<Action> _refresh = new();
    Label _held, _notes;
    Button _cancel;
    string _dealt = "";

    public override void _Ready()
    {
        Layer = 13;
        _root = new UiRoot { Visible = false };
        AddChild(_root);
        var panel = UiKit.Panel(UiKit.Phosphor, 10);
        panel.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        panel.OffsetLeft = -590; panel.OffsetRight = 590; panel.OffsetTop = 100;
        _root.AddSheet(panel);
        var v = Stack(6);
        panel.AddChild(v);
        var head = Row(16);
        head.AddChild(UiKit.Title("DUTY BOARD", 17));
        _held = UiKit.Label("", 14, UiKit.AmberDim);
        _held.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        head.AddChild(_held);
        v.AddChild(head);
        v.AddChild(UiKit.Chevrons(6f));

        var columns = Row(6);
        for (int i = 0; i < Zones.Length; i++) columns.AddChild(ZoneColumn(i));
        v.AddChild(columns);

        _notes = UiKit.Label("", 13, UiKit.Amber);
        _notes.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _notes.CustomMinimumSize = new Vector2(Inner, 0);
        v.AddChild(_notes);
        v.AddChild(EmergencyRow());

        var close = UiKit.Button("[ENTER] DONE, BACK TO THE DECK", 15, heavy: true);
        close.CustomMinimumSize = new Vector2(0, 34);
        close.Pressed += () => Tank.DutyOpen = false;
        v.AddChild(close);
    }

    Control ZoneColumn(int i)
    {
        var frame = UiKit.Card(CrtSkin.Crt1, 4);
        frame.CustomMinimumSize = new Vector2(Column, 0);
        frame.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        frame.GuiInput += e => { if (Clicked(e)) Post(Zones[i]); };
        var v = Stack(3);
        _posts[i] = UiKit.Button("", 13, heavy: true);
        _posts[i].Pressed += () => Post(Zones[i]);
        v.AddChild(_posts[i]);
        var work = UiKit.Label(Work[i], 10, UiKit.PhosphorDim);
        work.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        work.CustomMinimumSize = new Vector2(Column - 16, 26);
        v.AddChild(work);
        _lists[i] = Stack(3);
        _lists[i].CustomMinimumSize = new Vector2(0, 236);
        v.AddChild(_lists[i]);
        frame.AddChild(v);
        return frame;
    }

    /// <summary>Emergency orders: one person, one station, today only. The forbidden hatch is here and nowhere else.</summary>
    Control EmergencyRow()
    {
        var v = Stack(3);
        v.AddChild(UiKit.Label("EMERGENCY ORDER (optional): pick a person, then the one station they must hold all day. Lapses at lights out.", 11, UiKit.PhosphorDim));
        var row = Row(3);
        foreach (string id in new[] { "radar", "scope", "cannon", "cannon2", "magazine", "mortar", "mgport", "mgstar", "radio", "terminal", "wartable" }) row.AddChild(OrderKey(id));
        v.AddChild(row);
        row = Row(3);
        foreach (string id in new[] { "replicator", "medbay", "reactor", "coolant", "torpedo", "mgbelly", "cbrn", "simulator", "hullhatch" }) row.AddChild(OrderKey(id));
        _cancel = UiKit.Button("CANCEL ORDER", 11);
        _cancel.Pressed += () => Tank.StandDown(Tank.Selected);
        row.AddChild(_cancel);
        v.AddChild(row);
        return v;
    }

    Button OrderKey(string id)
    {
        var b = _orders[id] = UiKit.Button(Short(id), 11);
        b.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        b.TooltipText = $"{Tank.StationById(id).Name}: {Tank.StationById(id).Effect}";
        b.Pressed += () =>
        {
            if (Tank.Selected == null) Tank.Hint = "Pick a person first.";
            else Tank.Assign(Tank.Selected, Tank.StationById(id));
        };
        return b;
    }

    static string Short(string id) => id switch
    {
        "wartable" => "WAR TABLE", "replicator" => "KITCHEN", "reactor" => "CORE", "mgport" => "PORT BOLTER", "mgstar" => "STBD BOLTER", "mgbelly" => "BELLY GUN", "torpedo" => "TORPEDOES", "cbrn" => "SUIT RACK", "hullhatch" => "HULL HATCH !", _ => id.ToUpper(),
    };

    void Post(Zone zone)
    {
        if (Tank.Selected == null) Tank.Hint = "Pick a person first, then a zone.";
        else Tank.SetZone(Tank.Selected, zone);
    }

    /// <summary>Somebody came aboard, went out, or changed zone: deal the cards again.</summary>
    public void Muster() => _dealt = "";

    void Deal()
    {
        _refresh.Clear();
        foreach (var old in _lists.SelectMany(l => l.GetChildren())) { old.GetParent().RemoveChild(old); old.QueueFree(); }
        foreach (var c in Tank.Crew.Where(c => Tank.Shown(c) && !c.IsDead)) _lists[Array.IndexOf(Zones, c.Zone)].AddChild(PersonCard(c));
    }

    Control PersonCard(CrewMember c)
    {
        var card = UiKit.Card(CrtSkin.Crt1, 2);
        card.GuiInput += e => { if (Clicked(e)) { Tank.Select(Tank.Selected == c ? null : c); card.AcceptEvent(); } };
        var row = Row(5);
        row.AddChild(new MoodPortrait(Tank.Sim, c, 32));
        var text = UiKit.Label("", 11);
        text.ClipText = true;
        text.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        row.AddChild(text);
        var shift = UiKit.Button("", 10);
        shift.CustomMinimumSize = new Vector2(46, 0);
        shift.TooltipText = "Shift: DAY, NIGHT or DOUBLE";
        shift.Pressed += () => { if (Tank.Planning) { c.Shift = (ShiftKind)(((int)c.Shift + 1) % 3); Tank.Replan(); } };
        shift.Visible = c.IsHuman;
        var swap = UiKit.Button("SWAP", 10);
        swap.Pressed += () => { if (Tank.SwapZones(Tank.Selected, c)) Tank.Select(null); };
        row.AddChild(shift);
        row.AddChild(swap);
        card.AddChild(row);
        _refresh.Add(() =>
        {
            bool held = Tank.Selected == c;
            string doing = c.Forced != null ? "ORDER: " + Short(c.Forced) : c.IsSteward ? Tank.Sim.Readout(c)
                : c.CalledOut ? "CALLED OUT" : c.Post != null ? Short(c.AssignedStation) : c.Zone == Zone.OffDuty || !Tank.Sim.OnShift(c, 0) ? "RESTING" : "ON ROUNDS";
            text.Text = $"{c.Name.ToUpper()}\n{(c.IsSteward ? doing : $"{doing}  TIRED {c.Fatigue:0}")}";
            text.AddThemeColorOverride("font_color", held || c.Forced != null ? UiKit.Amber : c.Resentment >= AutoDuty.RefuseAt || c.Fatigue > 75f ? UiKit.Alarm : UiKit.Phosphor);
            card.AddThemeStyleboxOverride("panel", held ? CrtSkin.Card(UiKit.Amber, 2, new Color(0.13f, 0.10f, 0.03f, 0.97f)) : CrtSkin.Card(CrtSkin.Crt1, 2));
            shift.Text = c.Shift switch { ShiftKind.Day => "DAY", ShiftKind.Night => "NIGHT", _ => "DBL" };
            swap.Visible = Tank.Selected is { } other && other != c && other.Zone != c.Zone;
        });
        return card;
    }

    static bool Clicked(InputEvent e) => e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left };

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

    public override void _Process(double delta)
    {
        bool show = Tank.Planning && Tank.DutyOpen;
        _root.Visible = show;
        if (!show) return;
        string deal = string.Join(",", Tank.Crew.Select(c => $"{c.Id}{(int)c.Zone}{c.IsDead}{Tank.Shown(c)}"));
        if (deal != _dealt) { _dealt = deal; Deal(); }
        foreach (var r in _refresh) r();
        var who = Tank.Selected;
        _held.Text = who == null ? "Click a person, then a zone. They find their own work." : $"{who.Name.ToUpper()}: click a zone, or SWAP with somebody.";
        for (int i = 0; i < Zones.Length; i++)
        {
            int n = Tank.Crew.Count(c => Tank.Shown(c) && !c.IsDead && c.Zone == Zones[i]);
            _posts[i].Text = $"{(i < 3 ? $"DECK {i + 1}  " : "")}{Zones[i].Label()} ({n})";
            UiKit.Lit(_posts[i], who != null && who.Zone == Zones[i]);
        }
        foreach (var (id, b) in _orders) UiKit.Lit(b, who?.Forced == id, id == "hullhatch" ? UiKit.Alarm : null);
        _cancel.Disabled = who?.Forced == null;
        var notes = AutoDuty.Notes(Tank.Sim);
        _notes.Text = notes.Count == 0 ? "Every zone has somebody in it." : string.Join("   ", notes.Take(3));
        _notes.AddThemeColorOverride("font_color", notes.Count == 0 ? UiKit.PhosphorDim : UiKit.Amber);
    }
}
