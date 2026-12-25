using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Away;

/// <summary>Something seen for a moment in a fight: a tracer, a flame, a cloud of splinters.</summary>
public sealed class Fx
{
    public string Kind = ""; public Vector2 From, To; public float Age, Life = 0.35f; public bool Hit;
}

/// <summary>The fight's half of the scene: what the rules have decided is played one thing at a time, and nothing can be pressed while somebody is still moving.</summary>
public partial class AwayScene
{
    public readonly List<Fx> Effects = new();
    public Unit Picked;
    /// <summary>The cell the pointer is over, for the odds line.</summary>
    public Vector2I Hover = new(-99, -99);
    Skirmish _fight;
    int _feed;
    float _beat;

    /// <summary>Everything the rules have decided has been shown: the keys are live again.</summary>
    public bool FightReady => Run.Fight is { } k && k == _fight && _feed >= k.Feed.Count && !AnyBusy;

    public Actor ActorOf(Unit u) => u == null ? null : u.Ours ? ActorOf(u.M) : Actors.FirstOrDefault(a => a.Key == "foe" + _fight.Units.IndexOf(u));

    void TickFx(float dt)
    {
        Strangers();
        foreach (var f in Effects) f.Age += dt;
        Effects.RemoveAll(f => f.Age >= f.Life);
        if (Run.Fight == null && _fight != null) { Actors.RemoveAll(a => a.Foe); _fight = null; Picked = null; }
    }

    FightDef _waiting;
    /// <summary>Whoever a stop in this room may come to blows with is seen standing there before anything is chosen.</summary>
    void Strangers()
    {
        if (Run.Stage == AwayStage.Fight) return;
        var def = Shown?.Nodes.Where(n => n.Kind == "forced" ? Run.Node == n : !Run.Done.Contains(n.Id)).SelectMany(n => n.Options).Where(o => o.Fight != "").Select(o => Run.Site.Fight(o.Fight)).FirstOrDefault(f => f != null && f.Room == Shown.Id);
        if (def == _waiting) return;
        _waiting = def;
        Actors.RemoveAll(a => a.Key.StartsWith("wait"));
        if (def == null) return;
        for (int i = 0; i < def.Foes.Count; i++)
            if (AwayData.Foe(def.Foes[i].kind) is { } f) Actors.Add(new Actor { Key = "wait" + i, Look = f.Look, Name = f.Name.ToUpper(), Foe = true, Machine = f.Move == 0, Pos = def.Foes[i].at, Face = Facing.SW });
    }

    void BeginFight(Skirmish k)
    {
        _waiting = null;
        _fight = k; _feed = k.Feed.Count; Picked = null;
        Actors.RemoveAll(a => a.Foe);
        foreach (var u in k.Units)
        {
            if (!u.Ours) Actors.Add(new Actor { Key = "foe" + k.Units.IndexOf(u), Look = u.Look, Name = u.Name.ToUpper(), Foe = true, Machine = u.Move == 0, Pos = u.At, Face = Facing.NW });
            var a = ActorOf(u);
            if (u.Ours && !Fast && u.Active) { a.Walk(AwayGrid.Path(k.Room, (Vector2I)a.Pos.Round(), u.At)); a.Speed = 4.5f; } else a.Put(u.At);
        }
        Sfx?.Play("klaxon", -12f, 0.7f);
    }

    void TickFight(float dt)
    {
        var k = Run.Fight;
        if (k != _fight) BeginFight(k);
        if (_feed < k.Feed.Count)
        {
            if (!Fast && (AnyBusy || (_beat -= dt) > 0f)) return;
            Play(k, k.Feed[_feed++]);
            _beat = 0.22f;
            return;
        }
        if (AnyBusy) return;
        foreach (var u in k.Units) if (ActorOf(u) is { } a) { a.Down = u.Down; a.Gone = u.Gone; if (!a.Moving && u.Active) a.Pos = u.At; a.Selected = u == Picked && !k.Over; }
        if (k.Over) { Picked = null; return; }
        if (Picked is not { Active: true, Ap: > 0 }) Picked = k.Ours.FirstOrDefault(u => u.Ap > 0);
        if (Picked == null) { k.EndTurn(); Sfx?.Play("toggle", -10f); }
    }

    /// <summary>One thing that happened, shown: somebody walks, fires, swings, goes through a locker.</summary>
    void Play(Skirmish k, Beat b)
    {
        var a = ActorOf(b.Who);
        var target = ActorOf(b.At);
        switch (b.Kind)
        {
            case "move":
                if (Fast) a.Put(b.To); else a.Walk(AwayGrid.Path(k.Room, b.From, b.To));
                a.Speed = 4.5f;
                break;
            case "shoot":
                string gun = b.Who.Gun?.Id ?? "gun";
                a.Play("shoot", b.To);
                Effects.Add(new Fx { Kind = gun, From = b.From, To = b.To, Hit = b.Hit, Life = gun == "breacher" ? 0.45f : 0.3f });
                target?.Say(b.Hit ? $"-{b.Dmg}" : "MISS", b.Hit ? new Color("e0503a") : new Color("a9aca0"));
                Sfx?.Play(gun == "breacher" ? "thud" : "slam", gun == "rifle" ? -4f : -8f, gun == "sidearm" ? 1.6f : gun == "rifle" ? 1.2f : 0.8f);
                break;
            case "strike":
                a.Play("strike", b.To);
                if (b.Who.Hand?.Id == "torch") Effects.Add(new Fx { Kind = "torch", From = b.From, To = b.To, Hit = b.Hit, Life = 0.5f });
                target?.Say(b.Hit ? $"-{b.Dmg}" : "WIDE", b.Hit ? new Color("e0503a") : new Color("a9aca0"));
                Sfx?.Play("thud", -8f, 1.4f);
                break;
            case "hunker":
                a.Say("HEAD DOWN", new Color("8be08a"));
                break;
            case "search" or "salvage":
                a.Play("work", b.To);
                a.Say(b.Text != "" ? b.Text.ToUpper() : b.Hit ? "NOTHING" : b.Kind == "search" ? "SEARCHING" : "STRIPPING", new Color("f2c45a"), 1.8f);
                Sfx?.Play("pickup", -6f);
                break;
            case "patch":
                a.Play("work", b.To);
                a.Say("PATCHED", new Color("8be08a"));
                break;
            case "leave":
                a.Say(b.Who.Ours ? "FALLS BACK" : "RUNS", new Color("a9aca0"));
                a.Gone = true;
                break;
            case "smash":
                Effects.Add(new Fx { Kind = "smash", From = b.From, To = b.To, Life = 0.6f });
                Sfx?.Play("thud", -4f, 0.7f);
                break;
        }
        if (b.At is { Down: true } fallen && target != null) { target.Down = true; if (!fallen.Ours) target.Say("DOWN", new Color("e0503a")); }
    }

    /// <summary>What a click on that cell does for whoever is picked: pick somebody else, go there, fire at it, or hit it.</summary>
    public bool FightClick(Vector2I cell)
    {
        var k = Run.Fight;
        if (k == null || k.Over || !FightReady) return false;
        var on = k.On(cell);
        if (on is { Ours: true }) { if (on.Ap > 0) Picked = on; return true; }
        if (Picked == null) return false;
        bool did = on != null ? Picked.Gun != null && k.Sees(Picked.At, on.At) && Cover.Distance(Picked.At, on.At) <= Picked.Gun.Range ? k.Shoot(Picked, on) : k.Strike(Picked, on) : k.Move(Picked, cell);
        if (!did) Sfx?.Play("denied");
        return did;
    }

    /// <summary>h = head down, x = hit whoever is in reach, f = search or strip, p = patch, b = fall back, tab = next, enter = end the turn, a = fight this round out.</summary>
    public bool FightKey(string key)
    {
        var k = Run.Fight;
        if (k == null) return false;
        if (!FightReady) return false;
        if (k.Over) { if (key != "enter") return false; Run.EndFight(); _wait = 1.8f; Sync(); return true; }
        var u = Picked;
        switch (key)
        {
            case "tab":
                var can = k.Ours.Where(o => o.Ap > 0).ToList();
                if (can.Count > 0) Picked = can[(can.IndexOf(u) + 1) % can.Count];
                return true;
            case "enter": k.EndTurn(); Picked = null; return true;
            case "a": SkirmishBot.OursRound(k); Picked = null; return true;
        }
        if (u == null) return false;
        bool did = key switch
        {
            "h" => k.Hunker(u),
            "x" => k.Strike(u, k.Theirs.Where(t => Cover.Distance(t.At, u.At) <= 1).OrderBy(t => t.Hp).FirstOrDefault()),
            "f" => k.Search(u),
            "p" => k.Patch(u),
            "b" => k.FallBack(u),
            _ => false,
        };
        if (!did) Sfx?.Play("denied");
        return did;
    }

    bool FightInput(InputEvent e)
    {
        if (e is InputEventMouseMotion) { Hover = Iso.ToCell(GetGlobalMousePosition()); return false; }
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) return FightClick(Iso.ToCell(GetGlobalMousePosition()));
        if (e is not InputEventKey { Pressed: true, Echo: false } k) return false;
        string key = k.PhysicalKeycode switch
        {
            Key.Tab => "tab", Key.Enter or Key.KpEnter => "enter", Key.H => "h", Key.X => "x", Key.F => "f", Key.P => "p", Key.B => "b", Key.A => "a", _ => "",
        };
        return key != "" && FightKey(key);
    }
}
