using System;
using System.Linq;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

public enum DayPhase { Morning, Briefing, Planning, Resolving, Event, GameOver, Opening, Action }

/// <summary>Turn-based daily loop: Morning terminal -> Briefing (galley breakfast) -> Planning (paused) -> Resolution (4 watches, pausing on every event).
/// Action = the clock has stopped in the middle of the day with no card open: a contact, a halt or the range. The player looks, listens, fires, and carries on.</summary>
public sealed partial class DayCycle
{
    public DayPhase Phase { get; private set; } = DayPhase.Morning;
    public GameEvent Current { get; private set; }
    public string LastOutcome = "";
    /// <summary>Seconds a standing watch is shown during resolution (presentation only; 0 = instant).</summary>
    public float WatchDelay = 2.4f;
    public float BroadcastChance = 0.5f;
    public event Action<string> Lost;
    public event Action MorningStarted, BriefingStarted, PlanningStarted, PlanningResumed, ResolutionStarted;
    /// <summary>The crew are held at stations and wait for the word (Mission 1) / the test is over and a new course has to be set.</summary>
    public event Action StationsHeld, CourseWanted;
    /// <summary>The clock has stopped and the stations are the player's / runs again.</summary>
    public event Action ActionStarted, ActionEnded;
    /// <summary>A watch begins (crew set off to post or bunk) / ends (everyone is where they should be, just before it resolves).</summary>
    public event Action WatchStarted, WatchSettled, WatchResolved;
    public Briefing Briefing { get; }

    readonly TankSim _sim;
    readonly AegisTerminal _aegis;
    float _timer;
    int _broadcastWatch = -1, _storyWatch = -1;
    GameEvent _story;
    bool _watchOpen;
    DayPhase _back = DayPhase.Resolving; // where the day carries on once the open card is answered
    /// <summary>Chance per day of an unscheduled story card during the watches.</summary>
    public float StoryChance = 0.45f;

    public DayCycle(TankSim sim, AegisTerminal aegis) { _sim = sim; _aegis = aegis; Briefing = new Briefing(sim, aegis); }

    public string WatchLabel => Phase == DayPhase.Event && _back == DayPhase.Planning ? "BEFORE THE SHIFT" : Phase is DayPhase.Event or DayPhase.Action
        ? TankSim.WatchNames[Math.Max(0, _sim.Watch - 1)] // the watch that raised the event
        : _sim.Watch < _sim.WatchesPerDay ? TankSim.WatchNames[_sim.Watch] : "LIGHTS OUT";
    /// <summary>Time is passing: a watch is being walked, with no card open or about to open and no pause after one.</summary>
    public bool WatchRunning => Phase == DayPhase.Resolving && _sim.Events.Count == 0 && _sim.Watch < _sim.WatchesPerDay && (_watchOpen || _timer <= 0f);
    /// <summary>A fight has broken into a watch: a contact is being answered at the guns, or an ambush card is open.</summary>
    public bool UnderAttack => Phase == DayPhase.Action && _sim.Threat.Active || Phase == DayPhase.Event && _back != DayPhase.Planning && Current?.Kind == "ambush";
    /// <summary>The clock stands and no card is open: planning, or stopped in mid-day. Only now can a new card be opened.</summary>
    public bool AtInstruments => Phase is DayPhase.Planning or DayPhase.Action;
    /// <summary>The instruments, the files and the guns can be used: whenever the clock stands, and all the while the watches run.</summary>
    public bool HandsFree => AtInstruments || Phase == DayPhase.Resolving;
    public float Progress => _sim.Watch / (float)_sim.WatchesPerDay;

    /// <summary>A new run opens with the dispatch, battle stations and the first road (Opening.cs) instead of the terminal.</summary>
    public void StartOpening() => Phase = DayPhase.Opening;

    /// <summary>No terminal, no breakfast: planning with everybody at battle stations.</summary>
    public void HoldStations()
    {
        Phase = DayPhase.Planning;
        StationsHeld?.Invoke();
    }

    /// <summary>The course is set: everybody to the table for food and a debrief. The rest of the day is theirs.</summary>
    public bool StandDown()
    {
        if (Phase != DayPhase.Planning || !_sim.AtStations || !_sim.March.Underway) return false;
        _sim.StandDown();
        Briefing.Build();
        Phase = DayPhase.Briefing;
        BriefingStarted?.Invoke();
        return true;
    }

    public void StartMorning()
    {
        Phase = DayPhase.Morning;
        _aegis.BeginDay();
        Lore.Unlock(_sim);
        MorningStarted?.Invoke();
    }

    /// <summary>Close the morning terminal. Refused while today's directive still needs Obey / Defy / Defer.</summary>
    public bool CloseTerminal()
    {
        if (Phase != DayPhase.Morning || _aegis.AwaitingReply) return false;
        _aegis.EndMorning();
        _sim.DayReport.Clear();
        Briefing.Build();
        Phase = DayPhase.Briefing;
        BriefingStarted?.Invoke();
        return true;
    }

    /// <summary>Break up the breakfast huddle. Unanswered crew take it badly.</summary>
    public bool EndBriefing()
    {
        if (Phase != DayPhase.Briefing) return false;
        Briefing.Finish();
        if (_sim.StandingDown) // no plan to make: the watches run and the crew rest
        {
            Phase = DayPhase.Resolving;
            _broadcastWatch = _storyWatch = -1;
            _timer = 0f;
            _watchOpen = false;
            return true;
        }
        Phase = DayPhase.Planning;
        PlanningStarted?.Invoke();
        if ((_sim.Lift.Morning() ?? DoorQuests.Morning(_sim) ?? _sim.Vetting.Morning()) is { } talk) _sim.Events.Enqueue(talk); // nobody has left the table yet
        return true;
    }

    /// <summary>END DAY / EXECUTE SHIFT: lock in the plan and resolve the day's watches.</summary>
    public bool ExecuteShift()
    {
        if (Phase != DayPhase.Planning || _sim.MustPlot) return false;
        Phase = DayPhase.Resolving;
        _timer = 0f;
        _watchOpen = false;
        _broadcastWatch = _sim.Roll() < BroadcastChance ? (int)(_sim.Roll() * _sim.WatchesPerDay) : -1;
        if (_sim.Alone) _broadcastWatch = -1; // nobody else is out there yet
        _story = _sim.AtStations ? null : _aegis.WatchStory(StoryChance);
        _storyWatch = _story == null ? -1 : (int)(_sim.Roll() * _sim.WatchesPerDay) % _sim.WatchesPerDay;
        _sim.Say($"--- {_sim.DayLabel}: SHIFT ORDERS LOCKED. Food {_sim.FoodIssue:0.#}, water {_sim.WaterIssue:0.#}." +
                 $"{(_sim.SilentRunning ? " Silent running." : "")} ---");
        ResolutionStarted?.Invoke();
        return true;
    }

    public void Tick(double dt)
    {
        if (Phase is not (DayPhase.Resolving or DayPhase.Action or DayPhase.Planning)) return;
        if (_sim.Events.Count > 0) { Current = _sim.Events.Dequeue(); _back = Phase; Phase = DayPhase.Event; return; }
        if (AtInstruments) { if (_sim.Hull <= 0f) CheckLoss(); return; } // a torpedo costs hull too
        if (!_watchOpen && _sim.Sights.Take()) { Phase = DayPhase.Action; ActionStarted?.Invoke(); return; }
        if (_sim.MustPlot && !_watchOpen) { Phase = DayPhase.Planning; CourseWanted?.Invoke(); return; }
        if (_timer > 0f && (_timer -= (float)dt) > 0f) return;

        if (!_watchOpen)
        {
            if (_sim.Watch >= _sim.WatchesPerDay)
            {
                bool held = _sim.AtStations;
                if (held) _sim.CloseStations(); else _sim.CloseDay();
                if (CheckLoss()) return;
                if (held) { HoldStations(); return; }
                StartMorning();
                return;
            }
            _sim.BeginWatch();
            WatchStarted?.Invoke();
            _watchOpen = true;
            return;
        }
        if (!WatchOver((float)dt)) return;
        _watchOpen = false;
        WatchSettled?.Invoke();
        int w = _sim.Watch;
        WatchDone();
        _sim.ResolveWatch();
        Lore.Unlock(_sim);
        WatchResolved?.Invoke();
        if (w == _broadcastWatch && _aegis.MaybeBroadcast(1f) is { } b) _sim.Events.Enqueue(b);
        if (w == _storyWatch) _sim.Events.Enqueue(_story);
        CheckLoss();
    }

    /// <summary>Done here: the clock runs again.</summary>
    public bool CarryOn()
    {
        if (Phase != DayPhase.Action || _sim.Events.Count > 0) return false;
        Phase = DayPhase.Resolving;
        _timer = WatchDelay * 0.5f;
        ActionEnded?.Invoke();
        return true;
    }

    /// <summary>Open a decision card during planning or with the clock stopped (hatch, Steward bay, sealed bulkhead). Planning resumes once it is answered.</summary>
    public bool Interrupt(GameEvent card)
    {
        if (!AtInstruments || card == null) return false;
        Current = card;
        _back = Phase;
        Phase = DayPhase.Event;
        return true;
    }

    /// <summary>Pick an option on the open event modal; the day carries on afterwards.</summary>
    public void Choose(int index)
    {
        if (Phase != DayPhase.Event || Current == null || index < 0 || index >= Current.Options.Count) return;
        var card = Current;
        var opt = card.Options[index];
        if (!opt.Enabled) return;
        _sim.Gunlog.Latest = null;
        LastOutcome = opt.Apply();
        Lore.Unlock(_sim);
        if (LastOutcome != "") _sim.Say($"{card.Title} -> {opt.Label}: {LastOutcome}");
        if (CheckLoss()) return;
        // a gun was fired: the outcome gets a card of its own, with the figures under it
        string report = _sim.Gunlog.Latest is { } shot ? "\n\n" + shot.AfterAction : "";
        Current = (card.ShowOutcome || report != "") && LastOutcome != "" ? GameEvent.Outcome(card, LastOutcome + report) : card.Then;
        if (Current != null) return;
        Phase = _back == DayPhase.Action && _sim.MustPlot ? DayPhase.Resolving : _back; // the test is over: on to the next course
        if (_back == DayPhase.Planning) { PlanningResumed?.Invoke(); if (_sim.MustPlot) CourseWanted?.Invoke(); }
        if (!_watchOpen) _timer = WatchDelay * 0.5f; // a card in the middle of a watch takes nothing away from it
    }

    bool CheckLoss()
    {
        string why = _sim.Hull <= 0f ? Lore.Hull("lost")
            : _sim.Humans.Count > 0 && _sim.Humans.All(h => h.Health <= 0f) ? _sim.Dark ? "NO ONE IS LEFT BREATHING.\nNobody is left to write it down." : "NO ONE IS LEFT BREATHING.\nA.E.G.I.S. marks the crew as expended."
            : null;
        if (why == null) return false;
        Phase = DayPhase.GameOver;
        Current = null;
        if (_sim.Story.Has(TankSim.DescentDone)) why += "\n\n" + RouteData.Line("lost_after"); // an ending reached is kept, whatever came after it (v0.30)
        if (_aegis.Epilogue() is { Length: > 0 } end) why += "\n\n" + end;
        Lost?.Invoke(why);
        return true;
    }
}
