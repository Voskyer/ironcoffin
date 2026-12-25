using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;

namespace IronCoffin.Tests.Soak;

/// <summary>Plays one run through the real scene the way a person of some skill would: answers the terminal and the table, sets a road, uses
/// the care sheet, opens doors that are ready, mends the lift, works the guns when the clock stops, hides when the racks are empty.
/// It never gives itself anything. What it sees on the way goes into the SoakLog.</summary>
public sealed class SoakPilot
{
    public readonly SoakLog Log;
    /// <summary>Stop flying when this says so. Only asked where the game could be saved.</summary>
    public Func<SoakPilot, bool> Until;
    public TankScene Tank => _t;
    readonly TankScene _t;
    readonly TankSim _s;
    readonly DayCycle _c;
    readonly Tier _tier;
    readonly Stance _stance;
    readonly Random _whim;
    readonly HashSet<string> _doneToday = new();
    readonly HashSet<string> _dead = new();
    GameEvent _seen;
    int _day, _story, _idleDays;
    string _progress = "";
    /// <summary>What this run is meant to try (the big soak), or null: then every card is answered as it always was.</summary>
    SoakCase _plan;

    public SoakPilot(TankScene t, int seed, Tier tier, Stance stance)
    {
        (_t, _s, _c, _tier, _stance) = (t, t.Sim, t.Cycle, tier, stance);
        _whim = new Random(seed);
        Log = new SoakLog { Seed = seed, Tier = tier, Stance = stance };
        t.Cycle.WatchDelay = 0f;
        t.SkipMercy = run => { Log.Reach("rescue", _s.Day); return MercyPilot.Play(run, tier, Log); };
        t.Lost += why => Log.Why = why.Split('\n')[0];
        _s.Logged += Heard;
        t.Opening?.Skip();
    }

    void Heard(string line)
    {
        if (line.Contains("NOT ENOUGH FOOD")) Log.Add("food_cut");
        if (line.Contains("NOT ENOUGH WATER")) Log.Add("water_cut");
        if (line.StartsWith("HULL IMPACT")) Log.Add("impact");
        if (line.StartsWith("CONTAINMENT BREACH")) Log.Add("breach");
        if (line.Contains("forced the galley")) Log.Add("theft");
        if (line.Contains("OVER QUOTA")) Log.Add("over_quota");
    }

    /// <summary>A run of the big soak: the bench, the cage, the menu and the parties on foot are played as well, and the plan answers the cards it is about.</summary>
    public void Fly(SoakCase plan, int days, int tours)
    {
        _plan = plan;
        SoakTrips.Hook(_s);
        Fly(days, tours);
        Log.Close(_s, plan);
    }

    public void Fly(int days, int tours)
    {
        int spins = 0;
        Mark();
        while (_c.Phase != DayPhase.GameOver && _s.Day <= days && _s.March.Tour < tours)
        {
            if (_s.Day != _day) { Mark(); spins = 0; }
            if (Until != null && _c.CanSave && _c.Phase == DayPhase.Planning && Until(this)) break;
            if (++spins > 80000) { Log.End = "hung"; Log.Why = $"{_c.Phase}: {_c.Current?.Title ?? _s.March.Status(_s)}"; break; }
            Step();
        }
        Mark(last: true);
        Log.Days = _s.Day;
        if (_c.Phase == DayPhase.GameOver) Log.End = "lost";
        else if (_s.March.Tour >= tours) Log.End = "tours";
        _s.Logged -= Heard;
    }

    /// <summary>A new day (or the end): write the row, note who died and what was reached, and whether anything has moved since yesterday.</summary>
    void Mark(bool last = false)
    {
        if (!last || _day != _s.Day) Log.Snap(_s, _story);
        _day = _s.Day; _story = 0;
        _doneToday.Clear();
        foreach (var c in _s.Humans.Where(c => c.IsDead && _dead.Add(c.Id)))
            Log.Deaths.Add($"{c.Id} day {_s.Day} {(c.Thirst >= 70f ? "thirst" : c.Hunger >= 70f ? "hunger" : _s.Heat >= 85f ? "core" : "hurt")}");
        var m = _s.March;
        for (int i = 1; i <= m.Done.Count; i++) Log.Reach("mission_" + i, _s.Day);
        foreach (var d in TankLayout.Doors) if (Rooms.Open(_s, d.id)) Log.Reach("door_" + d.id, _s.Day);
        if (_s.Lift.Fixed) Log.Reach("lift", _s.Day);
        if (Log.Ending == "" && _s.FinaleId != "") { Log.Ending = _s.FinaleId; Log.EndingHull = _s.Hull; Log.Reach("ending", _s.Day); }
        Log.Reach("layer_" + _s.March.Layer, _s.Day);
        if (_s.StewardsKnown) Log.Reach("stewards", _s.Day);
        if (_s.Story.Stage >= StewardStage.Interfering) Log.Reach("interfering", _s.Day);
        if (_s.Story.Stage >= StewardStage.Lockdown) Log.Reach("rogue", _s.Day);
        string now = $"{m.Done.Count}/{m.Km}/{m.At}/{m.OnTarget}/{m.Detour}/{_s.Lift.Stage}/{_s.Lift.Worked}/{m.Delay}";
        _idleDays = now == _progress ? _idleDays + 1 : 0;
        _progress = now;
        if (_idleDays > Log.Stalled) { Log.Stalled = _idleDays; Log.StalledAt = $"day {_s.Day}: {m.Status(_s)}{(m.HasMission ? "" : ", no mission")}"; }
    }

    void Step()
    {
        if (_plan != null) SoakTrips.Settle(_s, _tier, Log);
        if (_s.SilentRunning && !_s.Threat.Active && _c.Phase is DayPhase.Planning or DayPhase.Resolving) _s.SetSilentRunning(false); // nothing to hide from: walk
        switch (_c.Phase)
        {
            case DayPhase.Morning:
                if (_t.Aegis.AwaitingReply) { _t.Aegis.Answer(Reply()); Log.Add("orders"); }
                _c.CloseTerminal();
                break;
            case DayPhase.Briefing:
                while (_c.Briefing.Current is { } line) _c.Briefing.Answer(line, _tier == Tier.Novice ? _whim.Next(line.Options.Count) : 0);
                _c.EndBriefing();
                break;
            case DayPhase.Event:
                var card = _c.Current;
                if (card != _seen)
                {
                    _seen = card;
                    Log.Add("card_" + card.Kind);
                    if (card.Kind == "story") _story++;
                }
                _c.Choose(Pick(card));
                break;
            case DayPhase.Action:
                Fight();
                if (_c.Phase == DayPhase.Action && !_c.CarryOn()) _t.Tick(0.1);
                break;
            case DayPhase.Planning or DayPhase.Opening when _s.March.HasMission && !_s.March.Underway && !_s.March.OnTarget && _s.March.Detour == 0:
                if (!_t.RouteOpen) _t.ToggleRoute();
                _t.TakeRoad(_tier != Tier.Novice);
                if (!_t.CommitRoad()) { Log.Add("road_refused"); _t.Tick(0.1); }
                break;
            case DayPhase.Planning:
                if (!Chore()) _t.EndDay();
                break;
            default:
                _t.Tick(0.1);
                break;
        }
    }

    OrderReply Reply() => _stance switch
    {
        Stance.Loyal => OrderReply.Obey, Stance.Defiant => OrderReply.Defy, _ => _s.Day % 2 == 0 ? OrderReply.Obey : OrderReply.Defy,
    };

    // ---------- planning ----------
    bool Once(string key) => _doneToday.Add(key);

    /// <summary>The next thing to see to before the day is ended. False = nothing left.</summary>
    bool Chore()
    {
        if (!_s.AtStations && Once("care"))
        {
            var tired = _s.Living.OrderByDescending(c => c.Stress + c.Fatigue).ToList();
            foreach (var c in tired.Take(2)) _s.SetCare(CareKind.Rest, c, false);
            foreach (var c in tired.Skip(2).OrderBy(c => c.Hygiene).Take(3)) _s.SetCare(CareKind.Shower, c, false);
            if (_s.Living.OrderBy(c => c.Health).FirstOrDefault() is { Health: < 80f } hurt) _s.SetCare(CareKind.Med, hurt, false);
            float limit = _tier == Tier.Novice ? 45f : 60f;
            if (_s.Hull < limit && _t.Crew.FirstOrDefault(c => c.IsHuman && !c.IsDead && !c.IsCommander && c.Zone == Zone.Engineering && c.Resentment < AutoDuty.RefuseAt) is { } hand)
                _t.Assign(hand, _t.StationById("hullhatch"));
            return true;
        }
        if (_s.AtStations) return false;
        if (_plan != null && Once("plates")) Plates();
        if (Once("zones")) Staff();
        if (_plan != null && Once("science")) SoakScience.Day(_s, _tier, Log);
        foreach (var d in TankLayout.Doors)
            if (DoorQuests.Stage(_s, d.id) == DoorStage.Ready && Once("door_" + d.id) && _c.Interrupt(Bulkheads.Card(_s, Bulkheads.All.First(b => b.Id == d.id)))) { _c.Choose(1); return true; }
        if (_s.Lift is { Reached: true, Fixed: false, Working: false } && Once("lift") && _c.Interrupt(_s.Lift.Card())) return true;
        if (_tier == Tier.Novice) return false;
        // the rooms that are open, and the people off the Small Mercy
        foreach (var d in TankLayout.Doors.Where(d => Rooms.Open(_s, d.id)))
        {
            int room = Rooms.IndexOf(d.id);
            foreach (var f in Rooms.Features(_s, room))
            {
                var fx = Sv.D(f, "effects");
                if (Rooms.Spent(_s, room, f) || Sv.F(fx, "compliance") < 0f || fx.Count == 0 || !Once($"room_{d.id}_{Sv.S(f, "id")}")) continue;
                if (_c.Interrupt(Rooms.Card(_s, room, f))) { _c.Choose(0); Log.Add("room_use"); return true; }
            }
        }
        foreach (string id in _s.Passengers)
            if (Once("sit_" + id) && _c.Interrupt(Passengers.Card(_s, id))) { _c.Choose(_c.Current.Options[0].Enabled ? 0 : 1); return true; }
        return false;
    }

    /// <summary>A normal plate only just keeps up, so whoever went short stays hungry until somebody notices the bar: a bigger plate while the shelves can bear it.</summary>
    void Plates()
    {
        bool food = _s.Rations >= _s.FoodIssue * 2f, water = _s.Water >= _s.WaterIssue * 2f;
        foreach (var c in _s.Humans.Where(c => !c.IsDead))
        {
            c.Food = food && c.Hunger >= 45f ? Core.Share.Extra : Core.Share.Normal;
            c.Water = water && c.Thirst >= 45f ? Core.Share.Extra : Core.Share.Normal;
        }
    }

    /// <summary>The Duty Board says when a zone is empty: move somebody over from the fullest one. Engineering wants two.</summary>
    void Staff()
    {
        var able = _t.Crew.Where(c => c.IsHuman && !c.IsDead && c.Resentment < AutoDuty.RefuseAt).ToList();
        int In(Zone z) => able.Count(c => c.Zone == z);
        foreach (var (zone, want) in new[] { (Zone.Engineering, 2), (Zone.Command, 2), (Zone.Habitat, 1) })
            while (In(zone) < want && AutoDuty.WorkZones.Where(z => z != zone).OrderByDescending(In).First() is var from && In(from) > (from == Zone.Habitat ? 1 : 2)
                   && able.Where(c => c.Zone == from && !c.IsCommander).OrderBy(c => AutoDuty.Jobs[from].Max(j => AutoDuty.Skill(c, j))).FirstOrDefault() is { } spare)
            {
                if (!_t.SetZone(spare, zone)) break;
                Log.Add("rezoned");
            }
    }

    // ---------- cards ----------
    int Pick(GameEvent card)
    {
        var open = Enumerable.Range(0, card.Options.Count).Where(i => card.Options[i].Enabled).ToList();
        if (open.Count == 0) { Log.Add("dead_card"); Log.Why = "no option open: " + card.Title; return 0; }
        if (_plan != null && Finale(card) is { } wish) return open[wish % open.Count];
        if (_plan?.Pick(card) is >= 0 and var meant) return meant;
        int Find(params string[] starts) => starts.Select(w => open.Where(i => card.Options[i].Label.StartsWith(w)).DefaultIfEmpty(-1).First()).FirstOrDefault(i => i >= 0, -1);
        if (card.Options[^1].Label == "PUSH ON") return Halt(card, Find);
        if (card.Title.EndsWith("WHAT DO WE REPORT?")) return open[0];
        if (_plan != null && Find("KEEP WALKING") is >= 0 and var on) return on; // the other choice is the menu
        if (card.Kind == "target" && _stance == Stance.Loyal && open.FirstOrDefault(i => card.Options[i].Hint.StartsWith("What you were sent"), -1) is >= 0 and var told) return told;
        if (card.Kind == "reactor") return open[0];
        // somebody new to it presses whatever looks right at the time
        return _tier == Tier.Novice && card.Kind is "story" or "hail" or "anomaly" or "breakdown" or "halt" ? open[_whim.Next(open.Count)] : open[0];
    }

    /// <summary>One of the last cards: write down which ways out were open, and take them in turn, so that the soak says what a player could have had and not what stands first.</summary>
    int? Finale(GameEvent card)
    {
        if (card.After || card.Id is not ("zero_system" or "zero_defiant" or "zero_between")) return null;
        foreach (var o in card.Options.Where(o => o.Enabled)) Log.Add("way: " + o.Label);
        Log.Add("bottom: " + card.Id);
        return _plan.Index / 9 + _plan.Index;
    }

    int Halt(GameEvent card, Func<string[], int> find)
    {
        var want = new List<string>
        {
            _s.Hull < 60f ? "PATCH" : "-", _s.Water < _s.Living.Count() * 3f ? "FILL" : "-", _s.Heat > 75f ? "LET THE CORE" : "-",
        };
        if (_tier != Tier.Novice)
            want.AddRange(new[]
            {
                _s.Shells < 4f ? "POUR SMALL" : "-", _s.Shells < 3f && _s.Rations >= _s.Living.Count() * 2f ? "TRADE FOOD FOR ROUNDS" : "-", _s.Rations < _s.Living.Count() * 1.5f && _s.Water >= 20f ? "SELL WATER" : "-",
                "STRIP A DEAD", "SEARCH THE POST", _s.Coolant < 30f ? "TRADE A TAPE" : "-", _s.Hull < 85f ? "PATCH" : "-", _s.Morale < 55f ? "STAND THE CREW" : "-", "FILL",
            });
        want.Add("PUSH ON");
        return find(want.ToArray());
    }

    // ---------- the guns ----------
    /// <summary>The last shell is kept for something that is nearly on the plating; the range gets all of them.</summary>
    float Keep => _s.OnRange || _s.Threat.Active && _s.Threat.Distance < 40f ? 0f : 1f;

    void Fight()
    {
        if (_tier != Tier.Novice) Log.Add("shots", Gunner.Fight(_s, _c, _t.Scope, Keep));
        else
        {
            // no mark through the scope: a ping, and fire
            for (int shots = 0; shots < 4 && _s.Sights.Now != null && _c.AtInstruments; shots++)
            {
                if (_s.RadarOnline && !_s.Sights.Plotted) _s.Sights.Ping();
                var key = TankSim.FireKeys.Where(k => _s.WhyNot(k) == "" && (k is "bolters" or "mines" || _s.Shells > Keep)).OrderByDescending(_s.Odds).FirstOrDefault();
                if (key == null) { if (_s.OnRange) _c.Interrupt(_s.ReportCard()); break; }
                _s.Trigger(key);
                Log.Add("shots");
            }
        }
        // still there, close, and nothing more to throw at it this watch: lights out until it loses us (the station itself says BOLTERS, OR SILENCE)
        if (_s.Threat.Active && !_s.OnRange && _s.Threat.Distance < 40f && !_s.SilentRunning && _c.Phase == DayPhase.Action)
        {
            _s.SetSilentRunning(true);
            Log.Add("hid");
        }
    }
}
