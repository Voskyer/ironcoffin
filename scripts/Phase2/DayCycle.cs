using System;
using System.Linq;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

public enum DayPhase { Morning, Briefing, Planning, Resolving, Event, GameOver, Opening }

/// <summary>Turn-based daily loop: Morning terminal -> Briefing (galley breakfast) -> Planning (paused) -> Resolution (4 watches, pausing on every event).</summary>
public sealed partial class DayCycle
{
    public DayPhase Phase { get; private set; } = DayPhase.Morning;
    public GameEvent Current { get; private set; }
    public string LastOutcome = "";
    /// <summary>Seconds each watch is shown during resolution (presentation only; 0 = instant).</summary>
    public float WatchDelay = 2.4f;
    public float BroadcastChance = 0.5f;
    public event Action<string> Lost;
    public event Action MorningStarted, BriefingStarted, PlanningStarted, PlanningResumed, ResolutionStarted;
    /// <summary>The crew are held at stations and wait for the word (Mission 1) / the test is over and a new course has to be set.</summary>
    public event Action StationsHeld, CourseWanted;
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

    public string WatchLabel => Phase == DayPhase.Event && _back == DayPhase.Planning ? "BEFORE THE SHIFT" : Phase == DayPhase.Event
        ? TankSim.WatchNames[Math.Max(0, _sim.Watch - 1)] // the watch that raised the event
        : _sim.Watch < _sim.WatchesPerDay ? TankSim.WatchNames[_sim.Watch] : "LIGHTS OUT";
    /// <summary>Time is passing: a watch is being walked, with no card open or about to open and no pause after one.</summary>
    public bool WatchRunning => Phase == DayPhase.Resolving && _sim.Events.Count == 0 && _sim.Watch < _sim.WatchesPerDay && (_watchOpen || _timer <= 0f);
    /// <summary>How much of the present watch has gone by, 0 to 1 (presentation only).</summary>
    public float IntoWatch => WatchRunning && _watchOpen && WatchDelay > 0f ? Math.Clamp(1f - _timer / WatchDelay, 0f, 1f) : 0f;
    /// <summary>The open card is a fight that broke into a watch.</summary>
    public bool UnderAttack => Phase == DayPhase.Event && _back == DayPhase.Resolving && Current?.Kind is "contact" or "impact" or "ambush";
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
        _story = _sim.AtStations ? null : _aegis.WatchStory(StoryChance);
        _storyWatch = _story == null ? -1 : (int)(_sim.Roll() * _sim.WatchesPerDay) % _sim.WatchesPerDay;
        _sim.Say($"--- {_sim.DayLabel}: SHIFT ORDERS LOCKED. Food {_sim.FoodIssue:0.#}, water {_sim.WaterIssue:0.#}." +
                 $"{(_sim.SilentRunning ? " Silent running." : "")} ---");
        ResolutionStarted?.Invoke();
        return true;
    }

    public void Tick(double dt)
    {
        if (Phase != DayPhase.Resolving) return;
        if (_sim.Events.Count > 0) { Current = _sim.Events.Dequeue(); _back = DayPhase.Resolving; Phase = DayPhase.Event; return; }
        if (_sim.MustPlot && !_watchOpen) { Phase = DayPhase.Planning; CourseWanted?.Invoke(); return; }
        _timer -= (float)dt;
        if (_timer > 0f) return;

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
            _timer = WatchDelay;
            return;
        }
        _watchOpen = false;
        WatchSettled?.Invoke();
        int w = _sim.Watch;
        _sim.ResolveWatch();
        Lore.Unlock(_sim);
        WatchResolved?.Invoke();
        if (w == _broadcastWatch && _aegis.MaybeBroadcast(1f) is { } b) _sim.Events.Enqueue(b);
        if (w == _storyWatch) _sim.Events.Enqueue(_story);
        CheckLoss();
    }

    /// <summary>Open a decision card during planning (hatch, Steward bay, sealed bulkhead). Planning resumes once it is answered.</summary>
    public bool Interrupt(GameEvent card)
    {
        if (Phase != DayPhase.Planning || card == null) return false;
        Current = card;
        _back = DayPhase.Planning;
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
        Phase = _back;
        if (_back == DayPhase.Planning) PlanningResumed?.Invoke();
        _timer = WatchDelay * 0.5f;
    }

    bool CheckLoss()
    {
        string why = _sim.Hull <= 0f ? Lore.Hull("lost")
            : _sim.Humans.Count > 0 && _sim.Humans.All(h => h.Health <= 0f) ? "NO ONE IS LEFT BREATHING.\nA.E.G.I.S. marks the crew as expended."
            : null;
        if (why == null) return false;
        Phase = DayPhase.GameOver;
        Current = null;
        if (_aegis.Epilogue() is { Length: > 0 } end) why += "\n\n" + end;
        Lost?.Invoke(why);
        return true;
    }
}
