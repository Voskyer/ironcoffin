using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>A line somebody can say down the pipe. Deck 1-3 = only from there, 0 = from anywhere.</summary>
public sealed class IntercomCall : StoryEntry
{
    public string Kind = "", Who = "", Reply = "";
    public int Deck;
    public static IntercomCall From(string file, Dict d) => new IntercomCall { Kind = Sv.S(d, "kind"), Who = Sv.S(d, "who"), Reply = Sv.S(d, "reply"), Deck = Sv.I(d, "deck") }.Read<IntercomCall>(file, d);
}

/// <summary>One exchange that was heard: who called from which deck (0-2), what they said, what the Commander said back.</summary>
public sealed record Exchange(int Deck, CrewMember Who, string Text, string Reply, string Kind, int Day, int Watch);

/// <summary>The voice pipes between the decks. The Commander can call any deck and somebody there answers; the decks call by themselves when
/// something is wrong (each warning once a day) or, on a dull day, for no reason. It chooses its words without the simulation's dice.</summary>
public sealed class Intercom
{
    public const string Dir = "res://data/intercom/";
    /// <summary>What a deck calls about unasked, most urgent first.</summary>
    public static readonly string[] Warnings = { "hit", "core", "contact", "hurt", "hatch", "range", "walk", "halt" };
    public static readonly string[] Kinds = Warnings.Concat(new[] { "checkin", "banter" }).ToArray();
    public const float CoreAt = 70f, HitAt = 6f, HurtAt = 35f, HatchRange = 45f;
    const int Kept = 7;

    public static readonly List<string> Errors = new();
    static List<IntercomCall> _all;
    static string[] _empty;
    public static List<IntercomCall> All => _all ??= DataFile.List(Dir, "calls", Errors).Select(e => IntercomCall.From(e.file, e.entry)).ToList();
    static string[] Empty => _empty ??= DataFile.Files(Dir, Errors).Select(f => DataFile.Strings(f.root, "empty")).FirstOrDefault(l => l.Length > 0) ?? new[] { "..." };

    public readonly List<Exchange> Log = new();
    readonly TankSim _sim;
    readonly HashSet<string> _said = new(), _today = new();
    int _count;
    float _hull;
    bool _walking;

    public Intercom(TankSim sim) { _sim = sim; _hull = sim.Hull; }

    /// <summary>Decks (0-2) that have already had their word with the Commander today.</summary>
    public bool Heard(int deck) => _today.Contains("deck" + deck);
    /// <summary>Who could pick up on a deck.</summary>
    public List<CrewMember> On(int deck) => _sim.Living.Where(c => !c.IsCommander && Rooms.Main(c.Deck) == deck).ToList();

    public void NewDay() { _today.Clear(); _hull = _sim.Hull; }

    /// <summary>The Commander presses the key for a deck. The first call of the day to each deck steadies the people on it a little.</summary>
    public Exchange Call(int deck)
    {
        var there = On(deck);
        if (there.Count == 0) return File(new Exchange(deck, null, Empty[Draw(Empty.Length)], "", "empty", _sim.Day, _sim.Watch));
        var said = Say(deck, "checkin") ?? new Exchange(deck, there[0], "...", "", "checkin", _sim.Day, _sim.Watch);
        if (_today.Add("deck" + deck)) foreach (var c in there) TankSim.Mood(c, trust: 1f, stress: -2f);
        return File(said);
    }

    /// <summary>What is wrong right now, worst first.</summary>
    public IEnumerable<string> Trouble()
    {
        var s = _sim;
        bool now = s.March.Walking(s);
        if (_hull - s.Hull >= HitAt) yield return "hit";
        if (s.GaugeHeat >= CoreAt) yield return "core";
        if (s.Threat.Active && s.RadarOnline) yield return "contact";
        if (s.Living.Any(c => c.Health < HurtAt)) yield return "hurt";
        if (s.Threat.Active && s.Threat.Distance < HatchRange) yield return "hatch";
        if (s.OnRange) yield return "range";
        if (now && !_walking) yield return "walk";
        if (!now && _walking) yield return "halt";
    }

    /// <summary>After every watch: does one of the other decks have something to say? At most one call at a time; null = the pipe stays quiet.</summary>
    public Exchange Listen(int viewed)
    {
        Exchange call = null;
        foreach (string kind in Trouble().ToList())
        {
            if (_today.Contains(kind)) continue;
            foreach (int deck in Decks(viewed)) if ((call = Say(deck, kind)) != null) break;
            if (call == null) continue;
            _today.Add(kind);
            break;
        }
        // a dull watch: now and then somebody calls through for the company
        if (call == null && !_sim.SilentRunning && !_sim.Threat.Active && !_today.Contains("banter") && Draw(100) < 40)
            foreach (int deck in Decks(viewed)) if ((call = Say(deck, "banter")) != null) { _today.Add("banter"); break; }
        _hull = _sim.Hull;
        _walking = _sim.March.Walking(_sim);
        return call == null ? null : File(call);
    }

    /// <summary>The decks that are not on screen, starting somewhere different each time.</summary>
    IEnumerable<int> Decks(int viewed)
    {
        int first = Draw(3);
        return Enumerable.Range(0, 3).Select(i => (first + i) % 3).Where(d => d != viewed);
    }

    /// <summary>The best line of a kind that somebody on that deck could say; nothing comes round again until the rest has been heard.</summary>
    Exchange Say(int deck, string kind)
    {
        var fits = new List<(IntercomCall line, CrewMember who)>();
        foreach (var line in All.Where(l => l.Kind == kind && (l.Deck == 0 || l.Deck == deck + 1)))
            foreach (var c in On(deck).Where(c => line.Who == "" || line.Who == c.Id))
                if (_sim.Day >= line.DayFrom && _sim.Day <= line.DayTo && Conditions.All(line.Requires, _sim, c) && !line.Muted(_sim)) fits.Add((line, c));
        if (fits.Count == 0) return null;
        if (fits.All(f => _said.Contains(f.line.Id))) foreach (var f in fits) _said.Remove(f.line.Id);
        fits = fits.Where(f => !_said.Contains(f.line.Id)).ToList();
        int roll = Draw(Mathf.CeilToInt(fits.Sum(f => f.line.Weight) * 10f));
        var pick = fits[^1];
        foreach (var f in fits) { roll -= Mathf.CeilToInt(f.line.Weight * 10f); if (roll < 0) { pick = f; break; } }
        _said.Add(pick.line.Id);
        return new Exchange(deck, pick.who, _sim.Fill(pick.line.Text, pick.who), _sim.Fill(pick.line.Reply, pick.who), kind, _sim.Day, _sim.Watch);
    }

    Exchange File(Exchange e)
    {
        Log.Add(e);
        if (Log.Count > Kept) Log.RemoveAt(0);
        return e;
    }

    int Draw(int n) => March.Mix(_sim.March.RunSeed, "pipe", ++_count) / 7 % Mathf.Max(1, n);

    public Dict Capture() => new()
    {
        ["said"] = Sv.Strings(_said.OrderBy(x => x, System.StringComparer.Ordinal)), ["today"] = Sv.Strings(_today.OrderBy(x => x, System.StringComparer.Ordinal)), ["count"] = _count, ["hull"] = _hull, ["walking"] = _walking,
        ["log"] = new Godot.Collections.Array(Log.Select(e => (Variant)new Dict { ["deck"] = e.Deck, ["who"] = e.Who?.Id ?? "", ["text"] = e.Text, ["reply"] = e.Reply, ["kind"] = e.Kind, ["day"] = e.Day, ["watch"] = e.Watch })),
    };

    public void Restore(Dict d, System.Func<string, CrewMember> who)
    {
        _said.Clear(); _said.UnionWith(Sv.Strings(d, "said"));
        _today.Clear(); _today.UnionWith(Sv.Strings(d, "today"));
        _count = Sv.I(d, "count"); _hull = Sv.F(d, "hull", 100f); _walking = Sv.B(d, "walking");
        Log.Clear();
        Log.AddRange(DataFile.Objects(d, "log").Select(e => new Exchange(Sv.I(e, "deck"), who(Sv.S(e, "who")), Sv.S(e, "text"), Sv.S(e, "reply"), Sv.S(e, "kind"), Sv.I(e, "day"), Sv.I(e, "watch"))));
    }
}
