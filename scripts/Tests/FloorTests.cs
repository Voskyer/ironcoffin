using System.Collections.Generic;
using System.Linq;
using IronCoffin.Core;
using IronCoffin.Phase2;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>The hull's drawing (v0.31), smoke part `floor`: everything nobody has checked is shown as it was filed and nothing gives it away,
/// each place is put right by its own door, reel or find, the forty berths add up, and the hull has three decks whatever the drawing says.</summary>
public static class FloorTests
{
    public static void Run()
    {
        var s = DescentTests.At("relay_mast");
        var all = FloorLog.All;
        var hidden = all.Where(e => FloorLog.State(s, e) == PlanState.Masked).ToList();
        Check("floor: on the first days every sealed door, both false decks and the spare cells are masked", TankLayout.Doors.Length == 9 && all.Where(e => e.Reveal.Any(r => r.StartsWith("door_open_"))).Except(hidden).All(e => e.Id == "fp_3d") && all.Where(e => !FloorLog.RealDeck(e.Deck) || e.Id == "fp_cells").All(hidden.Contains), hidden.Count.ToString());
        Check("floor: a masked place prints what was filed and not a word of what is there", hidden.All(e => FloorLog.Caption(s, e) == e.Filed && !FloorLog.Text(s, e).Contains(e.Label) && !FloorLog.Text(s, e).Contains(e.Note)));

        var bad = new List<string>();
        foreach (var e in all)
            foreach (string test in e.Reveal.Where(r => !r.Contains(">=")))
            {
                var t = DescentTests.At("relay_mast");
                t.Story.Flags.Remove(test);
                var before = all.Where(o => FloorLog.State(t, o) == PlanState.True).ToList();
                t.Story.Flags.Add(test);
                var now = all.Where(o => FloorLog.State(t, o) == PlanState.True).Except(before).ToList();
                if (now.Count == 0 || now.Any(o => !o.Reveal.Contains(test)) || !FloorLog.Text(t, e).Contains(e.Note) || !FloorLog.Text(t, e).Contains(e.Filed)) bad.Add($"{e.Id}/{test}: {now.Count}");
            }
        Check("floor: each door, reel and find puts its own place right and no other", bad.Count == 0, string.Join("; ", bad.Take(4)));

        var ear = DescentTests.At("relay_mast");
        var annex = all.First(e => e.Id == "fp_1a");
        Bulkheads.Card(ear, Bulkheads.All.First(d => d.Id == "1a")).Options[0].Apply();
        Check("floor: listening at a door puts a question mark on the drawing, and gives nothing else away", FloorLog.State(ear, annex) == PlanState.Doubted && FloorLog.Caption(ear, annex).EndsWith("(?)") && !FloorLog.Text(ear, annex).Contains(annex.Label));

        var (found, cut, open) = FloorLog.Berths(s);
        s.Story.Flags.Add("door_open_2a");
        var (found2, cut2, open2) = FloorLog.Berths(s);
        Check("floor: built for 40 is nine beds and a number until 2-A is opened, then 29 beds and 11 cut out", (found, cut, open) == (9, 0, 31) && (found2, cut2, open2) == (29, 11, 0), $"{found}/{cut}/{open} {found2}/{cut2}/{open2}");
        Check("floor: the hull stays three decks: the others are on the drawing only", TankLayout.DeckNames.Length == 3 && FloorLog.Levels.Except(new[] { 1, 2, 3 }).SequenceEqual(new[] { 0, 4 }) && FloorLog.On(4).Concat(FloorLog.On(0)).All(e => e.Reveal.All(r => r.StartsWith("log_"))));
        Check("floor: every reel the drawing waits for is on the drum", all.SelectMany(e => e.Reveal).Where(r => r.StartsWith("log_") && r != HackLog.Opened).All(r => HackLog.Reels.Any(x => HackLog.Flag(x) == r)));
    }
}
