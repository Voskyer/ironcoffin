using System.Collections.Generic;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>U-boat style bottom strip: one card per crewmate and Steward. Click a card to select (and jump to their deck).</summary>
public partial class CrewBar : PanelContainer
{
    public TankScene Tank;
    readonly List<(CrewMember c, PanelContainer card, Label name, Label where, ProgressBar a, ProgressBar b, Label extra)> _cards = new();

    public override void _Ready()
    {
        AddThemeStyleboxOverride("panel", UiKit.Box(new Color(0.03f, 0.04f, 0.03f, 0.95f), UiKit.PhosphorDim, 2, 4));
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 4);
        AddChild(row);
        foreach (var c in Tank.Crew)
        {
            var card = UiKit.Panel(UiKit.PhosphorDim, 4);
            card.CustomMinimumSize = new Vector2(180, 0);
            var crew = c;
            card.GuiInput += e =>
            {
                if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
                {
                    Tank.Select(crew);
                    if (crew.Deck != Tank.CurrentDeck) Tank.SetDeck(crew.Deck);
                }
            };
            var h = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            var portrait = new ColorRect { Color = c.Color, CustomMinimumSize = new Vector2(26, 44), MouseFilter = MouseFilterEnum.Ignore };
            h.AddChild(portrait);
            var v = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            v.AddThemeConstantOverride("separation", 1);
            var name = UiKit.Label(c.Name, 12, c.IsSteward ? UiKit.Amber : UiKit.Phosphor);
            var where = UiKit.Label("", 10, UiKit.PhosphorDim);
            var a = UiKit.Bar(c.IsSteward ? new Color(0.85f, 0.75f, 0.25f) : new Color(0.85f, 0.35f, 0.3f), 120, 6);
            var b = UiKit.Bar(c.IsSteward ? new Color(0.5f, 0.45f, 0.3f) : new Color(0.35f, 0.75f, 0.4f), 120, 6);
            var extra = UiKit.Label("", 9, UiKit.PhosphorDim);
            v.AddChild(name); v.AddChild(where); v.AddChild(a); v.AddChild(b); v.AddChild(extra);
            if (c.IsSteward)
            {
                var swap = UiKit.Button("SWAP BATTERY", 9);
                swap.Pressed += () =>
                {
                    if (!Tank.Planning) Tank.Hint = "Maintenance happens during PLANNING.";
                    else if (!Tank.Sim.SwapStewardBattery(crew)) Tank.Hint = "No spare Steward batteries banked.";
                };
                v.AddChild(swap);
            }
            h.AddChild(v);
            card.AddChild(h);
            row.AddChild(card);
            _cards.Add((c, card, name, where, a, b, extra));
        }
    }

    public override void _Process(double delta)
    {
        foreach (var (c, card, _, where, a, b, extra) in _cards)
        {
            string station = c.AssignedStation == null ? "idle" : Tank.StationById(c.AssignedStation).Name;
            string state = c.IsDead ? "DEAD" : c.Dormant ? "DORMANT" : c.IsHuman && !Tank.Planning && !c.OnStation ? c.Activity.Label() : c.IsMoving ? "moving to " + station : c.OnStation ? station : station;
            where.Text = $"D{c.Deck + 1} | {state}";
            if (c.IsSteward)
            {
                a.Value = c.Battery; b.Value = c.Oil;
                extra.Text = $"BATT {c.Battery:0}  OIL {c.Oil:0}  {Tank.Sim.StewardState}";
            }
            else
            {
                a.Value = c.Stress; b.Value = c.Health;
                extra.Text = $"STR {c.Stress:0} HP {c.Health:0} HUN {c.Hunger:0} TIRED {c.Fatigue:0}\n{c.Shift.ToString().ToUpper()} SHIFT" + (c.IsCommander ? "" : $"  TRUST {c.Trust:0}");
            }
            bool sel = c == Tank.Selected;
            card.AddThemeStyleboxOverride("panel", UiKit.Box(sel ? new Color(0.12f, 0.12f, 0.04f) : UiKit.Soot,
                sel ? UiKit.Amber : c.Deck == Tank.CurrentDeck ? UiKit.PhosphorDim : new Color(0.15f, 0.2f, 0.16f), 2, 4));
        }
    }
}
