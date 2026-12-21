using System.Collections.Generic;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>U-boat style bottom strip: one card per crewmate and Steward. Click a card to select (and jump to their deck).
/// Each card's bottom line is a full-width readout of where that person is, so long station names are never cut off.</summary>
public partial class CrewBar : PanelContainer
{
    public const float CardWidth = 214f;
    public TankScene Tank;
    readonly List<(CrewMember c, PanelContainer card, Label where, ProgressBar a, ProgressBar b, Label extra)> _cards = new();

    public override void _Ready()
    {
        AddThemeStyleboxOverride("panel", CrtSkin.Frame(UiKit.PhosphorDim, 2));
        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        row.AddThemeConstantOverride("separation", 4);
        AddChild(row);
        foreach (var c in Tank.Crew)
        {
            var card = UiKit.Card(CrtSkin.Crt1, 3);
            card.CustomMinimumSize = new Vector2(Mathf.Min(CardWidth, (1552f - 4f * Tank.Crew.Count) / Tank.Crew.Count), 0);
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
            var h = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            h.AddThemeConstantOverride("separation", 6);
            h.AddChild(UiKit.Portrait(c, 64));
            var v = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            v.AddThemeConstantOverride("separation", 2);
            var name = UiKit.Label(c.Name, 12, c.IsSteward ? UiKit.Amber : UiKit.Phosphor);
            name.ClipText = true;
            var a = UiKit.Bar(c.IsSteward ? CrtSkin.Amber2 : CrtSkin.Blood2, 100, 6);
            var b = UiKit.Bar(c.IsSteward ? CrtSkin.Steel4 : CrtSkin.Crt2, 100, 6);
            var extra = UiKit.Label("", 10, UiKit.PhosphorDim);
            v.AddChild(name); v.AddChild(a); v.AddChild(b); v.AddChild(extra);
            if (c.IsSteward)
            {
                var swap = UiKit.Button("SWAP BATTERY", 10);
                swap.Pressed += () =>
                {
                    if (!Tank.Planning) Tank.Hint = "Maintenance happens during PLANNING.";
                    else if (!Tank.Sim.SwapStewardBattery(crew)) Tank.Hint = "No spare Steward batteries banked.";
                };
                v.AddChild(swap);
            }
            h.AddChild(v);
            col.AddChild(h);
            var where = UiKit.Label("", 11, UiKit.Amber);
            where.ClipText = true;
            var strip = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
            strip.AddThemeStyleboxOverride("panel", UiKit.Box(CrtSkin.Ink, CrtSkin.Steel1, 1, 2));
            strip.AddChild(where);
            col.AddChild(strip);
            card.AddChild(col);
            row.AddChild(card);
            _cards.Add((c, card, where, a, b, extra));
        }
    }

    public override void _Process(double delta)
    {
        foreach (var (c, card, where, a, b, extra) in _cards)
        {
            card.Visible = Tank.Shown(c);
            string station = c.AssignedStation == null ? "IDLE" : Tank.StationById(c.AssignedStation).Name;
            string state = c.IsDead ? "DEAD" : c.Deactivated ? "SWITCHED OFF" : c.Dormant ? "BATTERY FLAT"
                : c.IsHuman && !Tank.Planning && !c.OnStation ? c.Activity.Label()
                : c.IsMoving && c.AssignedStation != null ? "> " + station : station;
            where.Text = $"D{c.Deck + 1}  {state}";
            if (c.IsSteward)
            {
                a.Value = c.Battery; b.Value = c.Oil;
                extra.Text = $"BATT {c.Battery:0}  OIL {c.Oil:0}\n{Tank.Sim.StewardState}";
            }
            else
            {
                a.Value = c.Stress; b.Value = c.Health;
                extra.Text = $"STR {c.Stress:0}  HP {c.Health:0}\nHUN {c.Hunger:0}  TIRED {c.Fatigue:0}\n{c.Shift.ToString().ToUpper()}" + (c.IsCommander ? "" : $"  TRUST {c.Trust:0}");
            }
            bool sel = c == Tank.Selected;
            card.AddThemeStyleboxOverride("panel", sel
                ? CrtSkin.Card(UiKit.Amber, 3, new Color(0.13f, 0.10f, 0.03f, 0.97f))
                : CrtSkin.Card(c.Deck == Tank.CurrentDeck ? CrtSkin.Crt2 : CrtSkin.Crt0, 3));
        }
    }
}
