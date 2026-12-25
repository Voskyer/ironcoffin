using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;

namespace IronCoffin.Away;

public enum AwayStage { Walk, Prompt, Card, Fight, Report, Over }

/// <summary>One thing that can be picked where the party has stopped, as the screen shows it.</summary>
public sealed record Choice(NodeOption Option, string Label, string Hint, bool Enabled);

/// <summary>A party off the hull (v0.34): which room they are in, where they have stopped, what they breathe and carry.
/// The rules only: no nodes, no clock. It moves in beats; a beat in bad air costs air. Walking from one thing to the next is done by itself
/// (<see cref="Next"/>); it stops for a choice (<see cref="AwayStage.Prompt"/>), for one of the story's own cards (<see cref="AwayStage.Card"/>) and for a fight.</summary>
public sealed partial class AwayRun
{
    public readonly SiteDef Site; public readonly List<Member> Party; public readonly Dice Dice;
    readonly TankSim _s;
    public int RoomIndex;
    public RoomDef Room => Site.Rooms[RoomIndex];
    public readonly HashSet<string> Done = new(), Marks = new();
    public readonly List<string> Log = new();
    public AwayStage Stage = AwayStage.Walk;
    /// <summary>Where the party has stopped, or is walking to.</summary>
    public NodeDef Node;
    public Skirmish Fight;
    /// <summary>The card of the story that is waiting for them further in, "" when there is none.</summary>
    public string Card = "";
    public int Beats, Fights;
    public float AirUsed;
    bool _warned, _leaving;
    /// <summary>A stop the story has just made unavoidable (the door being rushed, say), "" when there is none.</summary>
    string _forced = "";
    /// <summary>Stores brought up, for the last page.</summary>
    public readonly List<string> Banked = new();

    public IEnumerable<Member> Here => Party.Where(m => m.Here);
    public IEnumerable<Member> People => Here.Where(m => !m.Robot);
    public IEnumerable<Member> Machines => Here.Where(m => m.Robot && !m.Down);
    public Member Lead => People.FirstOrDefault(m => !m.Down) ?? Here.FirstOrDefault();
    public bool Unmanned => !Party.Any(m => !m.Robot);

    public AwayRun(TankSim s, SiteDef site, List<Member> party, Dice dice, string card = "")
    {
        _s = s; Site = site; Party = party; Dice = dice; Card = card;
        foreach (var m in Party) m.Body.Pos = Room.Entry;
        Say(Unmanned ? AwayData.Line("kit_wire") : site.Brief);
    }

    void Say(string text) { if (!string.IsNullOrEmpty(text)) Log.Add(RobotFill(_s.Fill(text))); }
    string RobotFill(string t) => t;

    bool Open(NodeDef n) => n.Kind != "forced" && !Done.Contains(n.Id) && Conditions.All(n.Requires.Where(r => !r.StartsWith("mark:")), _s) && n.Requires.Where(r => r.StartsWith("mark:")).All(r => Marks.Contains(r[5..]));

    /// <summary>On to the next thing, by themselves. Returns false when there is nothing to walk to (a choice, a card or a fight is waiting, or it is over).</summary>
    public bool Next()
    {
        if (Stage != AwayStage.Walk) return false;
        if (!_leaving && People.Any() && !_warned && Site.Kind != "story" && People.Any(m => m.O2 <= AwayData.Rule("low_o2")) && Room.Foul) { _warned = true; return Stop(Air()); }
        if (_forced != "" && Site.Nodes.FirstOrDefault(n => n.Id == _forced) is { } must)
        {
            _forced = "";
            var where = Site.Rooms.First(r => r.Nodes.Contains(must));
            if (where != Room) Enter(Site.Rooms.IndexOf(where));
            return Stop(must);
        }
        if (_leaving || !Here.Any(m => !m.Down) || Site.Kind != "story" && !Unmanned && !People.Any(m => !m.Down)) { Stage = AwayStage.Report; return false; }
        if (Card != "" && Site.RoomOf(Card) is { } room && room != Room)
        {
            // back the way they came in one go; further in, a room at a time, and nothing on the way is walked past
            int want = Site.Rooms.IndexOf(room);
            if (want < RoomIndex) { Enter(want); return true; }
            if (!Room.Nodes.Any(n => n.Card == "" && Open(n))) { Enter(RoomIndex + 1); return true; }
        }
        var next = Room.Nodes.FirstOrDefault(n => n.Card == "" ? Open(n) && (Card == "" || Before(n)) : n.Card == Card);
        if (next == null)
        {
            if (Card != "") { Node = null; Stage = AwayStage.Card; return false; } // a card with no place of its own: it is read where they stand
            if (Site.Kind == "story" || RoomIndex >= Site.Rooms.Count - 1) { Stage = AwayStage.Report; return false; }
            Enter(RoomIndex + 1);
            return true;
        }
        Node = next;
        if (next.Card != "") { Stage = AwayStage.Card; return false; }
        Beat(1);
        if (next.Auto || Unmanned && Choices().Count(c => c.Enabled) <= 1) { Pick(Choices().FindIndex(c => c.Enabled)); return true; }
        return Stop(next);
    }

    bool Before(NodeDef n) => Room.Nodes.FindIndex(c => c.Card == Card) is var at && (at < 0 || Room.Nodes.IndexOf(n) < at);
    bool Stop(NodeDef n) { Node = n; Stage = AwayStage.Prompt; return false; }

    void Enter(int index)
    {
        RoomIndex = index; Node = null;
        foreach (var m in Here) m.Body.Pos = Room.Entry;
        Say($"{Room.Name}.{(Room.Foul ? Room.Air == "toxic" ? " The air here eats rubber." : " No air to speak of: on the bottles." : "")}");
        Beat(1);
    }

    /// <summary>The air has got to where it has to be talked about.</summary>
    NodeDef Air() => new()
    {
        Id = "_air", Kind = "air", Title = "AIR", Text = string.Join("\n", People.Select(m => $"{m.Name}: {m.O2:0} of {m.O2Max:0}{(m.Breached ? ", SUIT TORN" : "")}")) + "\n\n" + AwayData.Line("air_text"),
        Options = { new NodeOption { Label = AwayData.Line("turn_back"), Hint = AwayData.Line("turn_back_hint"), Leave = true, Beats = 0 }, new NodeOption { Label = AwayData.Line("go_on"), Beats = 0 } },
    };

    /// <summary>Time passes: in a room with bad air everybody in a suit breathes from the bottles, a torn suit loses more, and in foul air a torn suit lets it in.</summary>
    public void Beat(int n)
    {
        Beats += n;
        if (n <= 0 || !Room.Foul) return;
        foreach (var m in People.ToList())
        {
            float drain = n * (AwayData.Rule("beat_o2") + (m.Breached ? AwayData.Rule("leak_o2") : 0f));
            float before = m.O2;
            m.O2 = Mathf.Max(0f, m.O2 - drain);
            AirUsed += before - m.O2;
            if (m.Breached && Room.Air == "toxic") { Wound(m, AwayData.Rule("toxic_health") * n); Say(AwayData.Line("toxic", m.Name)); }
            if (before > AwayData.Rule("low_o2") && m.O2 <= AwayData.Rule("low_o2") && m.O2 > 0f) Say(AwayData.Line("low_air", m.Name, "o2", $"{m.O2:0}"));
            if (m.O2 > 0f) continue;
            Wound(m, AwayData.Rule("choke_health"));
            // the Commander cannot be sent home from the story's own rooms: somebody shares a hose
            if (m.Commander && Site.Kind == "story") Say(AwayData.Line("choking", m.Name));
            else { m.Out = true; Say(AwayData.Line("no_air", m.Name)); }
        }
    }

    /// <summary>Hurt is carried home: it comes off the person's health, never below the floor. Nobody dies of an expedition.</summary>
    void Wound(Member m, float health)
    {
        if (m.Real == null) return;
        m.Real.Health = Mathf.Max(Mathf.Min(m.Real.Health, AwayData.Rule("floor_health")), m.Real.Health - health);
    }

    /// <summary>Who would do it, if anybody can: "" = anybody; person, robot, recon, salvage, heavy; gun; a weapon's id; door:n; mark:x.</summary>
    public Member Doer(string needs)
    {
        var able = Here.Where(m => !m.Down).ToList();
        if (needs.StartsWith("mark:")) return Marks.Contains(needs[5..]) ? able.FirstOrDefault() : null;
        if (needs.StartsWith("door:")) { int n = int.Parse(needs[5..]); return able.Where(m => !m.Robot).OrderByDescending(m => Door(m)).FirstOrDefault(m => Door(m) >= n); }
        return needs switch
        {
            "" => able.FirstOrDefault(m => !m.Robot) ?? able.FirstOrDefault(),
            "person" => able.FirstOrDefault(m => !m.Robot),
            "robot" => able.FirstOrDefault(m => m.Robot),
            "recon" or "salvage" or "heavy" => able.FirstOrDefault(m => m.Robot && m.Bot.Role == needs),
            "gun" => able.FirstOrDefault(m => m.Gun is { Reach: false }),
            "patch" => able.FirstOrDefault(m => !m.Robot && m.Patches > 0),
            _ => able.FirstOrDefault(m => m.Gun?.Id == needs || m.Hand?.Id == needs),
        };
    }
    static int Door(Member m) => Mathf.Max(m.Gun?.Door ?? 0, m.Hand?.Door ?? 0);

    string Lacking(string needs) => needs is "robot" or "recon" or "salvage" or "heavy" ? AwayData.Line("needs_robot") : needs == "person" ? AwayData.Line("needs_person") : AwayData.Line("needs_tool");

    public List<Choice> Choices()
    {
        var list = new List<Choice>();
        if (Node == null) return list;
        foreach (var o in Node.Options)
        {
            bool met = Conditions.All(o.Requires, _s);
            var who = Doer(o.Needs);
            string hint = !met ? "Not as things stand" : who == null ? Lacking(o.Needs) : _s.Fill(o.Hint) + (o.Needs != "" && o.Needs != "person" ? $"{(o.Hint != "" ? ". " : "")}{who.Name} does it" : "");
            list.Add(new Choice(o, _s.Fill(o.Label), hint, met && who != null));
        }
        return list;
    }

    /// <summary>The Commander has chosen (or there was nothing to choose).</summary>
    public bool Pick(int index)
    {
        var choices = Choices();
        if (Stage is not (AwayStage.Prompt or AwayStage.Walk) || index < 0 || index >= choices.Count || !choices[index].Enabled) return false;
        var o = choices[index].Option;
        var who = Doer(o.Needs);
        if (!Node.Id.StartsWith("_")) Done.Add(Node.Id);
        Stage = AwayStage.Walk;
        Beat(o.Beats - 1);
        Say(o.Text.Replace("{who}", who?.Name ?? ""));
        if (o.Mark != "") Marks.Add(o.Mark);
        if (o.Spool != "" && who is { Robot: true }) who.Spool.Add(_s.Fill(o.Spool));
        if (who is { Robot: false } && (o.Seal > 0 || o.Hazard))
        {
            bool was = who.Breached;
            who.Seal = o.Hazard && Dice.Chance(who.Suit.Breach) ? 0 : Mathf.Max(0, who.Seal - o.Seal);
            if (!was && who.Breached) { Say(AwayData.Line("breach", who.Name)); Mend(who); }
        }
        if (o.Sacrifice && who is { Robot: true }) { who.Lost = true; RobotMemory.Lose(_s, who); }
        Take(o.Loot, who);
        if (o.Effects.Count > 0) Effects.Apply(_s, o.Effects);
        if (o.Fight != "") { StartFight(o.Fight); return true; }
        if (o.Leave) _leaving = true;
        else if (o.Goto != "" && Site.Rooms.FindIndex(r => r.Id == o.Goto) is >= 0 and var room) Enter(room);
        return true;
    }

    /// <summary>Out of a fight a tear is patched at once, if there is a patch.</summary>
    void Mend(Member m)
    {
        if (m.Patches <= 0) return;
        m.Patches--; m.Seal = (int)AwayData.Rule("patch_seal");
        Say(AwayData.Line("patched", m.Name));
    }

    void Take(IEnumerable<string> loot, Member first)
    {
        foreach (string item in loot)
        {
            int slots = Items.Get(item).Slots;
            var who = first is { Here: true } && first.Free >= slots ? first : Here.Where(m => !m.Down).OrderByDescending(m => m.Robot && m.Bot.Role == "salvage").FirstOrDefault(m => m.Free >= slots);
            if (who == null) { Say($"{Items.Get(item).Name}: nobody has a hand free for it. It stays."); continue; }
            who.Carry.Add(item);
            Say($"{who.Name} takes the {Items.Get(item).Name.ToLower()}.");
        }
    }

    /// <summary>The story's card has been answered where it was met. `next` = the card that follows it, if it is one of this place's.</summary>
    public void Answered(string card, int option, string next)
    {
        if (Site.Nodes.FirstOrDefault(n => n.Card == card) is { } node) Done.Add(node.Id);
        Card = next ?? "";
        Stage = AwayStage.Walk;
        Beat(1);
        if (!Site.After.TryGetValue($"{card}:{option}", out string then)) return;
        if (Site.Fight(then) != null) StartFight(then); else _forced = then;
    }

    public void StartFight(string id)
    {
        if (Site.Fight(id) is not { } def || Site.Room(def.Room) is not { } room) return;
        if (room != Room) { RoomIndex = Site.Rooms.IndexOf(room); Node = null; }
        Fight = new Skirmish(def, room, Here.Where(m => !m.Down).ToList(), Dice, def.Scouted != "" && Marks.Contains(def.Scouted));
        Fights++;
        Stage = AwayStage.Fight;
    }

    /// <summary>The fight is over, one way or another: wounds go home with the people who have them, and the day goes on.</summary>
    public void EndFight()
    {
        if (Fight is not { Over: true } k) return;
        foreach (var u in k.Units.Where(u => u.Ours))
        {
            var m = u.M;
            if (!m.Robot)
            {
                Wound(m, (u.HpMax - u.Hp) * AwayData.Rule("wound_health") - (m.HpMax - u.HpMax) * 0f);
                if (m.Down && m.Real != null) m.Real.Health = Mathf.Max(AwayData.Rule("floor_health"), Mathf.Min(m.Real.Health, AwayData.Rule("down_health")));
                m.HpMax = u.HpMax; m.Hp = Mathf.Max(1, u.Hp); // what was taken off has been counted: they stand up again with what is left
                // the story's own rooms need the Commander to the end: helped up, with what is left
                if (m.Down && m.Commander && Site.Kind == "story") { Say(AwayData.Line("stays", m.Name)); m.Down = false; }
                else if (m.Down) { Say(AwayData.Line("carried", m.Name)); m.Out = true; m.Down = false; }
            }
            else if (m.Down && k.Result == "driven") { m.Lost = true; RobotMemory.Lose(_s, m); }
        }
        foreach (var c in _s.Living.Where(c => Party.Any(m => m.Real == c))) c.Stress = Mathf.Clamp(c.Stress + AwayData.Rule(k.Result == "driven" ? "rout_stress" : "win_stress"), 0f, 100f);
        var (text, effects) = k.Def.Ends[k.Result];
        Say(text);
        if (effects.Count > 0) Effects.Apply(_s, effects);
        _s.Story.Flags.Add($"fight_{k.Def.Id}_{k.Result}");
        Log.AddRange(k.Log.TakeLast(1));
        Fight = null;
        Stage = AwayStage.Walk;
        if (k.Result == "driven" && Site.Kind != "story") _leaving = true;
    }

    /// <summary>Back on our lift: what was carried goes into the stores, the machines go on their hooks and are read out, and what did not come back is written off.</summary>
    public void Finish()
    {
        if (Stage == AwayStage.Over) return;
        foreach (var m in Party.Where(m => !m.Lost))
        {
            foreach (string item in m.Carry) { _s.Stow(item); Banked.Add(item); }
            m.Carry.Clear();
            RobotMemory.Dock(_s, Site, m);
            if (m.Real is { } c) { c.Fatigue = Mathf.Min(100f, c.Fatigue + 4f + Beats * 0.5f); TankSim.ClampNeeds(c); }
        }
        string loot = Banked.Count == 0 ? AwayData.Line("nothing") : string.Join(", ", Banked.GroupBy(i => i).Select(g => (g.Count() > 1 ? g.Count() + " x " : "") + Items.Get(g.Key).Name.ToLower()));
        string line = AwayData.Line("back").Replace("{used}", $"{AirUsed:0}").Replace("{loot}", loot);
        Say(line);
        _s.Say($"{Site.Name}: {line}");
        _s.Story.Flags.Add("away_been_" + Site.Id);
        Stage = AwayStage.Over;
        if (_s.Away.Run == this) _s.Away.Run = null;
    }
}
