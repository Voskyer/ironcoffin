using System.Linq;
using Godot;
using IronCoffin.Mercy;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Tests.Soak;

/// <summary>Three ways of spending the 90 seconds inside the Small Mercy, played with the same hands as the checks (MercyTests.Bot):
/// somebody who stands and watches the door being cut and then takes whoever is nearest; somebody who helps cut and goes for the people;
/// and somebody who frees Hask first and comes back for the stores as well.</summary>
public static class MercyPilot
{
    public static MercyResult Play(MercyRun run, Tier tier, SoakLog log)
    {
        var bot = new MercyTests.Bot(run);
        bool Time(float need) => run.TimeLeft > need && !run.Done;
        void Grab(Vector2I cell) { bot.Go(cell, 12f); run.Tick(1f / 30f, Vector2.Zero, false); run.Tick(1f / 30f, Vector2.Zero, true); run.Tick(1f / 30f, Vector2.Zero, false); }
        void Home() { bot.Go(MercyPlan.Hatch[1]); bot.Wait(() => run.Wait == "", 20f); }
        switch (tier)
        {
            case Tier.Novice:
                // looks about, picks up what is at their feet, lets the two cut, then goes for the first voice
                foreach (var it in run.Loot.Where(l => l.Cell.Y > MercyPlan.Bulkhead).Take(2).ToList()) Grab(it.Cell);
                Home();
                bot.Wait(() => run.DoorOpen);
                foreach (string id in new[] { "renn", "goat", "wick" }) if (Time(22f)) bot.Do(id);
                break;
            case Tier.Typical:
                bot.Go(MercyPlan.Door + Vector2I.Down);
                bot.Hold(() => run.DoorOpen);
                foreach (string id in new[] { "renn", "wick", "goat", "ledger", "marrow" }) if (Time(id == "marrow" ? 20f : 14f)) bot.Do(id);
                if (run.Carried == null) bot.Do("hask");
                break;
            default:
                bot.Do("hask");
                bot.Go(MercyPlan.Door + Vector2I.Down);
                bot.Hold(() => run.DoorOpen);
                foreach (string id in new[] { "renn", "ledger", "log", "wick", "goat" }) if (Time(18f)) bot.Do(id);
                if (run.Job("marrow") != null && Time(20f)) bot.Do("marrow");
                else foreach (var it in run.Loot.Where(l => l.Cell.Y < MercyPlan.Bulkhead).OrderBy(l => -l.Def.Slots).Take(2).ToList()) if (Time(16f)) Grab(it.Cell);
                Home();
                foreach (var it in run.Loot.Where(l => l.Cell.Y > MercyPlan.Bulkhead).OrderBy(l => -l.Def.Slots).ToList())
                    if (Time(14f)) { Grab(it.Cell); if (run.Carry.FreeSlots < 2) Home(); }
                break;
        }
        Home();
        float left = run.TimeLeft;
        if (!run.Seal()) bot.Wait(() => false);
        var r = run.Result;
        log.Rescue = new Dict
        {
            ["alive"] = r.Alive.Count, ["saved"] = r.Saved.Count, ["people_alive"] = r.Alive.Count(MercyBook.Human), ["people_saved"] = r.Saved.Count(MercyBook.Human),
            ["loot"] = r.Loot.Count, ["ledger"] = r.Ledger, ["log"] = r.Log, ["dragged"] = r.Dragged, ["left"] = left, ["unseen"] = r.Unseen.Count,
        };
        return r;
    }
}
