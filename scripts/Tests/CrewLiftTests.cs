using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>v0.25: the crew lift. One armoured cage through Decks 1 to 3 with one gate; everybody who changes decks steps in, rides and steps out;
/// nobody jumps, nobody gets in through the bars, nobody is left in it. `crewlift` in the smoke run.</summary>
public static class CrewLiftTests
{
    const double Dt = 1.0 / 30.0;

    public static void Pure()
    {
        var decks = TankLayout.BuildAll();
        var (inside, front) = CrewLift.Gate;
        var bad = new List<string>();
        for (int d = 0; d < Rooms.First; d++)
        {
            var g = decks[d];
            var shaft = Enumerable.Range(0, g.Height).SelectMany(y => Enumerable.Range(0, g.Width).Select(x => new Vector2I(x, y))).Where(c => g.At(c) == 'L').ToList();
            if (shaft.Count != 4 || !shaft.Contains(inside) || shaft.Min(c => c.X) != 8 || shaft.Min(c => c.Y) != 14) bad.Add($"deck {d + 1}: the shaft is not the same four cells");
            if (!g.Walkable(front) || g.At(front) == 'L') bad.Add($"deck {d + 1}: no floor in front of the gate");
            // the only step into the shaft is the one through the gate
            foreach (var c in shaft)
                foreach (var n in new[] { Vector2I.Left, Vector2I.Right, Vector2I.Up, Vector2I.Down }.Select(o => c + o).Where(n => !shaft.Contains(n) && g.Walkable(n)))
                    if (g.Passable(n, c) != (c == inside && n == front)) bad.Add($"deck {d + 1}: {n} to {c}");
            if (TankLayout.BuildStations().Any(s => s.Deck == d && (s.Access.Contains(front) || s.Access.Any(shaft.Contains)))) bad.Add($"deck {d + 1}: a post stands in the lift's way");
            if (g.IsProp(front.X, front.Y)) bad.Add($"deck {d + 1}: something stands in front of the gate");
            var path = Pathfinder.FindPath(decks, GridPos.Of(d, front), GridPos.Of((d + 1) % 3, front));
            if (path.Count == 0 || path[0].Cell != inside || path[^2].Cell != inside) bad.Add($"deck {d + 1}: the way to another deck does not lead through the gate");
        }
        Check("crew lift: the same four cells on every deck, one gate on the starboard side, no other way in, and no post or prop in its way", bad.Count == 0, string.Join("; ", bad.Take(5)));
        Check("crew lift: a cage of its own for each deck and a car, none of them the cargo lift's pictures",
            Enumerable.Range(1, 3).All(d => Art.Exists($"props/crew_lift_{d}") && Art.Tex($"props/crew_lift_{d}").GetSize() == new Vector2(128, 160)) && Art.Exists("props/crew_lift_car")
            && Enumerable.Range(1, 3).Select(d => FileAccess.GetMd5($"res://assets/art/props/crew_lift_{d}.png")).Append(FileAccess.GetMd5("res://assets/art/props/cargo_lift.png")).Distinct().Count() == 4);
    }

    public static void Run(Main main)
    {
        main.StartScramble();
        foreach (var p in main.State.Crew) p.Status = CrewStatus.Boarded;
        main.StartTank();
        var t = main.Tank;
        var (s, c) = (t.Sim, t.Cycle);
        c.StoryChance = 0f; c.BroadcastChance = 0f; s.ContactChance = 0f;
        for (int i = 0; i < 60 * 30 && !t.Planning; i++)
        {
            t.Tick(Dt);
            if (c.Phase == DayPhase.Morning) { if (t.Aegis.AwaitingReply) t.Aegis.Answer(OrderReply.Obey); c.CloseTerminal(); }
            if (c.Phase == DayPhase.Briefing) { while (c.Briefing.Current is { } line) c.Briefing.Answer(line, 0); c.EndBriefing(); }
            if (c.Phase == DayPhase.Event) c.Choose(c.Current.Options.FindLastIndex(o => o.Enabled));
        }
        t.CareOpen = false;
        var print = Json.Stringify(Strip(s.Capture()));
        var (inside, front) = CrewLift.Gate;
        var hale = t.Crew.First(p => p.IsCommander);
        var posts = new[] { "radar", "replicator", "reactor" }; // one on each deck
        var bad = new List<string>();
        int rides = 0;

        // every pair of decks, there and back, watched every frame
        foreach (var (from, to) in new[] { (2, 0), (0, 1), (1, 2), (2, 1), (1, 0), (0, 2) })
        {
            hale.PlaceAt(from, front + new Vector2I(2, 0));
            for (int i = 0; i < 30; i++) t.Tick(Dt);
            t.Assign(hale, t.StationById(posts[to]));
            bool stepped = false, shut = false, moved = false, opened = false, dark = false, out_ = false;
            int trips = t.Car.Trips;
            for (int i = 0; i < 40 * 30 && (hale.IsMoving || t.Car.Has(hale)); i++)
            {
                var (was, deck) = (hale.Pos, hale.Deck);
                bool rode = t.Car.Has(hale);
                t.Tick(Dt);
                bool rides_ = t.Car.Has(hale);
                if (hale.Deck != deck && !(rode && t.Car.Now == CrewLift.Stage.Moving)) bad.Add($"{from + 1} to {to + 1}: changed deck outside a moving car");
                if (hale.Deck == deck && hale.Pos.DistanceTo(was) > 0.5f) bad.Add($"{from + 1} to {to + 1}: jumped {hale.Pos.DistanceTo(was):0.0} tiles");
                if (!rode && rides_ && (t.Car.GapAt(deck) < 0.9f || was.DistanceTo(front) > 0.1f)) bad.Add($"{from + 1} to {to + 1}: boarded through the bars");
                if (CrewLift.Caged(hale) && !rides_ && !rode && t.Car.GapAt(hale.Deck) < 0.9f) bad.Add($"{from + 1} to {to + 1}: in the shaft with the gate shut and no car");
                stepped |= rides_ && hale.Anim.Action == CrewAction.Walk && hale.Deck == from;
                shut |= rides_ && t.Car.Now == CrewLift.Stage.Closing && t.Car.Gap is > 0.05f and < 0.95f;
                moved |= rides_ && t.Car.Now == CrewLift.Stage.Moving && t.Car.At % 1f is > 0.2f and < 0.8f && t.Car.Gap == 0f;
                dark |= rides_ && t.Car.Now == CrewLift.Stage.Moving && Mathf.Abs(hale.Anim.Lift) > 20f;
                opened |= rides_ && t.Car.Now == CrewLift.Stage.Opening && hale.Deck == to;
                out_ |= !rides_ && rode && hale.Deck == to && t.Car.GapAt(to) >= 0.99f;
            }
            if (!(stepped && shut && moved && dark && opened && out_)) bad.Add($"{from + 1} to {to + 1}: in {stepped}, gate {shut}, travel {moved}, seen moving {dark}, opening {opened}, out {out_}");
            if (hale.Deck != to || !hale.OnStation || t.Car.Has(hale) || CrewLift.Caged(hale)) bad.Add($"{from + 1} to {to + 1}: did not arrive at {posts[to]}");
            rides += t.Car.Trips - trips;
        }
        Check("crew lift scene: between every pair of decks the Commander walks to the gate, steps in, the gate closes, the car travels, the gate opens and the Commander steps out and goes to work", bad.Count == 0 && rides >= 6, $"{rides} trips. {string.Join("; ", bad.Take(4))}");

        // everybody at once: four to a car, a queue at the gate, nobody on top of anybody
        bad.Clear();
        var all = t.Crew.Where(p => !p.Inert).ToList();
        foreach (var p in all) { p.Forced = null; p.Zone = Zone.Engineering; p.Shift = ShiftKind.Day; p.PlaceAt(0, new Vector2I(7 + all.IndexOf(p) % 4, 9 + all.IndexOf(p) / 4)); }
        t.Replan();
        int most = 0; bool queued = false;
        for (int i = 0; i < 80 * 30 && (i < 90 || all.Any(p => p.IsMoving || t.Car.Has(p))); i++)
        {
            t.Tick(Dt);
            most = Mathf.Max(most, t.Car.Aboard);
            var waiting = all.Where(p => p.Deck == 0 && !t.Car.Has(p) && !p.IsMoving == false && p.Pos.DistanceTo(p.Cell) < 0.02f && p.Pos.DistanceTo(front) < 3.5f && p.Path.Any(n => n.Deck != 0)).ToList();
            queued |= waiting.Count >= 2;
            if (waiting.GroupBy(p => p.Cell).Any(k => k.Count() > 1)) bad.Add("two people wait on one cell");
            if (all.Any(p => CrewLift.Caged(p) && !t.Car.Has(p) && !p.IsMoving)) bad.Add("somebody stands in the shaft");
        }
        Check("crew lift scene: the whole crew sent below together queue one to a cell, ride four at a time and all get where they were going", bad.Count == 0 && most == CrewLift.Room && queued && all.All(p => !p.IsMoving && !t.Car.Has(p) && !CrewLift.Caged(p)) && all.Count(p => p.Deck != 0) >= 6, $"most aboard {most}, queued {queued}, {all.Count(p => p.Deck != 0)} of {all.Count} rode. {string.Join("; ", bad.Distinct().Take(3))}");

        // a ride cut short by the game (a watch settles, a save loads) leaves nobody in the car
        hale.PlaceAt(2, front); t.Assign(hale, t.StationById("radar"));
        for (int i = 0; i < 20 * 30 && !(t.Car.Has(hale) && t.Car.Now == CrewLift.Stage.Moving); i++) t.Tick(Dt);
        bool midway = t.Car.Has(hale);
        hale.PlaceAt(1, new Vector2I(8, 8));
        t.Tick(Dt);
        bool freed = !t.Car.Has(hale) && hale.Deck == 1;
        hale.PlaceAt(1, inside); t.Assign(hale, t.StationById("reactor")); // found standing in the shaft, as an old save might have it
        for (int i = 0; i < 30 * 30 && (hale.IsMoving || t.Car.Has(hale)); i++) t.Tick(Dt);
        Check("crew lift scene: put somewhere else in the middle of a ride they are simply there, and somebody found in the shaft is taken on by the car", midway && freed && hale.Deck == 2 && hale.OnStation);
        for (int i = 0; i < 12 * 30; i++) t.Tick(Dt);
        Check("crew lift scene: it changes nothing in the simulation, rolls no dice and is not saved", Json.Stringify(Strip(s.Capture())) == print && !print.Contains("crewlift"), "");
        Check("crew lift scene: the cage has its own callout, and the deck keys still show one deck at a time", CrewLiftArt.Over(0, Iso.ToScreen(new Vector2(8.5f, 14.5f)) - new Vector2(0, 40)) && !CrewLiftArt.Over(Outing.Deck, Iso.ToScreen(new Vector2(8.5f, 14.5f))) && t.Car.Status.Contains("DECK"));
        SaveGame.Delete();
    }

    /// <summary>What moving people about by hand changes anyway: where they are and what they are posted to.</summary>
    static Godot.Collections.Dictionary Strip(Godot.Collections.Dictionary d) { foreach (string k in new[] { "crew", "seed", "anim" }) d.Remove(k); return d; }
}
