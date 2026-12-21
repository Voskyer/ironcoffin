using System;
using System.Linq;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

public enum DayPhase { Morning, Briefing, Planning, Resolving, Event, GameOver }

/// <summary>Turn-based daily loop: Morning terminal -> Briefing (galley breakfast) -> Planning (paused) -> Resolution (4 watches, pausing on every event).</summary>
public sealed partial class DayCycle
{
    public DayPhase Phase { get; private set; } = DayPhase.Morning;
    public GameEvent Current { get; private set; }
    public string LastOutcome = "";
    /// <summary>Seconds each watch is shown during resolution (presentation only; 0 = instant).</summary>
    public float WatchDelay = 1.6f;
    public float BroadcastChance = 0.5f;
    public event Action<string> Lost;
    public event Action MorningStarted, BriefingStarted, PlanningStarted, ResolutionStarted;
    /// <summary>A watch begins (crew set off to post or bunk) / ends (everyone is where they should be, just before it resolves).</summary>
    public event Action WatchStarted, WatchSettled;
    public Briefing Briefing { get; }

    readonly TankSim _sim;
    readonly AegisTerminal _aegis;
    float _timer;
    int _broadcastWatch = -1;
    bool _watchOpen;

    public DayCycle(TankSim sim, AegisTerminal aegis) { _sim = sim; _aegis = aegis; Briefing = new Briefing(sim, aegis); }

    public string WatchLabel => Phase == DayPhase.Event
        ? TankSim.WatchNames[Math.Max(0, _sim.Watch - 1)] // the watch that raised the event
        : _sim.Watch < _sim.WatchesPerDay ? TankSim.WatchNames[_sim.Watch] : "LIGHTS OUT";
    public float Progress => _sim.Watch / (float)_sim.WatchesPerDay;

    public void StartMorning()
    {
        Phase = DayPhase.Morning;
        _aegis.BeginDay();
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
        Phase = DayPhase.Planning;
        PlanningStarted?.Invoke();
        return true;
    }

    /// <summary>END DAY / EXECUTE SHIFT: lock in the plan and resolve the day's watches.</summary>
    public bool ExecuteShift()
    {
        if (Phase != DayPhase.Planning) return false;
        Phase = DayPhase.Resolving;
        _timer = 0f;
        _watchOpen = false;
        _broadcastWatch = _sim.Roll() < BroadcastChance ? (int)(_sim.Roll() * _sim.WatchesPerDay) : -1;
        _sim.Say($"--- {_sim.DayLabel}: SHIFT ORDERS LOCKED. Food {_sim.FoodIssue:0.#}, water {_sim.WaterIssue:0.#}." +
                 $"{(_sim.SilentRunning ? " Silent running." : "")} ---");
        ResolutionStarted?.Invoke();
        return true;
    }

    public void Tick(double dt)
    {
        if (Phase != DayPhase.Resolving) return;
        if (_sim.Events.Count > 0) { Current = _sim.Events.Dequeue(); Phase = DayPhase.Event; return; }
        _timer -= (float)dt;
        if (_timer > 0f) return;

        if (!_watchOpen)
        {
            if (_sim.Watch >= _sim.WatchesPerDay)
            {
                _sim.CloseDay();
                if (CheckLoss()) return;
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
        if (w == _broadcastWatch && _aegis.MaybeBroadcast(1f) is { } b) _sim.Events.Enqueue(b);
        CheckLoss();
    }

    /// <summary>Pick an option on the open event modal; resolution continues afterwards.</summary>
    public void Choose(int index)
    {
        if (Phase != DayPhase.Event || Current == null) return;
        var opt = Current.Options[index];
        if (!opt.Enabled) return;
        LastOutcome = opt.Apply();
        _sim.Say($"{Current.Title} -> {opt.Label}: {LastOutcome}");
        Current = null;
        Phase = DayPhase.Resolving;
        _timer = WatchDelay * 0.5f;
        CheckLoss();
    }

    bool CheckLoss()
    {
        string why = _sim.Hull <= 0f ? "THE HULL HAS FAILED.\nThe Iron Coffin lived up to its name."
            : _sim.Humans.Count > 0 && _sim.Humans.All(h => h.Health <= 0f) ? "NO ONE IS LEFT BREATHING.\nA.E.G.I.S. marks the crew as expended."
            : null;
        if (why == null) return false;
        Phase = DayPhase.GameOver;
        Lost?.Invoke(why);
        return true;
    }
}
