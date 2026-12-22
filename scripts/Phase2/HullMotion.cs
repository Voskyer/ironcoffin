namespace IronCoffin.Phase2;

/// <summary>What the hull is doing at this moment, as the player sees and hears it.</summary>
public enum HullState
{
    /// <summary>No road under her.</summary>
    Standing,
    /// <summary>A road is set, but the clock is stopped: planning, a card, the table, the terminal.</summary>
    Ready,
    /// <summary>A watch is running and she is on the road.</summary>
    Marching,
    /// <summary>Still on the road while a contact, an impact or an ambush is being answered.</summary>
    Fighting,
    /// <summary>Kept where she is by the Commander, by work on the hull or by a stand-down.</summary>
    Halted,
    /// <summary>She would be going on if Silent Running did not hold her.</summary>
    Silent,
    OnTarget,
}

/// <summary>The one place that decides whether COLOSSUS-IV is on the move. The camera sway, the footfalls, the machinery, the hologram and the
/// HUD all ask here, so none of them can walk without the others. For show only: what a watch of road costs is MarchSim's business.</summary>
public static class HullMotion
{
    public static HullState Of(TankSim s, DayCycle c)
    {
        var m = s.March;
        if (HeldSilent(s)) return HullState.Silent;
        if (m.OnTarget && m.Detour == 0) return HullState.OnTarget;
        if (!m.Walking(s)) return m.Committed || m.Detour > 0 ? HullState.Halted : HullState.Standing;
        return c.WatchRunning ? HullState.Marching : c.UnderAttack ? HullState.Fighting : HullState.Ready;
    }

    /// <summary>How hard the hull moves: full stride on the march, held back in a fight, nothing at all in any other state.</summary>
    public static float Force(HullState state) => state switch { HullState.Marching => 1f, HullState.Fighting => 0.55f, _ => 0f };

    /// <summary>Is Silent Running the reason nothing moves? Either there is road left to walk, or the guns are waiting at the range.</summary>
    public static bool HeldSilent(TankSim s) => s.SilentRunning && !s.StandingDown && (s.OnRange || s.March is { Detour: > 0 } or { Underway: true, Leg: not null });
}
