using System.Linq;
using IronCoffin.Phase2;

namespace IronCoffin.Tests;

/// <summary>What the checks do when the clock stops in the middle of a day: the same steps a player takes at the gunnery station, through the
/// real radar, the real scope and the real firing keys.</summary>
public static class Gunner
{
    public static bool Running(DayCycle c) => c.Phase is DayPhase.Resolving or DayPhase.Event or DayPhase.Action;

    /// <summary>Ping the radar, turn the scope to that bearing, hold it until it is sharp, call the mark. False = no mark could be made.</summary>
    public static bool Lay(TankSim s, Periscope scope)
    {
        if (s.Sights.Now is not { } target) return false;
        if (s.RadarOnline && !s.Sights.Plotted) s.Sights.Ping();
        if (s.Sights.Marked) return true;
        if (!scope.Raise()) return false;
        scope.Point(target.Bearing);
        for (int i = 0; i < 120 && !scope.MarkReady; i++) scope.Tick(1f / 30f);
        bool marked = scope.Mark();
        scope.Lower();
        return marked;
    }

    /// <summary>Lay the guns and fire the likeliest weapon, until the target is gone or nothing more can be fired this watch. On the range with
    /// nothing left to fire, tell the terminal it was a hit. Returns the shots fired.</summary>
    public static int Fight(TankSim s, DayCycle c, Periscope scope, float keepShells = 0f)
    {
        int shots = 0;
        while (shots < 6 && s.Sights.Now != null && c.AtInstruments)
        {
            Lay(s, scope);
            var key = TankSim.FireKeys.Where(k => s.WhyNot(k) == "" && (k is "bolters" or "mines" || s.Shells > keepShells)).OrderByDescending(s.Odds).FirstOrDefault();
            if (key == null) { if (s.OnRange) c.Interrupt(s.ReportCard()); break; }
            s.Trigger(key);
            shots++;
        }
        return shots;
    }
}
