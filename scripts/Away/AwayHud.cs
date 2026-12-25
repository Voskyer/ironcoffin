using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;
using IronCoffin.UI;

namespace IronCoffin.Away;

/// <summary>The sheet beside the room: who is down there and on how much air, what was last said, and whatever is being asked.
/// The words scroll; the choices never do (lock 62). In a fight the same sheet carries the odds, spelt out, and the keys.</summary>
public partial class AwayHud : CanvasLayer
{
    public AwayScene Scene;
    public const float Wide = 400f;
    Label _site, _roll, _log, _title, _body, _more, _hint;
    TextureRect _picture;
    ScrollContainer _scroll;
    VBoxContainer _options;
    string _key = "?";

    public override void _Ready()
    {
        Layer = 24;
        var root = new UiRoot();
        AddChild(root);
        var panel = UiKit.Panel(UiKit.Amber, 12);
        panel.SetAnchorsPreset(Control.LayoutPreset.RightWide);
        panel.OffsetLeft = -(Wide + 40f); panel.OffsetRight = -10f; panel.OffsetTop = 10f; panel.OffsetBottom = -10f;
        panel.GrowHorizontal = Control.GrowDirection.Begin;
        root.AddChild(panel);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 7);
        panel.AddChild(v);
        v.AddChild(_site = UiKit.Title("", 15, UiKit.Amber));
        v.AddChild(_roll = UiKit.Label("", 12));
        v.AddChild(UiKit.Chevrons(6f, CrtSkin.Amber1));
        v.AddChild(_log = Wrapped("", 12, UiKit.PhosphorDim));
        v.AddChild(UiKit.Chevrons(6f, CrtSkin.Blood2));
        v.AddChild(_title = UiKit.Title("", 17, UiKit.Alarm));
        _title.AutowrapMode = TextServer.AutowrapMode.WordSmart; _title.CustomMinimumSize = new Vector2(Wide, 0);
        _picture = new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, CustomMinimumSize = new Vector2(Wide, 0), TextureFilter = CanvasItem.TextureFilterEnum.Nearest, MouseFilter = Control.MouseFilterEnum.Ignore };
        v.AddChild(_picture);
        _scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, SizeFlagsVertical = Control.SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(Wide + 14f, 60f) };
        _scroll.AddChild(_body = Wrapped("", 14, UiKit.Phosphor));
        v.AddChild(_scroll);
        v.AddChild(_more = UiKit.Label("", 11, UiKit.AmberDim));
        _options = new VBoxContainer();
        _options.AddThemeConstantOverride("separation", 5);
        v.AddChild(_options);
        v.AddChild(_hint = Wrapped("", 11, UiKit.AmberDim));
    }

    static Label Wrapped(string text, int size, Color colour)
    {
        var l = UiKit.Label(text, size, colour);
        l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        l.CustomMinimumSize = new Vector2(Wide, 0);
        return l;
    }

    public override void _Process(double delta)
    {
        if (Scene?.Run is not { } run) return;
        var room = Scene.Shown ?? run.Room;
        _site.Text = $"{run.Site.Name.ToUpper()}\n{room.Name.ToUpper()}";
        _roll.Text = (room.Foul ? room.Air == "toxic" ? "AIR: FOUL. ON THE BOTTLES, AND IT EATS RUBBER" : "AIR: NONE. ON THE BOTTLES" : "AIR: GOOD. HOODS OPEN") + "\n" + string.Join("\n", run.Party.Select(Row));
        _log.Text = string.Join("\n", run.Log.TakeLast(2));
        string showing = Scene.Showing;
        var k = run.Fight;
        string key = showing switch
        {
            "node" => "node:" + run.Node?.Id + run.Done.Count,
            "card" => "card:" + Scene.Cycle.Current.GetHashCode(),
            "fight" => $"fight:{k.Round}:{k.Over}:{Scene.Picked?.Name}:{Scene.Picked?.Ap}:{k.Opened.Count}:{Scene.FightReady}",
            _ => showing,
        };
        if (showing == "fight") _body.Text = FightText(k);
        _more.Text = _scroll.GetVScrollBar().Visible && _scroll.ScrollVertical + _scroll.Size.Y < _body.Size.Y - 4f ? "MORE BELOW: MOUSE WHEEL OVER THE TEXT" : "";
        if (key == _key) return;
        _key = key;
        foreach (var child in _options.GetChildren()) { _options.RemoveChild(child); child.QueueFree(); }
        _scroll.ScrollVertical = 0;
        _picture.CustomMinimumSize = new Vector2(Wide, 0);
        _picture.Texture = null;
        switch (showing)
        {
            case "node":
                _title.Text = run.Node.Title.ToUpper();
                _body.Text = Scene.Sim.Fill(run.Node.Text);
                Picture(run.Node.Picture);
                var choices = run.Choices();
                for (int i = 0; i < choices.Count; i++) Option(i, choices[i].Label, choices[i].Hint, choices[i].Enabled);
                _hint.Text = "[1]-[9] CHOOSE";
                break;
            case "card":
                var card = Scene.Cycle.Current;
                _title.Text = card.Title.ToUpper();
                _body.Text = card.Body + (card.Voices.Count > 0 ? "\n\n" + string.Join("\n\n", card.Voices.Select(x => $"{x.Who.Name.ToUpper()}{(x.Favours >= 0 ? $" (WANTS {x.Favours + 1})" : "")}: \"{x.Text}\"")) : "");
                Picture(card.Picture);
                for (int i = 0; i < card.Options.Count; i++) Option(i, card.Options[i].Label, card.Options[i].Hint, card.Options[i].Enabled);
                _hint.Text = card.Options.Count == 1 ? "[ENTER] GO ON" : "[1]-[9] CHOOSE. THE DAY WAITS FOR YOU";
                break;
            case "fight":
                _title.Text = k.Over ? k.Def.Title.ToUpper() + ": " + (k.Result == "driven" ? "DRIVEN BACK" : k.Result == "held" ? "HELD" : "THE ROOM IS OURS") : $"{k.Def.Title.ToUpper()}\nROUND {k.Round}{(k.Def.Goal == "hold" ? $" OF {k.Def.Rounds}: HOLD THE ROOM" : "")}";
                if (k.Over) Key("enter", "[ENTER] GO ON", Scene.FightReady);
                else
                {
                    var u = Scene.FightReady ? Scene.Picked : null;
                    Key("h", "[H] HEAD DOWN" + $"  (-{(int)AwayData.Rule("hunker_bonus")} to hit you, behind cover)", u != null);
                    Key("x", "[X] HIT WHOEVER IS IN REACH" + (u?.Hand != null ? $"  ({u.Hand.Name}, {u.Hand.Aim}%)" : ""), u?.Hand != null && k.Theirs.Any(t => Cover.Distance(t.At, u.At) <= 1));
                    Key("f", "[F] SEARCH / STRIP WHAT IS BESIDE YOU", u != null && k.CacheBy(u) != null);
                    Key("p", "[P] PATCH THE SUIT", u is { Robot: false } && u.M.Breached && u.M.Patches > 0);
                    Key("b", "[B] FALL BACK TO THE LIFT", u != null && k.Def.Exits.Contains(u.At));
                    Key("enter", "[ENTER] END THE TURN", Scene.FightReady);
                    Key("a", "[A] FIGHT THIS ROUND OUT BY THEMSELVES", Scene.FightReady);
                }
                _hint.Text = k.Over ? "" : "CLICK one of ours to pick them, a green cell to go there, one of theirs to fire. [TAB] next. Two actions a turn: a move, then one more thing.";
                break;
            case "report":
                _title.Text = "BACK ON OUR LIFT";
                _body.Text = string.Join("\n\n", run.Log.TakeLast(7));
                Option(0, "GO UP", "", true);
                _hint.Text = "[ENTER]";
                break;
            default:
                _title.Text = ""; _body.Text = ""; _hint.Text = Scene.Fast ? "" : "[ENTER] skips the walking";
                break;
        }
    }

    void Picture(string art)
    {
        if (art == "" || !Art.Exists(art)) return;
        _picture.Texture = Art.Tex(art);
        _picture.CustomMinimumSize = new Vector2(Wide, 120f);
    }

    static string Row(Member m)
    {
        string name = m.Name.ToUpper().PadRight(9)[..9];
        if (m.Lost) return $"{name} LOST";
        if (m.Out) return $"{name} SENT UP THE LINE";
        if (m.Robot) return $"{name} {(m.Down ? "STOPPED" : $"HP {m.Hp}/{m.HpMax}")}  CARRIES {m.Carry.Count}";
        return $"{name} AIR {m.O2,3:0}/{m.O2Max:0} {(m.Breached ? "TORN " : $"SEAL {m.Seal,3}")} HP {m.Hp}/{m.HpMax} {(m.Gun ?? m.Hand).Name}{(m.Down ? "  DOWN" : "")}";
    }

    /// <summary>Who is picked, what they hold, and the sum for whoever the pointer is on: every part of the chance is named.</summary>
    string FightText(Skirmish k)
    {
        var lines = new List<string>();
        if (k.Over) { lines.AddRange(k.Log.TakeLast(3)); return string.Join("\n\n", lines); }
        if (Scene.Picked is { } u)
        {
            lines.Add($"{u.Name.ToUpper()}: {(u.Gun != null ? $"{u.Gun.Name}, {u.Gun.Min}-{u.Gun.Max}, reach {u.Gun.Range}" : "NO GUN")}{(u.Hand != null ? $"; {u.Hand.Name} {u.Hand.Min}-{u.Hand.Max}" : "")}. {u.Ap} ACTION{(u.Ap == 1 ? "" : "S")} LEFT, {u.Move} STEPS.");
            if (k.On(Scene.Hover) is { Ours: false, Active: true } aim)
                lines.Add($"AT {aim.Name.ToUpper()} (HP {aim.Hp}/{aim.HpMax}):\n" + (u.Gun != null ? k.OddsOf(u, aim).Sum : "NO GUN: GET BESIDE THEM AND PRESS [X]"));
            else if (k.Theirs.Select(t => (t, o: k.OddsOf(t, u))).Where(p => p.t.Gun != null && p.o.Sight).OrderByDescending(p => p.o.Final).FirstOrDefault() is { t: not null } worst)
                lines.Add($"THEY HAVE {u.Name.ToUpper()} AT {worst.o.Final}%  ({worst.o.Tier.Name}{(worst.o.Mitigated > 0 ? $" STOPS {worst.o.Mitigated}" : "")})");
        }
        lines.Add("COVER: " + string.Join("  ", AwayData.Cover.Select(c => c.Mitigation == 0 ? $"{c.Name} 0%" : $"{c.Name} {(c.Mitigation > 0 ? "-" : "+")}{Mathf.Abs(c.Mitigation)}%")));
        lines.Add(string.Join("\n", k.Log.TakeLast(3)));
        return string.Join("\n\n", lines);
    }

    void Option(int i, string label, string hint, bool enabled)
    {
        var b = UiKit.Button($"{i + 1}. {label}{(hint != "" ? "   -  " + hint : "")}", 13, heavy: true);
        b.Alignment = HorizontalAlignment.Left;
        b.Disabled = !enabled;
        b.CustomMinimumSize = new Vector2(Wide, 34);
        b.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        b.Pressed += () => Scene.Pick(i);
        _options.AddChild(b);
    }

    void Key(string key, string label, bool enabled)
    {
        var b = UiKit.Button(label, 12);
        b.Alignment = HorizontalAlignment.Left;
        b.Disabled = !enabled;
        b.CustomMinimumSize = new Vector2(Wide, 26);
        b.Pressed += () => Scene.FightKey(key);
        _options.AddChild(b);
    }
}
