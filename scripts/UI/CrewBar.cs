using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>U-boat style bottom strip: one card per crewmate and Steward. Click a card to select (and jump to their deck);
/// click the portrait to open their file, always (the strip lies over every sheet, see TankHud); the small keys on it post that person to a zone in one click.
/// Each card's bottom line is a full-width readout of where that person is, so long station names are never cut off.</summary>
public partial class CrewBar : PanelContainer
{
    public const float CardWidth = 200f;
    const int Gap = 4;
    public TankScene Tank;
    /// <summary>The clickable portraits (they open the dossier) and the cards they sit on.</summary>
    public readonly Dictionary<CrewMember, Control> Pictures = new();
    public IEnumerable<Control> Cards => _cards.Where(c => c.card.Visible).Select(c => (Control)c.card);
    readonly List<(CrewMember c, PanelContainer card, Label where, ProgressBar a, ProgressBar b, Label mood, Label extra)> _cards = new();
    readonly List<(CrewMember c, Zone zone, Button key)> _keys = new();

    public override void _Ready()
    {
        AddThemeStyleboxOverride("panel", CrtSkin.Frame(UiKit.PhosphorDim, 2));
        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        row.AddThemeConstantOverride("separation", Gap);
        AddChild(row);
        MouseFilter = MouseFilterEnum.Stop;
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
            col.AddChild(NameRow(c));
            var h = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            h.AddThemeConstantOverride("separation", 4);
            var picture = new MoodPortrait(Tank.Sim, c, 48) { Voice = () => Tank.VoiceOf(crew) };
            picture.MouseFilter = MouseFilterEnum.Stop;
            picture.MouseDefaultCursorShape = CursorShape.PointingHand;
            picture.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) { Tank.OpenFile(crew); picture.AcceptEvent(); } }; // opens, never closes: a double click must not undo itself
            Pictures[c] = picture;
            h.AddChild(picture);
            var v = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            v.AddThemeConstantOverride("separation", 2);
            var a = UiKit.Bar(c.IsSteward ? CrtSkin.Amber2 : CrtSkin.Blood2, 40, 5);
            var b = UiKit.Bar(c.IsSteward ? CrtSkin.Steel4 : CrtSkin.Crt2, 40, 5);
            var extra = UiKit.Label("", 10, UiKit.PhosphorDim);
            extra.ClipText = true;
            extra.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            var mood = UiKit.Label("", 11);
            mood.ClipText = true;
            v.AddChild(a); v.AddChild(b); v.AddChild(mood); v.AddChild(extra);
            h.AddChild(v);
            col.AddChild(h);
            var where = UiKit.Label("", 11, UiKit.Amber);
            where.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            var strip = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
            strip.AddThemeStyleboxOverride("panel", UiKit.Box(CrtSkin.Ink, CrtSkin.Steel1, 1, 2));
            strip.AddChild(where);
            col.AddChild(strip);
            col.AddChild(ZoneKeys(c));
            card.AddChild(col);
            row.AddChild(card);
            _cards.Add((c, card, where, a, b, mood, extra));
        }
    }

    /// <summary>The widest card that still lets everybody fit side by side.</summary>
    public static float CardFor(float inside, int shown) => Mathf.Max(60f, Mathf.Floor(Mathf.Min(CardWidth, (inside - Gap * (shown - 1)) / shown)));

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
        return keys;
    }

    /// <summary>The name, and for a Steward the battery key beside it (it used to be a fifth zone key and pushed the card past its edge).</summary>
    Control NameRow(CrewMember c)
    {
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(0, 20) };
        var name = UiKit.Label(c.IsSteward ? c.Name.ToUpper()[8..] : c.Name, 11, c.IsSteward ? UiKit.Amber : UiKit.Phosphor);
        name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(name);
        if (c.IsSteward) row.AddChild(BatteryKey(c));
        return row;
    }

    Button BatteryKey(CrewMember c)
    {
        var swap = UiKit.SmallKey("+B");
        swap.CustomMinimumSize = new Vector2(24, 15);
        swap.TooltipText = "Swap in a fresh battery";
        swap.Pressed += () =>
        {
            if (!Tank.Planning) Tank.Hint = "Maintenance happens during PLANNING.";
            else if (!Tank.Sim.SwapStewardBattery(c)) Tank.Hint = "No spare Steward batteries banked.";
        };
        return swap;
    }

    public override void _Process(double delta)
    {
        // the strip always holds everybody: the Stewards joining it makes every card narrower
        int shown = Mathf.Max(1, Tank.Crew.Count(Tank.Shown));
        float inside = Size.X - GetThemeStylebox("panel").GetMinimumSize().X;
        float width = CardFor(inside, shown);
        foreach (var (c, card, where, a, b, mood, extra) in _cards)
        {
            card.CustomMinimumSize = new Vector2(width, 0);
            card.Visible = Tank.Shown(c);
            where.Text = $"{Rooms.Short(c.Deck)} {Tank.Doing(c)}";
            where.AddThemeColorOverride("font_color", c.Forced != null || c.CalledOut ? UiKit.Alarm : UiKit.Amber);
            mood.Text = MoodSense.Label(Tank.Sim, c);
            mood.AddThemeColorOverride("font_color", MoodPortrait.ToneOf(Tank.Sim, c));
            Pictures[c].TooltipText = $"{c.Name}: {mood.Text}. {MoodSense.Why(Tank.Sim, c)}\nClick: open their file, talk to them";
            if (c.IsSteward)
            {
                a.Value = c.Battery; b.Value = c.Oil;
                extra.Text = c.Battery < 30f ? $"BATTERY {c.Battery:0}" : Tank.Sim.Readout(c); // the unit's own opinion of itself
            }
            else
            {
                a.Value = c.Stress; b.Value = c.Health;
                extra.Text = $"HP{c.Health:0} STR{c.Stress:0}";
            }
            bool sel = c == Tank.Selected;
            card.AddThemeStyleboxOverride("panel", sel
                ? CrtSkin.Card(UiKit.Amber, 3, new Color(0.13f, 0.10f, 0.03f, 0.97f))
                : CrtSkin.Card(c.Deck == Tank.CurrentDeck ? CrtSkin.Crt2 : CrtSkin.Crt0, 3));
        }
        // a full hull at a large UI scale does not fit across the screen: draw the strip smaller rather than lose the last cards off the edge
        float across = GetParentControl()?.Size.X - 16f ?? 0f, need = GetCombinedMinimumSize().X;
        PivotOffset = new Vector2(0f, Size.Y);
        Scale = Vector2.One * (across > 0f && need > across ? across / need : 1f);
        foreach (var (c, zone, key) in _keys) UiKit.Lit(key, c.Zone == zone);
    }
}
