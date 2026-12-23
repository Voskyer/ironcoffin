using System;

namespace IronCoffin.Phase2;

/// <summary>How long a watch lasts for the player. A watch on the road takes its time, so that a journey feels like one and there is time for the radio,
/// the glass and the crew before the next stop; a watch in which the hull stands goes by quickly. The road already covered is kept: Silent Running in
/// the middle of a watch stops her there, and lifting it lets her go on from the same place. For show only: what a watch costs never depends on it.</summary>
public sealed partial class DayCycle
{
    /// <summary>Seconds a watch of walking lasts. 0 = no longer than any other watch (the checks). The game takes it from Options.</summary>
    public float RoadDelay;
    /// <summary>A watch spent holding still in Silent Running lasts this part of a watch on the road.</summary>
    public const float SilentShare = 0.25f;
    /// <summary>How much of the present stretch of road is behind her, 0 to 1.</summary>
    public float RoadPart { get; private set; }
    float _stood;

    bool OnRoad => _sim.March.Walking(_sim) && (_sim.March.Detour > 0 || !_sim.March.OnTarget);
    float Span => WatchDelay <= 0f || RoadDelay <= 0f ? WatchDelay : OnRoad ? RoadDelay : HullMotion.HeldSilent(_sim) ? MathF.Max(WatchDelay, RoadDelay * SilentShare) : WatchDelay;

    /// <summary>How much of the present watch has gone by, 0 to 1 (presentation only).</summary>
    public float IntoWatch => WatchRunning && _watchOpen && WatchDelay > 0f ? OnRoad ? RoadPart : _stood : 0f;
    /// <summary>Seconds until this watch is over, or -1 when none is running.</summary>
    public float WatchLeft => WatchRunning && _watchOpen ? MathF.Max(0f, (1f - IntoWatch) * Span) : -1f;

    /// <summary>Time passes. True when the watch is over: the stretch of road is walked, or the hull has stood long enough.</summary>
    bool WatchOver(float dt)
    {
        float part = Span > 0f ? dt / Span : 1f;
        if (OnRoad) { RoadPart = MathF.Min(1f, RoadPart + part); return RoadPart >= 1f; }
        _stood = MathF.Min(1f, _stood + part);
        return _stood >= 1f;
    }

    /// <summary>The watch is over and about to be worked out. A stretch that was walked is behind her; one she was held on is still ahead.</summary>
    void WatchDone()
    {
        if (OnRoad) RoadPart = 0f;
        _stood = 0f;
    }

    /// <summary>A new road, or none: nothing of it has been walked yet.</summary>
    public void NewRoad() => RoadPart = 0f;
}
