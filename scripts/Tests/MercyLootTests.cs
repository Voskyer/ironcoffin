using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Mercy;
using IronCoffin.Phase2;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>v0.22: two to five of them are alive and nobody is told how many, her stores go out through the hatch in six slots, the captain's
/// ledger opens its pages and gets talked about, and the people who live on Deck 2 have plates and spirits of their own.</summary>
public static class MercyLootTests
{
    static readonly string[] With = { "reyes", "tanaka" };
    const float Dt = 1f / 30f;

    public static void Pure()
    {
        Seeds();
        Finding();
        Stores();
        Choice();
        Book();
        Plates();
    }

    static string Key(MercyRoll r) => string.Join(",", r.Alive.OrderBy(a => a, System.StringComparer.Ordinal)) + "|" + string.Join(",", r.Loot.Select(l => $"{l.item}@{l.cell}"));

    static void Seeds()
    {
        var rolls = Enumerable.Range(0, 2000).Select(i => MercyRoll.Of(i * 7919 + 13)).ToList();
        var counts = Enumerable.Range(0, 7).Select(n => rolls.Count(r => r.Alive.Count == n)).ToArray();
        Check("wreck: two, three, four or five are alive, each about as often, and never fewer than two people",
            counts[0] + counts[1] + counts[6] == 0 && counts.Skip(2).Take(4).All(n => n is > 400 and < 600) && rolls.All(r => r.Alive.Count(MercyBook.Human) >= 2), string.Join(" ", counts.Skip(2).Take(4)));
        Check("wreck: any of the five can be the one who is not there", MercyBook.Ids.All(id => rolls.Count(r => !r.Alive.Contains(id)) is > 300 and < 1200));
        Check("wreck: the same run always finds the same people and the same stores", rolls.Take(50).Select((r, i) => Key(r) == Key(MercyRoll.Of(i * 7919 + 13))).All(b => b) && rolls.Select(Key).Distinct().Count() > 1900);

        var shut = MercyPlan.Build(false);
        var open = MercyPlan.Build(true, MercyPlan.Lurches.SelectMany(l => l.falls).ToDictionary(f => f.cell, f => f.piece));
        bool Reach(DeckGrid g, Vector2I to) => Pathfinder.FindPath(new[] { g }, GridPos.Of(0, MercyPlan.Start), GridPos.Of(0, to)).Count > 0;
        var falls = MercyPlan.Lurches.SelectMany(l => l.falls).Select(f => f.cell).ToHashSet();
        Check("wreck: stores lie on open floor on both sides of the door, out of the way of whoever has to stand there and of what comes down",
            MercyPlan.LootNear.All(c => Reach(shut, c) && Reach(open, c)) && MercyPlan.LootFar.All(c => !Reach(shut, c) && Reach(open, c))
            && MercyPlan.LootNear.Concat(MercyPlan.LootFar).All(c => !falls.Contains(c) && MercyPlan.Places.Values.All(p => p.at != c) && !MercyPlan.Cutters.Contains(c)));
        Check("wreck: shells, cutting fuel, spares, rations, a medkit and coolant are always there, each with its own picture, and no cell holds two things",
            rolls.All(r => new[] { "shells", "fuel", "spares", "ration", "medstrip", "coolant" }.All(i => r.Loot.Any(l => l.item == i)) && r.Loot.Select(l => l.cell).Distinct().Count() == r.Loot.Count && r.Loot.Count == 11)
            && Items.All.Values.All(i => Art.Exists(i.Sprite)) && Art.Exists("items/ledger"));
    }

    static MercyRoll Only(params string[] alive)
    {
        var r = MercyRoll.Everyone();
        r.Alive.IntersectWith(alive);
        return r;
    }

    static void Finding()
    {
        var bot = new MercyTests.Bot(new MercyRun(With, Only("hask", "marrow")));
        var run = bot.Run;
        var heard = new List<string>();
        run.Said += heard.Add;
        bot.Go(MercyPlan.Door + Vector2I.Down);
        bot.Hold(() => run.DoorOpen);
        bool blind = run.Souls.Where(s => s.Beyond).All(s => !s.Found) && run.Soul("hask").Found;
        bot.Go(MercyPlan.Places["renn"].at + Vector2I.Down);
        bool found = run.Soul("renn") is { Found: true, State: SoulState.Gone } && run.Job("renn") == null && heard.Contains(Sv.S(MercyBook.Person("renn"), "gone"));
        Check("wreck: nobody behind the door is known to be alive or dead until somebody has gone near enough to see", blind && found);
        bot.Do("marrow");
        bot.Go(MercyPlan.Hatch[1]);
        bot.Wait(() => run.Wait == "");
        run.Seal();
        var s = MercyTests.Rig(7401).Sim;
        MercyBook.Settle(s, run.Result);
        string card = s.Events.Peek().Body;
        Check("wreck: when only two were alive, bringing those two out is everybody, bar one who was never freed; the dead are named as dead",
            run.Result.Saved.SetEquals(new[] { "marrow" }) && s.Events.Peek().Title == StoryData.Event("mercy_after_some").Title && card.Contains("Renn was under the rack") && !card.Contains("Renn was still tapping"));

        var early = new MercyRun(With, Only("hask", "wick"));
        var dash = new MercyTests.Bot(early);
        dash.Do("hask");
        dash.Go(MercyPlan.Hatch[1]);
        dash.Wait(() => false);
        var t = MercyTests.Rig(7402).Sim;
        MercyBook.Settle(t, early.Result);
        Check("wreck: about somebody nobody got near, the card says only that", t.Events.Peek().Body.Contains("Nobody got as far as Ilse Marrow") && !t.Events.Peek().Body.Contains("Ilse Marrow was dead"));

        var bad = new List<string>();
        foreach (int seed in Enumerable.Range(0, 24))
        {
            var roll = MercyRoll.Of(seed * 131 + 5);
            var b = new MercyTests.Bot(new MercyRun(With, roll)).Best();
            if (!b.Run.Result.Saved.SetEquals(roll.Alive) || b.Run.TimeLeft < 3f) bad.Add($"{seed}: {b.Run.Result.Saved.Count}/{roll.Alive.Count} {b.Run.TimeLeft:0}");
        }
        Check("wreck: whoever is alive can be got out, whatever the seed", bad.Count == 0, string.Join("; ", bad));
    }

    static void Stores()
    {
        var roll = MercyRoll.Everyone();
        roll.Loot.Clear();
        roll.Loot.AddRange(new[] { ("shells", new Vector2I(2, 11)), ("fuel", new Vector2I(2, 13)), ("spares", new Vector2I(4, 15)), ("coolant", new Vector2I(3, 7)) });
        var bot = new MercyTests.Bot(new MercyRun(With, roll));
        var run = bot.Run;
        void Tap() { run.Tick(Dt, Vector2.Zero, false); run.Tick(Dt, Vector2.Zero, true); run.Tick(Dt, Vector2.Zero, false); }
        bot.Go(new(2, 13)); Tap();
        bot.Go(new(2, 11)); Tap();
        bool five = run.Carry.UsedSlots == 5 && run.Loot.Count == 2;
        bot.Go(new(4, 15)); Tap();
        bool refused = run.Carry.UsedSlots == 5 && run.Loot.Any(l => l.Def.Id == "spares");
        float loaded = Pace(run), light;
        bot.Go(MercyPlan.Hatch[1]);
        bool banked = run.Carry.UsedSlots == 0 && run.Result.Loot.OrderBy(i => i).SequenceEqual(new[] { "fuel", "shells" });
        light = Pace(run);
        Check("stores: six slots, a press each, no room means no, and stepping into OUR HATCH puts it aboard", five && refused && banked, $"{five} {refused} {banked}");
        Check("stores: a full load is slower than empty hands", loaded < light * 0.7f && loaded > light * 0.5f, $"{loaded:0.00} / {light:0.00}");

        bot.Go(new(4, 15)); Tap();
        bot.Go(new(6, 12));
        bool down = run.PutDown() && run.Carry.UsedSlots == 0 && run.Loot.Any(l => l.Def.Id == "spares" && l.Cell == run.Cmdr.Cell);
        Tap();
        bool again = run.Carry.UsedSlots == 2;
        bot.Go(MercyPlan.Door + Vector2I.Down);
        bot.Hold(() => run.DoorOpen);
        bot.Do("marrow");
        bool arms = run.Carried != null && run.Carry.UsedSlots == 0 && run.Loot.Any(l => l.Def.Id == "spares" && l.Cell.Y < MercyPlan.Bulkhead);
        Tap();
        Check("stores: what is put down can be picked up again, and the captain takes both arms", down && again && arms && run.Carry.UsedSlots == 0);

        var late = new MercyTests.Bot(new MercyRun(With, roll));
        late.Go(new(2, 11)); late.Run.Tick(Dt, Vector2.Zero, true);
        late.Wait(() => false);
        Check("stores: at 00:00 what is still in your hands stays in her", late.Run.Result.Dragged && late.Run.Result.Loot.Count == 0);

        var s = MercyTests.Rig(7410).Sim;
        float shells = s.Shells, fuel = s.Fuel, spares = s.SpareParts;
        var got = new MercyResult();
        got.Saved.Add("renn");
        got.Loot.AddRange(new[] { "shells", "fuel", "spares" });
        MercyBook.Settle(s, got);
        var copy = new TankSim(5);
        copy.Restore(s.Capture(), _ => null);
        Check("stores: what came through the hatch is in the hull's stores, on the card, in the dossier and in the save",
            s.Shells == shells + 6 && s.Fuel == fuel + 2 && s.SpareParts == spares + 2 && s.Events.Peek().Body.Contains("Heavy Cannon Shell Box") && s.Story.Dossier.First(d => d.Id == "mercy_run").Text.Contains("Cutting Fuel")
            && copy.Shells == s.Shells && copy.Fuel == s.Fuel && copy.SpareParts == s.SpareParts);
    }

    /// <summary>Tiles a second along the clear row at the stern.</summary>
    static float Pace(MercyRun run)
    {
        var from = run.Cmdr.Pos;
        var way = from.X < 6f ? Vector2.Right : Vector2.Left;
        for (int i = 0; i < 6; i++) run.Tick(Dt, way, false);
        return from.DistanceTo(run.Cmdr.Pos) / (6 * Dt);
    }

    /// <summary>The point of it: with all five alive there is no time for everybody AND everything.</summary>
    static void Choice()
    {
        var greedy = new MercyTests.Bot(new MercyRun(With, MercyRoll.Everyone()));
        var run = greedy.Run;
        void Fetch(System.Func<MercyLoot, bool> which)
        {
            while (!run.Done && run.Loot.Where(which).Where(l => l.Def.Slots <= run.Carry.FreeSlots).OrderBy(l => run.Cmdr.Pos.DistanceTo(l.Cell)).FirstOrDefault() is { } it)
            {
                greedy.Go(it.Cell);
                run.Tick(Dt, Vector2.Zero, false);
                run.Tick(Dt, Vector2.Zero, true);
                if (run.Loot.Contains(it)) break;
            }
            greedy.Go(MercyPlan.Hatch[1]);
        }
        Fetch(l => l.Cell.Y > MercyPlan.Bulkhead);
        greedy.Do("hask");
        greedy.Go(MercyPlan.Door + Vector2I.Down);
        greedy.Hold(() => run.DoorOpen);
        Fetch(_ => true); Fetch(_ => true); Fetch(_ => true);
        foreach (string id in new[] { "ledger", "log", "renn", "wick", "goat", "marrow" }) greedy.Do(id);
        greedy.Go(MercyPlan.Hatch[1]);
        greedy.Wait(() => false);
        Check("choice: stores first means people are left behind; nobody gets everything out", run.Result.Loot.Count >= 6 && run.Result.Saved.Count < 5, $"{run.Result.Loot.Count} things, {run.Result.Saved.Count} saved");
    }

    static void Book()
    {
        var bot = new MercyTests.Bot(new MercyRun(With, Only("hask", "renn")));
        var run = bot.Run;
        bot.Do("hask");
        bot.Go(MercyPlan.Door + Vector2I.Down);
        bot.Hold(() => run.DoorOpen);
        bot.Do("ledger");
        bool coat = run.Coat.Contains("ledger") && !run.Result.Ledger;
        bot.Go(MercyPlan.Hatch[1]);
        Check("ledger: it is in the captain's chest behind the door, and counts only once it is through the hatch", coat && run.Result.Ledger);

        List<string> Pages(TankSim s) => Lore.Open(s).Select(p => p.Id).Where(id => id.StartsWith("ledger_")).ToList();
        var without = MercyTests.Rig(7420).Sim;
        var r = new MercyResult(); r.Saved.Add("renn");
        MercyBook.Settle(without, r);
        Lore.Unlock(without);
        Check("ledger: left behind, it opens nothing", Pages(without).Count == 0 && without.Story.Dossier.All(d => d.Id != "mercy_ledger") && without.Story.Due.All(d => d.id != "ledger_read"));

        var bad = new List<string>();
        foreach (int first in new[] { 0, 1, 2 })
        {
            var s = MercyTests.Rig(7421 + first).Sim;
            var got = new MercyResult { Ledger = true }; got.Saved.Add("marrow");
            MercyBook.Settle(s, got);
            bool two = Pages(s).SequenceEqual(new[] { "ledger_war", "ledger_apart" }) && s.Story.Dossier.Any(d => d.Id == "mercy_ledger") && s.Story.Due.Any(d => d.id == "ledger_read");
            Effects.Apply(s, StoryData.Event("ledger_read").Options[first].Effects);
            string then = first == 2 ? "ledger_receipt" : "ledger_back_page";
            bool due = s.Story.Due.Any(d => d.id == then) && s.Overnight.Contains("ledger");
            if (first == 2) Effects.Apply(s, StoryData.Event(then).Effects); else Effects.Apply(s, StoryData.Event(then).Options[first].Effects);
            Lore.Unlock(s);
            bool third = Pages(s).Count == 3 && s.Story.Has("proof_chain") && (first == 2 || s.Story.Due.Any(d => d.id == "41-LEDGER"));
            var copy = new TankSim(5);
            copy.Restore(s.Capture(), _ => null);
            if (!two || !due || !third || Pages(copy).Count != 3) bad.Add($"{first}: {two} {due} {third}");
        }
        Check("ledger: carried out, it files its page and opens WHAT HIT US and WHO WE MET, and LAST CALLED follows, whatever is done with the book", bad.Count == 0, string.Join("; ", bad));

        var calls = DataFile.List("res://data/intercom/", "calls", new()).Select(c => c.entry).Where(c => Sv.S(c, "id").StartsWith("bt_ledger")).ToList();
        var topic = CrewRoster.Crewmates().Where(c => !(CrewVoices.Voices[c.Id].Talk.GetValueOrDefault("ledger") is { Length: >= 2 } && CrewVoices.Voices[c.Id].Talk.GetValueOrDefault("ledger_names") is { Length: >= 2 })).Select(c => c.Id).ToList();
        Check("ledger: everybody can be asked about it, before and after the back page, it is raised at breakfast, and it is on the intercom", topic.Count == 0 && calls.Count >= 6 && Briefing.Raised.Contains("ledger"), $"{calls.Count} calls {string.Join(" ", topic)}");
        string words = string.Join(" ", Lore.Pages.Where(p => p.Id.StartsWith("ledger_")).Select(p => p.Text + p.Note)).ToLowerInvariant();
        Check("ledger: it gives figures and never an answer", new[] { "ortho is", "there is no war", "the war is", "simulation", "experiment", "alien" }.All(w => !words.Contains(w)));
    }

    static void Plates()
    {
        TankSim Aboard(Share food, Share water)
        {
            var s = MercyTests.Rig(7430).Sim;
            s.Rations = 200f; s.Water = 200f;
            s.Story.Flags.UnionWith(new[] { "mercy_aboard", "mercy_saved_hask", "mercy_saved_renn", "mercy_saved_goat" });
            s.GuestFood = food; s.GuestWater = water;
            return s;
        }
        var fed = Aboard(Share.Normal, Share.Normal);
        var thin = Aboard(Share.None, Share.Reduced);
        float plates = fed.MercyPlates;
        Check("passengers: two people and a goat are two and a half plates, less when they are given less, and the count goes against a quota",
            plates == 2.5f && thin.MercyPlates == 0f && Mathf.IsEqualApprox(thin.MercyCups, 1.25f) && Mathf.IsEqualApprox(fed.FoodIssue - thin.FoodIssue, 2.5f));
        for (int i = 0; i < 3; i++) { fed.CloseDay(); thin.CloseDay(); }
        float ammo = thin.Ammo, ammoFed = fed.Ammo;
        MercyBook.Night(thin); MercyBook.Night(fed);
        Check("passengers: fed, they bear up and work; starved, they give up, stop working, and the crew feel it",
            fed.SpiritOf("hask") > TankSim.FirstNight && thin.SpiritOf("hask") < TankSim.TooLow && thin.Ammo == ammo && fed.Ammo == ammoFed + 1f && thin.Living.Average(c => c.Stress) > fed.Living.Average(c => c.Stress), $"{fed.SpiritOf("hask")} {thin.SpiritOf("hask")}");
        float low = thin.SpiritOf("hask");
        Passengers.Card(thin, "hask").Options[0].Apply();
        var copy = new TankSim(5);
        copy.Restore(thin.Capture(), _ => null);
        var old = thin.Capture(); old.Remove("guests");
        var before = new TankSim(5);
        before.Restore(old, _ => null);
        Check("passengers: sitting with them helps, plates and spirits are saved, and a v0.21 save loads with a plate each",
            thin.SpiritOf("hask") == low + 10f && copy.SpiritOf("hask") == low + 10f && copy.GuestFood == Share.None && copy.GuestWater == Share.Reduced && before.GuestFood == Share.Normal && before.SpiritOf("hask") == TankSim.FirstNight);
    }
}
