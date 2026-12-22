using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>U-boat style bottom strip: one card per crewmate and Steward. Click a card to select (and jump to their deck);
/// the small keys on it post that person to a zone in one click.
/// Each card's bottom line is a full-width readout of where that person is, so long station names are never cut off.</summary>
public partial class CrewBar : PanelContainer
{
    public const float CardWidth = 200f;
    public TankScene Tank;
    readonly List<(CrewMember c, PanelContainer card, Label where, ProgressBar a, ProgressBar b, Label extra)> _cards = new();
    readonly List<(CrewMember c, Zone zone, Button key)> _keys = new();

    public override void _Ready()
    {
        AddThemeStyleboxOverride("panel", CrtSkin.Frame(UiKit.PhosphorDim, 2));
        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        row.AddThemeConstantOverride("separation", 4);
        AddChild(row);
        foreach (var c in Tank.Crew)
        {
            var card = UiKit.Card(CrtSkin.Crt1, 3);
            var crew = c;
            card.GuiInput += e =>
            {
                if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
                {
                    Tank.Select(crew);
                    if (crew.Deck != Tank.CurrentDeck) Tank.SetDeck(crew.Deck);
                }
            };
            var col = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            col.AddThemeConstantOverride("separation", 2);
            var name = UiKit.Label(c.IsSteward ? c.Name.ToUpper()[8..] : c.Name, 11, c.IsSteward ? UiKit.Amber : UiKit.Phosphor);
            name.ClipText = true;
            col.AddChild(name);
            var h = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            h.AddThemeConstantOverride("separation", 4);
            h.AddChild(UiKit.Portrait(c, 48));
            var v = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            v.AddThemeConstantOverride("separation", 2);
            var a = UiKit.Bar(c.IsSteward ? CrtSkin.Amber2 : CrtSkin.Blood2, 40, 5);
            var b = UiKit.Bar(c.IsSteward ? CrtSkin.Steel4 : CrtSkin.Crt2, 40, 5);
            var extra = UiKit.Label("", 10, UiKit.PhosphorDim);
            extra.ClipText = true;
            extra.CustomMinimumSize = new Vector2(0, 30);
            if (c.IsSteward) extra.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            v.AddChild(a); v.AddChild(b); v.AddChild(extra);
            h.AddChild(v);
            col.AddChild(h);
            var where = UiKit.Label("", 11, UiKit.Amber);
            where.ClipText = true;
            var strip = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
            strip.AddThemeStyleboxOverride("panel", UiKit.Box(CrtSkin.Ink, CrtSkin.Steel1, 1, 2));
            strip.AddChild(where);
            col.AddChild(strip);
            col.AddChild(ZoneKeys(c));
            card.AddChild(col);
            row.AddChild(card);
            _cards.Add((c, card, where, a, b, extra));
        }
    }

    /// <summary>One click per zone: 1 COMMAND, 2 HABITAT, 3 ENGINEERING, and OFF. The bay is a Steward's OFF.</summary>
    Control ZoneKeys(CrewMember c)
    {
        var keys = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        keys.AddThemeConstantOverride("separation", 2);
        foreach (var zone in new[] { Zone.Command, Zone.Habitat, Zone.Engineering, Zone.OffDuty })
        {
            var key = UiKit.SmallKey(zone == Zone.OffDuty ? (c.IsSteward ? "BAY" : "OFF") : $"{zone.Deck() + 1}");
            key.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            key.TooltipText = $"{c.Name}: {zone.Label()}";
            key.Pressed += () => Tank.SetZone(c, zone);
            keys.AddChild(key);
            _keys.Add((c, zone, key));
        }
        if (c.IsSteward) keys.AddChild(BatteryKey(c));
        return keys;
    }

    Button BatteryKey(CrewMember c)
    {
        var swap = UiKit.SmallKey("+B");
        swap.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        swap.TooltipText = "Swap in a fresh battery";
        swap.Pressed += () =>
        {
            if (!Tank.Planning) Tank.Hint = "Maintenance happens during PLANNING.";
            else if (!Tank.Sim.SwapStewardBattery(c)) Tank.Hint = "No spare Steward batteries banked.";
        };
        return swap;
    }

    /// <summary>What someone is doing, in a word or two.</summary>
    string Doing(CrewMember c)
    {
        if (c.IsDead) return "DEAD";
        if (c.Deactivated) return "SWITCHED OFF";
        if (c.Dormant) return "BATTERY FLAT";
        if (c.IsHuman && !Tank.Planning && !c.OnStation && c.Post == null) return c.Activity.Label();
        string post = c.AssignedStation == null ? c.Zone == Zone.OffDuty || c.IsHuman && !Tank.Sim.OnShift(c, Tank.Planning ? 0 : Tank.Sim.Watch) ? "RESTING" : "ON ROUNDS" : Tank.StationById(c.AssignedStation).Name;
        return (c.Forced != null ? "! " : c.CalledOut ? "CALLED: " : c.IsMoving && c.Post != null ? "> " : "") + post;
    }

    public override void _Process(double delta)
    {
        // the strip always holds everybody: the Stewards joining it makes every card narrower
        int shown = Mathf.Max(1, Tank.Crew.Count(Tank.Shown));
        float width = Mathf.Floor(Mathf.Min(CardWidth, (GetParentAreaSize().X - 46f) / shown - 4f));
        foreach (var (c, card, where, a, b, extra) in _cards)
        {
            card.CustomMinimumSize = new Vector2(width, 0);
            card.Visible = Tank.Shown(c);
            where.Text = $"D{c.Deck + 1} {Doing(c)}";
            where.AddThemeColorOverride("font_color", c.Forced != null || c.CalledOut ? UiKit.Alarm : UiKit.Amber);
            if (c.IsSteward)
            {
                a.Value = c.Battery; b.Value = c.Oil;
                extra.Text = c.Battery < 30f ? $"BATTERY {c.Battery:0}" : Tank.Sim.Readout(c); // the unit's own opinion of itself
            }
            else
            {
                a.Value = c.Stress; b.Value = c.Health;
                extra.Text = $"HP{c.Health:0} STR{c.Stress:0}\n{c.Shift.ToString().ToUpper()}";
            }
            bool sel = c == Tank.Selected;
            card.AddThemeStyleboxOverride("panel", sel
                ? CrtSkin.Card(UiKit.Amber, 3, new Color(0.13f, 0.10f, 0.03f, 0.97f))
                : CrtSkin.Card(c.Deck == Tank.CurrentDeck ? CrtSkin.Crt2 : CrtSkin.Crt0, 3));
        }
        foreach (var (c, zone, key) in _keys) UiKit.Lit(key, c.Zone == zone);
    }
}
