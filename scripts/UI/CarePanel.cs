using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>Commander's crew sheet (planning, [C]): each person's needs, food and water share, shift, and the day's few
/// shower / rest / med slots.</summary>
public partial class CarePanel : CanvasLayer
{
    public TankScene Tank;
    static readonly Share[] Shares = { Share.None, Share.Reduced, Share.Normal, Share.Extra };
    static readonly string[] ShareText = { "NONE", "LOW", "NORM", "XTRA" };
    static readonly int[] ColW = { 150, 268, 190, 190, 160, 200 };
    UiRoot _root;
    Label _totals, _quota, _slots;
    readonly List<Action> _refresh = new();

    public override void _Ready()
    {
        Layer = 13;
        _root = new UiRoot();
        AddChild(_root);
        var panel = UiKit.Panel(UiKit.Phosphor, 12);
        panel.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        panel.OffsetLeft = -626; panel.OffsetRight = 626; panel.OffsetTop = 90;
        _root.AddSheet(panel);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 4);
        panel.AddChild(v);
        var titleRow = new HBoxContainer();
        titleRow.AddThemeConstantOverride("separation", 16);
        titleRow.AddChild(UiKit.Title("CREW CARE & RATIONS", 17));
        var sub = UiKit.Label("who gets what today. Everyone sees everyone's plate.", 14, UiKit.AmberDim);
        sub.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        titleRow.AddChild(sub);
        v.AddChild(titleRow);
        v.AddChild(UiKit.Chevrons(6f));
        var heads = Row();
        string[] titles = { "CREW", "CONDITION", "FOOD", "WATER", "SHIFT", "SLOTS" };
        for (int i = 0; i < titles.Length; i++) heads.AddChild(Cell(UiKit.Label(titles[i], 12, UiKit.PhosphorDim), ColW[i]));
        _slots = (Label)heads.GetChild(titles.Length - 1);
        v.AddChild(heads);
        var rows = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        rows.AddThemeConstantOverride("separation", 3);
        foreach (var c in Tank.Crew.Where(c => c.IsHuman)) rows.AddChild(CrewRow(c));
        rows.AddChild(GuestRow());
        v.AddChild(rows);

        var all = Row();
        all.AddChild(Cell(UiKit.Label("SET EVERYONE", 12, UiKit.PhosphorDim), ColW[0] + ColW[1] + 6));
        all.AddChild(Cell(Group(ShareText, i => { foreach (var c in Tank.Sim.Living) c.Food = Shares[i]; Tank.Sim.GuestFood = Shares[i]; }, null), ColW[2]));
        all.AddChild(Cell(Group(ShareText, i => { foreach (var c in Tank.Sim.Living) c.Water = Shares[i]; Tank.Sim.GuestWater = Shares[i]; }, null), ColW[3]));
        v.AddChild(all);
        _totals = UiKit.Label("", 15);
        _quota = UiKit.Label("", 14, UiKit.Amber);
        v.AddChild(_totals); v.AddChild(_quota);
        v.AddChild(UiKit.Label("DAY works 0600+1200, NIGHT 1800+0000, DBL all four and is exhausting (it loses the last watch to a SHOWER, REST or MED). Off shift they eat, wash and sleep.", 12, UiKit.PhosphorDim));
        var close = UiKit.Button("[ENTER] DONE, WHO WORKS WHERE >", 16, heavy: true);
        close.CustomMinimumSize = new Vector2(0, 34);
        close.Pressed += () => Tank.CareOpen = false;
        v.AddChild(close);
    }

    static HBoxContainer Row()
    {
        var r = new HBoxContainer();
        r.AddThemeConstantOverride("separation", 6);
        return r;
    }

    static Control Cell(Control inner, float width)
    {
        inner.CustomMinimumSize = new Vector2(width, inner.CustomMinimumSize.Y);
        return inner;
    }

    Control CrewRow(CrewMember c)
    {
        var row = Row();
        var name = UiKit.Label($"{c.Name}\n{c.Role}", 13);
        var cond = UiKit.Label("", 11);
        row.AddChild(Cell(name, ColW[0]));
        row.AddChild(Cell(cond, ColW[1]));
        row.AddChild(Cell(Group(ShareText, i => c.Food = Shares[i], () => (int)c.Food), ColW[2]));
        row.AddChild(Cell(Group(ShareText, i => c.Water = Shares[i], () => (int)c.Water), ColW[3]));
        row.AddChild(Cell(Group(new[] { "DAY", "NIGHT", "DBL" }, i => c.Shift = (ShiftKind)i, () => (int)c.Shift), ColW[4]));
        var care = Row();
        foreach (var kind in new[] { CareKind.Shower, CareKind.Rest, CareKind.Med })
        {
            var b = UiKit.Button(kind.ToString().ToUpper(), 12);
            b.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            b.Pressed += () => { if (Tank.Planning) Tank.Sim.SetCare(kind, c); };
            care.AddChild(b);
            _refresh.Add(() =>
            {
                bool on = Tank.Sim.Care.Has(kind, c);
                UiKit.Lit(b, on);
                b.Disabled = !on && Tank.Sim.Care.Left(kind) == 0;
            });
        }
        row.AddChild(Cell(care, ColW[5]));
        _refresh.Add(() =>
        {
            row.Modulate = c.IsDead ? new Color(1, 1, 1, 0.3f) : Colors.White;
            cond.Text = c.IsDead ? "DEAD"
                : $"HUNGER {c.Hunger:0}  THIRST {c.Thirst:0}  TIRED {c.Fatigue:0}  CLEAN {c.Hygiene:0}\nSTRESS {c.Stress:0}  HP {c.Health:0}  " +
                  (c.IsCommander ? "(you)" : $"TRUST {c.Trust:0}  RESENT {c.Resentment:0}" + (Tank.Sim.RivalOf(c) is { } foe ? "  VS " + TankSim.Last(foe).ToUpper() : ""));
            bool bad = c.Hunger > 60 || c.Thirst > 60 || c.Fatigue > 75 || c.Hygiene < 25 || c.Health < 40 || c.Resentment > 60;
            cond.AddThemeColorOverride("font_color", bad ? UiKit.Alarm : UiKit.Phosphor);
        });
        return row;
    }

    /// <summary>Whoever came off the Small Mercy, on one line: who they are, how they are bearing up, and what they get.</summary>
    Control GuestRow()
    {
        var row = Row();
        var name = UiKit.Label("", 13, UiKit.Amber);
        var how = UiKit.Label("", 11);
        how.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        row.AddChild(Cell(name, ColW[0]));
        row.AddChild(Cell(how, ColW[1]));
        row.AddChild(Cell(Group(ShareText, i => Tank.Sim.GuestFood = Shares[i], () => (int)Tank.Sim.GuestFood), ColW[2]));
        row.AddChild(Cell(Group(ShareText, i => Tank.Sim.GuestWater = Shares[i], () => (int)Tank.Sim.GuestWater), ColW[3]));
        row.AddChild(UiKit.Label("They work at night, if they have\nthe heart to. Fed and visited, they do.", 11, UiKit.PhosphorDim));
        _refresh.Add(() =>
        {
            var here = Tank.Sim.Passengers.ToList();
            if (!(row.Visible = here.Count > 0)) return;
            name.Text = $"SMALL MERCY\n{here.Count} ABOARD";
            how.Text = string.Join("  ", here.Select(id => $"{Mercy.MercyBook.Short(id)} {Tank.Sim.SpiritWord(id)}"));
            how.AddThemeColorOverride("font_color", here.Any(id => Tank.Sim.SpiritOf(id) < TankSim.TooLow) ? UiKit.Alarm : UiKit.Phosphor);
        });
        return row;
    }

    HBoxContainer Group(string[] labels, Action<int> pick, Func<int> current)
    {
        var row = Row();
        row.AddThemeConstantOverride("separation", 2);
        for (int i = 0; i < labels.Length; i++)
        {
            int idx = i;
            var b = UiKit.Button(labels[i], 11);
            b.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            b.Pressed += () => { if (Tank.Planning) pick(idx); };
            row.AddChild(b);
            if (current != null) _refresh.Add(() => UiKit.Lit(b, current() == idx));
        }
        return row;
    }

    public override void _Process(double delta)
    {
        bool show = Tank.Planning && Tank.CareOpen;
        _root.Visible = show;
        if (!show) return;
        foreach (var r in _refresh) r();
        var s = Tank.Sim;
        _slots.Text = $"LEFT TODAY: {s.Care.Left(CareKind.Shower)} SHOWER  {s.Care.Left(CareKind.Rest)} REST  {s.Care.Left(CareKind.Med)} MED";
        bool shortage = s.FoodIssue > s.Rations || s.WaterIssue > s.Water;
        _totals.Text = $"TODAY'S ISSUE:  FOOD {s.FoodIssue:0.#} of {s.Rations:0.#} in store     WATER {s.WaterIssue:0.#} of {s.Water:0.#} in store" +
                       (shortage ? "     NOT ENOUGH: every share will be cut" : "");
        _totals.AddThemeColorOverride("font_color", shortage ? UiKit.Alarm : UiKit.Phosphor);
        _quota.Text = s.QuotaDays <= 0 ? "" :
            $"A.E.G.I.S. QUOTA: food {s.FoodQuota:0.##} max, {s.QuotaDays} day(s) left.  " + (s.OverQuota ? "OVER QUOTA: -8 compliance at audit." : "Within quota.");
    }
}
