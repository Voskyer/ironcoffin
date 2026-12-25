using System.Linq;
using Godot;
using IronCoffin.Away;
using IronCoffin.Phase2;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Tests.Soak;

/// <summary>Expeditions in the soak (v0.35): the real rules, the sheet as it is filled in at the lockers, and the same bot that fights for a player who presses A.
/// Somebody new to it takes one bottle each and the first thing offered; the others take twin bottles where there is no air, and leave a gunfight alone if they can.</summary>
public static class SoakTrips
{
    public static void Hook(TankSim s) => s.Away.Launch = site => AwayData.Site(site) is { Kind: not "story" };

    /// <summary>A party has been sent and nobody has taken it up yet: play it out, and write down what it cost in air and in people.</summary>
    public static void Settle(TankSim s, Tier tier, SoakLog log)
    {
        if (s.Away.Pending == "" || AwayData.Site(s.Away.Pending) is not { } site) return;
        var sheet = Kitting.Sheet(s, site);
        bool foul = site.Rooms.Any(r => r.Foul);
        foreach (var l in sheet.Where(l => !l.Robot)) l.Tank = foul && tier != Tier.Novice ? "twin" : "single";
        float ammo = s.Ammo, fuel = s.Fuel;
        var run = s.Away.Begin(site, sheet);
        var people = run.Party.Where(m => !m.Robot).ToList();
        float before = people.Sum(m => m.Real.Health);
        // an unlit bottle comes home full; what is counted is what was breathed, and how near to empty the worst of them came
        var pilot = new AwayPilot(s, run) { AtNode = r => r.Node.Id == "_air" ? (tier == Tier.Novice ? 1 : 0) : tier == Tier.Novice ? AwayPilot.FirstOpen(r) : Careful(r) };
        bool home = pilot.Fly();
        log.Trips.Add(new Dict
        {
            ["site"] = site.Id, ["day"] = s.Day, ["home"] = home, ["bottles"] = foul ? people.Sum(m => m.Tank.Id == "twin" ? 2 : 1) : 0, ["air"] = run.AirUsed, ["air_max"] = people.Sum(m => m.O2Max),
            ["least"] = foul ? people.Min(m => m.O2 / m.O2Max) * 100f : 100f, ["choked"] = people.Count(m => m.O2 <= 0f), ["torn"] = people.Count(m => m.Seal < m.Suit.Seal), ["down"] = people.Count(m => m.Down),
            ["fights"] = pilot.Fought, ["machines"] = run.Party.Count(m => m.Lost), ["hurt"] = before - people.Sum(m => m.Real.Health), ["ammo"] = s.Ammo - ammo, ["fuel"] = s.Fuel - fuel,
        });
        if (!home) { log.Add("trip_hung"); s.Away.Run = null; }
    }

    static int Careful(AwayRun r) => AwayPilot.NoGun(r) is >= 0 and var quiet ? quiet : AwayPilot.FirstOpen(r);
}
