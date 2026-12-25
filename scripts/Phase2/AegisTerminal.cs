using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

public enum OrderReply { Obey, Defy, Defer }

/// <summary>A.E.G.I.S., the Command terminal. Each morning it delivers yesterday's consequences, prints one order (Obey / Defy / Defer)
/// and carries broadcasts from crew abandoned at the hatch. Every order is data: see res://data/aegis/.</summary>
public sealed partial class AegisTerminal
{
    public const string Name = "A.E.G.I.S.";
    public const float DeferCost = 4f;
    public Directive Pending { get; private set; }
    /// <summary>How many times the open order has been put off.</summary>
    public int Deferrals { get; private set; }
    public string MorningComms { get; private set; } = "";
    /// <summary>What Command has to say this morning besides the order: consequences, Steward notices, milestones.</summary>
    public readonly List<string> Traffic = new();
    public int Obeyed, Defied, Deferred;
    /// <summary>How today's directive was answered (null until answered). The crew react to it at breakfast.</summary>
    public OrderReply? LastReply { get; private set; }
    /// <summary>Order ids to send first, in this order (tests).</summary>
    public readonly Queue<string> Script = new();
    /// <summary>False = no orders from the pool, no scheduled events (tests).</summary>
    public bool Live = true;

    readonly TankSim _sim;
    readonly HashSet<string> _used = new();
    int _commsLine;
    bool _deferredToday;

    public AegisTerminal(TankSim sim) { _sim = sim; sim.LastReply = () => LastReply; }

    /// <summary>Morning: settle what is due, let the Stewards act, pick today's directive (a deferred one comes back) and the comms distortion.</summary>
    public void BeginDay()
    {
        LastReply = null;
        Traffic.Clear();
        if (Live) DeliverDue();
        if (_sim.Dark) Pending = null;
        Traffic.AddRange(_sim.StewardMorning());
        if (Live) CheckEndings();
        if (_sim.MissionMorning() is { Length: > 0 } mission) Traffic.Add(mission);
        if (_sim.IssueUniforms() is { Length: > 0 } kit) Traffic.Add(kit);
        if (_sim.Day > 1 && _sim.Lift.Notice is { Length: > 0 } lift) Traffic.Add(lift);
        if (Pending == null) { Deferrals = 0; Pending = Next(); }
        MorningComms = "";
        if (_sim.Lost.ToList() is not { Count: > 0 } lost) return;
        var who = lost[_commsLine % lost.Count];
        _sim.Story.LostId = who.Id;
        MorningComms = $"[{who.Name.ToUpper()} // ABANDONED] {Distort(_sim.Fill(CrewVoices.Abandoned(who.Id, _sim.Day, _commsLine)))}";
        foreach (var h in _sim.Living) TankSim.Mood(h, stress: 3f);
        _commsLine++;
    }

    void DeliverDue()
    {
        var today = _sim.Story.Due.Where(d => d.day <= _sim.Day && StoryData.Event(d.id) is { When: "morning" }).ToList();
        foreach (var due in today)
        {
            _sim.Story.Due.Remove(due);
            var e = StoryData.Event(due.id);
            if (!Conditions.All(e.Requires, _sim) || e.Muted(_sim) || _sim.Dark && Silence.Printed(e.Text)) continue;
            Traffic.Add($"{_sim.Fill(e.Title)}: {_sim.Fill(e.Text)}");
            _used.Add(e.Id);
            Effects.Apply(_sim, e.Effects);
        }
    }

    void CheckEndings()
    {
        foreach (var e in StoryData.Endings.Where(e => !_sim.Story.Has("end_" + e.Id) && e.Fits(_sim)))
        {
            _sim.Story.Flags.Add("end_" + e.Id);
            _sim.FileRecord("OUTCOME", e.Id, Lore.Designation, e.Title, e.Text, e.Claim, e.Note);
            Traffic.Add(_sim.Fill(e.Text));
        }
    }

    Directive Next()
    {
        if (_sim.Dark) return null;
        while (Script.Count > 0) if (Take(StoryData.Order(Script.Dequeue())) is { } scripted) return scripted;
        if (!Live) return null;
        foreach (var due in _sim.Story.Due.Where(d => d.day <= _sim.Day && StoryData.Order(d.id) is { } o && Conditions.All(o.Waits, _sim)).OrderBy(d => d.day).ToList())
        {
            _sim.Story.Due.Remove(due);
            var o = StoryData.Order(due.id);
            if (_used.Contains(o.Id) && !o.Repeat) continue; // already sent from the pool
            if (Conditions.All(o.Requires, _sim)) return Take(o);
        }
        var open = StoryData.Orders.Where(o => !o.FollowUp && !_used.Contains(o.Id) && o.Fits(_sim)).ToList();
        return Take(open.Where(o => o.FixedDay > 0 && o.FixedDay <= _sim.Day).MinBy(o => o.FixedDay) ?? StoryData.Pick(_sim, open.Where(o => o.FixedDay == 0)));
    }

    Directive Take(Directive o) { if (o != null) _used.Add(o.Id); return o; }

    public bool CanDefer => Pending != null && Deferrals == 0;

    public void Answer(OrderReply reply)
    {
        if (Pending == null || (reply == OrderReply.Defer && !CanDefer)) return;
        var d = Pending;
        LastReply = reply;
        var story = _sim.Story;
        var option = reply switch { OrderReply.Obey => d.Obey, OrderReply.Defy => d.Defy, _ => d.Defer };
        string said = _sim.Fill(option.Text), verb = reply switch { OrderReply.Obey => "OBEYED", OrderReply.Defy => "DEFIED", _ => "DEFERRED" };
        if (reply == OrderReply.Defer)
        {
            Deferrals++; Deferred++;
            story.Flags.Add("deferred_" + d.FlagName);
            _sim.Compliance -= DeferCost;
            _deferredToday = true; // the order stays pending; the terminal closes for today
            _sim.Say($"{Name} ORDER {d.Code}: DEFERRED. It will be re-transmitted tomorrow. {said}");
        }
        else
        {
            if (reply == OrderReply.Obey) Obeyed++; else Defied++;
            story.Flags.Add(verb.ToLowerInvariant() + "_" + d.FlagName);
            if (!option.Effects.ContainsKey("alignment")) _sim.ShiftAlignment(reply == OrderReply.Obey ? 5f : -5f);
            _sim.FileRecord("ORDER", d.Id, $"{Name} ORDER {d.Code}", d.Title, d.Body, "", $"You {verb}. {said}");
            Pending = null;
            _sim.Say($"{Name} ORDER {d.Code}: {verb}. {said}");
        }
        Effects.Apply(_sim, option.Effects);
        _sim.Compliance = Mathf.Clamp(_sim.Compliance, 0f, 100f);
    }

    /// <summary>True while today's directive still needs an answer at the morning terminal.</summary>
    public bool AwaitingReply => Pending != null && !_deferredToday;
    public void EndMorning() => _deferredToday = false;

    /// <summary>Maybe raise a live abandoned-crew broadcast during a watch.</summary>
    public GameEvent MaybeBroadcast(float chance)
    {
        var lost = _sim.Lost.ToList();
        if (lost.Count == 0 || _sim.Roll() >= chance) return null;
        var who = lost[(int)(_sim.Roll() * lost.Count) % lost.Count];
        _sim.Story.LostId = who.Id;
        var e = StoryData.Pick(_sim, StoryData.Events.Where(e => e.When == "broadcast" && e.Fits(_sim)));
        if (e == null) return null;
        _sim.Overnight.Add("broadcast");
        return StoryData.Card(_sim, e, "broadcast", Distort(_sim.Fill(CrewVoices.Abandoned(who.Id, _sim.Day, (int)(_sim.Roll() * 97)))));
    }

    /// <summary>The story card for today's watches, if any: something scheduled first, otherwise perhaps an ambient one.</summary>
    public GameEvent WatchStory(float chance)
    {
        if (!Live) return null;
        foreach (var due in _sim.Story.Due.Where(d => d.day <= _sim.Day && StoryData.Event(d.id) is { When: "watch" } e && Conditions.All(e.Waits, _sim)).OrderBy(d => d.day).ToList())
        {
            _sim.Story.Due.Remove(due);
            var e = StoryData.Event(due.id);
            _used.Add(e.Id);
            if (Conditions.All(e.Requires, _sim) && !e.Muted(_sim)) return StoryData.Card(_sim, e);
        }
        if (_sim.Roll() >= chance) return null;
        var pick = StoryData.Pick(_sim, StoryData.Events.Where(e => e.Ambient && e.When == "watch" && !_used.Contains(e.Id) && e.Fits(_sim)));
        if (pick == null) return null;
        if (!pick.Repeat) _used.Add(pick.Id);
        return StoryData.Card(_sim, pick);
    }

    /// <summary>How this run would be remembered if it ended now.</summary>
    public string Epilogue()
    {
        var end = StoryData.Endings.FirstOrDefault(e => e.Id == _sim.FinaleId) ?? StoryData.Endings.LastOrDefault(e => _sim.Story.Has("end_" + e.Id));
        return end == null ? "" : _sim.Fill(end.Epilogue);
    }

    static string Distort(string s)
    {
        var chars = s.ToCharArray();
        for (int i = 3; i < chars.Length; i += 11) if (char.IsLetter(chars[i])) chars[i] = '#';
        return new string(chars);
    }
}
