using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>The three ways of finding out about a stranger, and what one of them can say.</summary>
public enum Probe { Scan, Stress, Notes }
public enum Sign { Green, Amber, Red }
/// <summary>Where somebody is: never met, waiting behind the bars of 3-D, living aboard, sent on their way, gone after doing harm.</summary>
public enum Berth { None, Waiting, Aboard, Away, Betrayed }

/// <summary>People met below who want to come aboard, and what the crew can find out first (v0.31). What somebody is (sane, fractured, a liability,
/// a saboteur) is fixed for a run by its map seed and never shown: a scan, an hour in the simulator and a talk give a sign each, and every sign can
/// be wrong. The odds are in Chances; no sign ever proves anything. What they are comes out some nights later, on a card (`truth_&lt;what&gt;`).
/// Words, truths and gifts: data/lab/recruits.json. Whoever is aboard eats a plate and a cup a day.</summary>
public sealed class Vetting
{
    public const string Rig = "scan", Sane = "sane", Fractured = "fractured", Liability = "liability", Saboteur = "saboteur";
    public static readonly string[] Truths = { Sane, Fractured, Liability, Saboteur };
    /// <summary>For the checks and the screenshots: everybody met is this, if they can be.</summary>
    public static string Force;
    /// <summary>Out of a hundred: how often each kind of person shows green, amber and (the rest) red. The three probes see different things.</summary>
    static readonly Dictionary<(string, Probe), (int green, int amber)> Chances = new()
    {
        [(Sane, Probe.Scan)] = (65, 25), [(Sane, Probe.Stress)] = (60, 30), [(Sane, Probe.Notes)] = (65, 27),
        [(Fractured, Probe.Scan)] = (15, 50), [(Fractured, Probe.Stress)] = (25, 40), [(Fractured, Probe.Notes)] = (30, 50),
        [(Liability, Probe.Scan)] = (55, 35), [(Liability, Probe.Stress)] = (15, 45), [(Liability, Probe.Notes)] = (30, 45),
        [(Saboteur, Probe.Scan)] = (40, 35), [(Saboteur, Probe.Stress)] = (45, 30), [(Saboteur, Probe.Notes)] = (25, 40),
    };

    sealed class State
    {
        public Berth At;
        public int Since;                                    // the day they came to the door, or were let in
        public readonly Dictionary<Probe, Sign> Signs = new();
        public bool Doubted, Told;                           // let in under watch; what they are has come out
    }

    readonly TankSim _s;
    readonly Dictionary<string, State> _all = new();
    public Vetting(TankSim s) => _s = s;
    State Of(string id) => _all.TryGetValue(id, out var st) ? st : _all[id] = new State();

    /// <summary>The probe somebody has been told to get on with, or null: one at a time.</summary>
    public Probe? Running { get; private set; }

    public Berth At(string id) => Of(id).At;
    public bool Doubted(string id) => Of(id).Doubted;
    public Sign? Read(string id, Probe p) => Of(id).Signs.TryGetValue(p, out var g) ? g : null;
    public Recruit Waiting => LabData.Recruits.FirstOrDefault(r => At(r.Id) == Berth.Waiting);
    public IEnumerable<Recruit> Aboard => LabData.Recruits.Where(r => At(r.Id) == Berth.Aboard);
    /// <summary>A plate and a cup for each of them, behind the bars or not.</summary>
    public float Plates => _all.Values.Count(st => st.At is Berth.Waiting or Berth.Aboard);

    static int Mix(int seed, string text)
    {
        uint h = 2166136261u ^ (uint)seed;
        foreach (char c in text) h = (h ^ c) * 16777619u;
        h ^= h >> 13; h *= 0x5bd1e995u; h ^= h >> 15;
        return (int)(h % 10000u);
    }

    /// <summary>What they really are. The game never says so before their own card does.</summary>
    public string Truth(string id)
    {
        var r = LabData.Person(id);
        return Force != null && r.Truths.Contains(Force) ? Force : r.Truths[Mix(_s.March.RunSeed, id) % r.Truths.Length];
    }

    // ---------- the door ----------
    /// <summary>After breakfast: somebody is standing at the foot of the lift. One at a time, on the mission they belong to, from its second day.</summary>
    public GameEvent Morning()
    {
        if (!_s.Lab.Open || Waiting != null || !_s.Lift.Fixed || _s.March.Mission is not { } m || _s.March.Detour > 0) return null;
        if (LabData.Recruits.FirstOrDefault(r => r.Mission == m.Id && At(r.Id) == Berth.None) is not { } who) return null;
        if (_all.Values.Any(st => st.At is not Berth.None && st.Since >= _s.Day - 1)) return null; // never two mornings running
        return Meet(who);
    }

    public GameEvent Meet(Recruit who)
    {
        var card = new GameEvent { Kind = "door", Title = Sv.S(who.Words, "title"), Body = _s.Fill(Sv.S(who.Words, "meet")), ShowOutcome = true };
        card.Add(LabData.Line("let_up"), () => { _s.Lift.Ride(); Place(who.Id, Berth.Waiting); return _s.Fill(Sv.S(who.Words, "waiting")); }, _s.Lift.Fixed ? LabData.Line("let_up_hint") : CargoLift.Blocked, _s.Lift.Fixed);
        card.Add(LabData.Line("feed_off"), () => { _s.Rations = Mathf.Max(0f, _s.Rations - 1f); Place(who.Id, Berth.Away); return _s.Fill(Sv.S(who.Words, "away")); }, LabData.Line("feed_off_hint"), _s.Rations >= 1f);
        card.Add(LabData.Line("no_answer"), () =>
        {
            Place(who.Id, Berth.Away);
            foreach (var c in _s.Living.Where(c => c.Belief is "Every life counts" or "Nobody gets left behind")) TankSim.Mood(c, stress: 3f, trust: -2f);
            return _s.Fill(Sv.S(who.Words, "ignored"));
        }, LabData.Line("no_answer_hint"));
        return Council.Weigh(_s, card, RoadVoice.List(who.Words));
    }

    void Place(string id, Berth where)
    {
        var st = Of(id);
        st.At = where; st.Since = _s.Day;
        if (where != Berth.Waiting) Running = null;
        var f = _s.Story.Flags;
        f.Add("recruit_seen"); f.Add($"recruit_{id}_met");
        foreach (string end in new[] { "aboard", "left", "betrayed" }) f.Remove($"recruit_{id}_{end}");
        if (where is Berth.Aboard) f.Add($"recruit_{id}_aboard");
        if (where is Berth.Away) f.Add($"recruit_{id}_left");
        if (where is Berth.Betrayed) f.Add($"recruit_{id}_betrayed");
    }

    // ---------- finding out ----------
    public string NoProbe(Probe p)
    {
        if (Waiting is not { } who) return LabData.Line("nobody");
        if (Read(who.Id, p) != null) return LabData.Line("probed");
        if (Running != null) return LabData.Line("probing");
        if (p == Probe.Notes && Doctor == null) return LabData.Line("no_doctor");
        return "";
    }
    /// <summary>Whoever does the talking. The medic will do, though he likes everybody.</summary>
    public CrewMember Doctor => _s.Living.FirstOrDefault(c => c.Id == "ashdown") ?? _s.Living.FirstOrDefault(c => c.Id == "tanaka");

    /// <summary>Scan and stress run take a watch with somebody at the rig or in a pod. A talk is done over a cup of something, now.</summary>
    public bool Begin(Probe p)
    {
        if (NoProbe(p) != "") return false;
        if (p == Probe.Notes) Settle(Waiting, p); else Running = p;
        return true;
    }

    public float RigNeed => Running == Probe.Scan && _s.Lab.Open && !_s.SilentRunning && !_s.Threat.Active ? 61f : 0f;
    public bool WantsPod => Running == Probe.Stress && Waiting != null;

    public void Watch()
    {
        if (Running is not { } p || Waiting is not { } who || _s.SilentRunning || !_s.Staffed(p == Probe.Scan ? Rig : SimBay.Id)) return;
        Settle(who, p);
        Running = null;
        _s.Say(LabData.Line("probe_done").Replace("%WHO%", who.Name).Replace("%PROBE%", LabData.Line("probe_" + p)));
    }

    /// <summary>The reading is fixed with the run, so loading a save never gives another one.</summary>
    void Settle(Recruit who, Probe p)
    {
        var (green, amber) = Chances[(Truth(who.Id), p)];
        int n = Mix(_s.March.RunSeed, $"{who.Id}/{p}") % 100;
        Of(who.Id).Signs[p] = n < green ? Sign.Green : n < green + amber ? Sign.Amber : Sign.Red;
    }

    public string Words(string id, Probe p) => Read(id, p) is { } g ? Sv.S(Sv.D(LabData.Person(id).Words, p.ToString().ToLowerInvariant()), g.ToString().ToLowerInvariant()) : "";

    /// <summary>What Ashdown makes of the signs so far. She never says she is sure.</summary>
    public string Advice(string id)
    {
        var signs = Of(id).Signs.Values.ToList();
        if (signs.Count == 0) return LabData.Line("advice_none");
        int bad = signs.Sum(g => (int)g);
        return LabData.Line(signs.Count == 1 ? "advice_one" : bad <= 1 ? "advice_good" : bad >= signs.Count + 1 ? "advice_bad" : "advice_split");
    }

    // ---------- the Commander decides ----------
    /// <summary>clear = one of us; doubt = aboard, never alone; away = food and the lift down.</summary>
    public bool Decide(string how)
    {
        if (Waiting is not { } who) return false;
        var st = Of(who.Id);
        var f = _s.Story.Flags;
        if (st.Signs.Count > 0) f.Add("vetted_" + who.Id);
        f.Add((how == "clear" ? "cleared_" : how == "doubt" ? "doubted_" : "turned_") + who.Id);
        st.Doubted = how == "doubt";
        Place(who.Id, how == "away" ? Berth.Away : Berth.Aboard);
        if (how == "away") { _s.Rations = Mathf.Max(0f, _s.Rations - 1f); _s.Lift.Ride(); }
        string advice = Advice(who.Id);
        bool heard = advice == LabData.Line("advice_bad") ? how != "clear" : advice != LabData.Line("advice_good") || how != "away";
        if (st.Signs.Count > 1 && _s.Living.FirstOrDefault(c => c.Id == "ashdown") is { } doctor) TankSim.Mood(doctor, trust: heard ? 3f : -3f);
        _s.FileRecord("LOG", "recruit_" + who.Id, LabData.Line("file_source"), who.Name.ToUpperInvariant(), Report(who.Id), LabData.Line("file_claim"), LabData.Line("file_" + how));
        _s.Say(LabData.Line("say_" + how).Replace("%WHO%", who.Name));
        return true;
    }

    string Report(string id)
    {
        var lines = Enum.GetValues<Probe>().Where(p => Read(id, p) != null).Select(p => $"{LabData.Line("probe_" + p)}: {Read(id, p).ToString().ToUpperInvariant()}. {Words(id, p)}").ToList();
        return lines.Count == 0 ? LabData.Line("file_blind") : string.Join("\n", lines);
    }

    // ---------- nights ----------
    /// <summary>Lights out: whoever is aboard does something useful, half as much with somebody at their shoulder; after three nights what they are comes out.</summary>
    public void Night()
    {
        if (Waiting is { } idle && _s.Day - Of(idle.Id).Since >= 4) { Place(idle.Id, Berth.Away); _s.Say(LabData.Line("gave_up").Replace("%WHO%", idle.Name)); }
        foreach (var r in Aboard.ToList())
        {
            var st = Of(r.Id);
            if (!st.Doubted || (_s.Day - st.Since) % 2 == 0) { Effects.Apply(_s, r.Boon); _s.Say(r.BoonLine); }
            if (st.Told || _s.Day - st.Since < 3) continue;
            st.Told = true;
            _s.Story.Schedule($"rec_{r.Id}_{Truth(r.Id)}", _s.Day + 1);
        }
    }

    /// <summary>For cards ("recruit": {"wren": "betrayed"}): somebody goes.</summary>
    public void Send(string id, string where)
    {
        if (LabData.Person(id) == null || At(id) != Berth.Aboard && where != "aboard") return;
        Place(id, where switch { "aboard" => Berth.Aboard, "betrayed" => Berth.Betrayed, _ => Berth.Away });
    }

    public Dict Capture()
    {
        var d = new Dict { ["running"] = Running?.ToString() ?? "" };
        foreach (var (id, st) in _all.Where(a => a.Value.At != Berth.None))
        {
            var signs = new Dict();
            foreach (var (p, g) in st.Signs) signs[p.ToString()] = (int)g;
            d[id] = new Dict { ["at"] = (int)st.At, ["since"] = st.Since, ["doubted"] = st.Doubted, ["told"] = st.Told, ["signs"] = signs };
        }
        return d;
    }

    public void Restore(Dict d)
    {
        _all.Clear();
        Running = Enum.TryParse<Probe>(Sv.S(d, "running"), out var p) ? p : null;
        foreach (var r in LabData.Recruits.Where(r => d.ContainsKey(r.Id)))
        {
            var v = Sv.D(d, r.Id);
            var st = Of(r.Id);
            st.At = (Berth)Sv.I(v, "at"); st.Since = Sv.I(v, "since"); st.Doubted = Sv.B(v, "doubted"); st.Told = Sv.B(v, "told");
            foreach (var (k, g) in Sv.D(v, "signs")) if (Enum.TryParse<Probe>(k.AsString(), out var kind)) st.Signs[kind] = (Sign)g.AsInt32();
        }
    }
}
