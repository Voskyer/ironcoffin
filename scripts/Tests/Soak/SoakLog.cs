using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Phase2;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Tests.Soak;

/// <summary>What one soaked run looked like: a row of numbers for every morning, when each thing was reached, and how it ended.</summary>
public sealed class SoakLog
{
    public int Seed, Days;
    public Tier Tier;
    public Stance Stance;
    /// <summary>"days" (still going at the cap), "tours" (as many standing orders done as asked for), "lost", or "hung" (the day would not end).</summary>
    public string End = "days", Why = "";
    /// <summary>The ending this run reached at the bottom ("" = none) and the hull it had left that day. A run that has an ending is a finished run,
    /// whatever the player did afterwards: KEEP WALKING does not undo it (v0.30).</summary>
    public string Ending = "";
    public float EndingHull;
    public readonly List<Dict> Daily = new();
    /// <summary>The day something first happened: mission_1.., door_3d.., lift, rescue, stewards.</summary>
    public readonly Dictionary<string, int> Reached = new();
    /// <summary>Counted over the whole run: cards by kind, days the plates were cut, impacts, thefts.</summary>
    public readonly Dictionary<string, int> Count = new();
    /// <summary>Who died, on which day, and of what.</summary>
    public readonly List<string> Deaths = new();
    /// <summary>The 90 seconds, if they were played.</summary>
    public Dict Rescue = new();
    /// <summary>The longest stretch of days on which nothing moved (no mission done, no ground covered, no work on the lift).</summary>
    public int Stalled;
    public string StalledAt = "";

    /// <summary>Every party that went off the hull on foot.</summary>
    public readonly List<Dict> Trips = new();
    /// <summary>The plan of a big-soak run, and what really came of the things it was about.</summary>
    public Dict Plan = new();

    public void Close(TankSim s, SoakCase plan)
    {
        var f = s.Story;
        Plan = new Dict
        {
            ["index"] = plan.Index, ["crew"] = plan.Crew, ["hale"] = plan.Female ? "F" : "M", ["shut"] = plan.Shut, ["loaf"] = plan.Loaf.ToString(),
            ["dark"] = s.Dark ? s.Shutdown.How.ToString() : "", ["dark_day"] = s.Shutdown.Day, ["growing"] = f.Has("rig_spawn"), ["burned"] = f.Has("rig_trays_burned"), ["boarded"] = f.Has("rig_boarded"),
            ["ward"] = Ward.End(s).ToString(), ["recruits"] = s.Vetting.Aboard.Count(),
        };
    }

    public void Add(string key, int n = 1) => Count[key] = Count.GetValueOrDefault(key) + n;
    public void Reach(string key, int day) => Reached.TryAdd(key, day);

    public void Snap(TankSim s, int story)
    {
        var alive = s.Living.ToList();
        float Max(System.Func<Core.CrewMember, float> f) => alive.Count == 0 ? 0f : alive.Max(f);
        Daily.Add(new Dict
        {
            ["day"] = s.Day, ["done"] = s.March.Done.Count, ["tour"] = s.March.Tour, ["crew"] = alive.Count,
            ["rations"] = s.Rations, ["water"] = s.Water, ["pucks"] = s.Pucks, ["coolant"] = s.Coolant, ["shells"] = s.Shells, ["ammo"] = s.Ammo,
            ["medkits"] = s.Medkits, ["spares"] = s.SpareParts, ["fuel"] = s.Fuel, ["hull"] = s.Hull, ["heat"] = s.Heat,
            ["compliance"] = s.Compliance, ["alignment"] = s.Story.Alignment, ["morale"] = s.Morale, ["hunger"] = Max(c => c.Hunger), ["thirst"] = Max(c => c.Thirst),
            ["resent"] = Max(c => c.Resentment), ["health"] = alive.Count == 0 ? 0f : alive.Min(c => c.Health), ["stage"] = (int)s.Story.Stage,
            ["guests"] = s.Passengers.Count() + s.Guests, ["story"] = story,
            ["mouths"] = Supply.Mouths(s), ["issue"] = s.FoodIssue, ["layer"] = s.March.Layer, ["crop"] = s.Lab.Crop, ["batteries"] = s.Batteries,
        });
    }

    public string Line() => $"seed {Seed} {Tier}/{Stance}: {(Ending != "" ? $"ENDING {Ending} day {Reached.GetValueOrDefault("ending")}, then " : "")}{End}{(Why != "" ? " (" + Why + ")" : "")} day {Days}, missions {Daily.LastOrDefault()?["done"] ?? 0}, crew {Daily.LastOrDefault()?["crew"] ?? 0}, " +
        $"lift {(Reached.TryGetValue("lift", out int l) ? "day " + l : "never")}, rescue {(Rescue.Count > 0 ? $"{Rescue["saved"]}/{Rescue["alive"]}" : "none")}, stalled {Stalled}{(Deaths.Count > 0 ? ", dead: " + string.Join("; ", Deaths) : "")}";

    public Dict ToDict()
    {
        var reached = new Dict(); foreach (var (k, v) in Reached) reached[k] = v;
        var count = new Dict(); foreach (var (k, v) in Count) count[k] = v;
        return new Dict
        {
            ["seed"] = Seed, ["tier"] = Tier.ToString(), ["stance"] = Stance.ToString(), ["end"] = End, ["why"] = Why, ["ending"] = Ending, ["ending_hull"] = EndingHull, ["days"] = Days, ["stalled"] = Stalled, ["stalled_at"] = StalledAt,
            ["reached"] = reached, ["count"] = count, ["deaths"] = new Godot.Collections.Array(Deaths.Select(d => (Variant)d)), ["rescue"] = Rescue, ["plan"] = Plan, ["trips"] = new Godot.Collections.Array(Trips.Select(d => (Variant)d)), ["daily"] = new Godot.Collections.Array(Daily.Select(d => (Variant)d)),
        };
    }
}
