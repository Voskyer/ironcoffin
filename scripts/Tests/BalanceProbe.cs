using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>Plays a sensible week (fair shares, a Steward on the core, rotating showers) and checks the crew can actually live like that.</summary>
public static class BalanceProbe
{
    public static void Run(TankScene t)
    {
        var sim = t.Sim;
        foreach (var h in sim.Humans)
        {
            h.Hunger = h.Thirst = h.Fatigue = 25f; h.Hygiene = 75f; h.Stress = 20f; h.Health = 100f; h.Trust = 50f; h.Resentment = 0f;
            h.Food = h.Water = Share.Normal; h.Shift = ShiftKind.Day;
        }
        foreach (var s in sim.Stewards) { s.Battery = s.Oil = 100f; s.Dormant = false; }
        sim.Hull = 100f; sim.Heat = 35f; sim.Compliance = 60f; sim.QuotaDays = 0; sim.Promises.Clear();
        sim.Threat.Active = false; sim.ContactChance = 0f;
        sim.Rations = 12f; sim.Water = 40f; sim.Pucks = 20f; sim.Batteries = 4f;
        for (int day = 0; day < 7 && t.Cycle.Phase != DayPhase.GameOver; day++)
        {
            if (t.Cycle.Phase == DayPhase.Morning)
            {
                if (t.Aegis.AwaitingReply) t.Aegis.Answer(OrderReply.Defy);
                sim.Compliance = 60f; // this probe is about daily living, not politics
                t.Cycle.CloseTerminal();
                while (t.Cycle.Briefing.Current is { } l) t.Cycle.Briefing.Answer(l, 0);
                t.Cycle.EndBriefing();
            }
            var crew = sim.Living.ToList();
            t.Assign(sim.Stewards[day % 2], t.StationById("reactor"));
            t.Assign(sim.Stewards[(day + 1) % 2], t.StationById(day % 2 == 0 ? "bay2" : "bay1"));
            t.Assign(crew[1], t.StationById("radar"));
            t.Assign(crew[^1], t.StationById("replicator"));
            sim.SetCare(CareKind.Shower, crew.OrderBy(c => c.Hygiene).First(), toggle: false);
            TankSmokeTests.ResolveDay(t);
        }
        string stats = string.Join(" | ", sim.Humans.Select(h => $"{h.Id} hp{h.Health:0} str{h.Stress:0} hun{h.Hunger:0} thi{h.Thirst:0} tir{h.Fatigue:0} cln{h.Hygiene:0} tru{h.Trust:0} res{h.Resentment:0}"));
        Check("balance: a sensible week keeps everyone alive, fed and mostly sane",
            t.Cycle.Phase == DayPhase.Morning && sim.Living.All(h => h.Health > 70f && h.Stress < 60f && h.Hunger < 60f), $"heat {sim.Heat:0} rations {sim.Rations:0.#} :: {stats}");
    }
}
