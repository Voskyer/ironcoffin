using System;
using System.Linq;
using IronCoffin.Core;
using IronCoffin.Phase2;

namespace IronCoffin.Tests.Soak;

/// <summary>What a player does with the science sheet and the galley once a day (v0.35): moss off the drain traps, whatever is in the freezer on the bench, a menu when the hopper is
/// full, and whoever is waiting in the cage. Somebody new to it only decides about the stranger, without looking.</summary>
public static class SoakScience
{
    public static void Day(TankSim s, Tier tier, SoakLog log)
    {
        if (!s.Lab.Open) return;
        Door(s, tier, log);
        if (tier == Tier.Novice) return;
        float before = s.Pucks;
        s.Lab.Scrape();
        if (s.Lab.OnHold != null) s.Lab.Release();
        if (s.Lab.NoStart == "") s.Lab.Start(0, tier == Tier.Expert && s.Pucks < Supply.Mouths(s));
        if (s.Pucks > before) log.Add("lab_pucks", (int)(s.Pucks - before));
        // a warm supper when there is plenty to make it from; back to plain when there is not
        bool plenty = s.Pucks >= Supply.Mouths(s) * 1.5f && s.Rations >= Supply.Mouths(s) * 2f;
        var dishes = LabData.Dishes.Where(d => !d.Drink && d.Id != Galley.Plain).ToList();
        s.Galley.Order(plenty ? dishes[s.Day % dishes.Count].Id : Galley.Plain);
        s.Galley.Order(s.Water >= Supply.Mouths(s) * 3f ? "tea" : Galley.Water);
        if (s.Galley.Drift >= 45f && s.Coolant > 40f) s.Galley.Flush();
    }

    /// <summary>The hull is full at twenty, whoever they are.</summary>
    static bool Room(TankSim s) => s.Living.Count() + s.Passengers.Count() + s.Guests + s.Vetting.Aboard.Count() < CrewRoster.MaxAboard;

    static void Door(TankSim s, Tier tier, SoakLog log)
    {
        if (s.Vetting.Waiting is not { } who) return;
        var read = Enum.GetValues<Probe>().Where(p => s.Vetting.Read(who.Id, p) != null).ToList();
        if (tier != Tier.Novice && Room(s) && read.Count < (tier == Tier.Expert ? 3 : 2))
        {
            foreach (var p in new[] { Probe.Notes, Probe.Scan, Probe.Stress }) if (s.Vetting.Begin(p) && p != Probe.Notes) return;
            if (s.Vetting.Running != null) return;
        }
        int bad = read.Sum(p => (int)s.Vetting.Read(who.Id, p));
        string how = !Room(s) ? "away" : tier == Tier.Novice ? "clear" : bad >= 4 || bad > read.Count ? "away" : bad <= 1 && tier != Tier.Expert ? "clear" : "doubt";
        if (s.Vetting.Decide(how)) log.Add("recruit_" + how);
    }
}
