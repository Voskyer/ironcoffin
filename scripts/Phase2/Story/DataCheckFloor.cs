using System.Collections.Generic;
using System.Linq;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>The part of the proof-read that covers the hull's drawing (v0.31): every sealed door is on it under a wrong name, every place can be
/// put right some day, the beds add up to forty, and nothing is drawn outside the three real plans.</summary>
public static partial class DataCheck
{
    static void Floor(List<(string file, Dict root)> roots)
    {
        var plan = Lists["floorplan"];
        var lines = roots.Where(r => r.root.ContainsKey("floorlog")).ToList();
        if (lines.Count != 1) { _bad.Add($"lore: one \"floorlog\" needed, {lines.Count} found"); return; }
        foreach (string line in new[] { "title", "source", "hint", "masked", "doubted", "true", "off_deck", "off_none", "berths" })
            if (Sv.S(Sv.D(lines[0].root, "floorlog"), line).Length == 0) Bad(lines[0].file, $"floorlog: the line \"{line}\" is missing");
        int berths = 0;
        var taken = new HashSet<(int, int, int)>();
        foreach (var (file, e) in plan)
        {
            string id = Sv.S(e, "id");
            int deck = Sv.I(e, "deck", -1);
            if (DataFile.Strings(e, "reveal").Length == 0) Bad(file, $"{id}: nothing ever puts it right (\"reveal\" is empty)");
            if (Sv.S(e, "filed").Length > 34 || Sv.S(e, "label").Length > 34) Bad(file, $"{id}: names on the drawing are 34 letters at most");
            if (FloorLog.RealDeck(deck))
            {
                var at = e.ContainsKey("at") ? e["at"].AsGodotArray() : new();
                if (at.Count != 2 || TankLayout.Plan[deck - 1].At(at[0].AsInt32(), at[1].AsInt32()) == ' ') { Bad(file, $"{id}: \"at\" is not on the plan of deck {deck}"); continue; }
                if (!taken.Add((deck, at[0].AsInt32(), at[1].AsInt32()))) Bad(file, $"{id}: two places on one cell of deck {deck}");
            }
            else if (e.ContainsKey("at")) Bad(file, $"{id}: deck {deck} is only on the drawing, so it has no cell");
            if (!e.ContainsKey("berths")) continue;
            var b = e["berths"].AsGodotArray();
            if (b.Count != 2 || b[1].AsInt32() > b[0].AsInt32()) { Bad(file, $"{id}: \"berths\" is [drawn, found], never more found than drawn"); continue; }
            berths += b[0].AsInt32();
        }
        if (berths != FloorLog.CrewOfRecord) _bad.Add($"lore: the drawing has {berths} berths, not {FloorLog.CrewOfRecord}");
        foreach (var d in TankLayout.Doors)
            if (plan.All(e => !DataFile.Strings(e.entry, "reveal").Contains(Rooms.Flag(d.id)))) _bad.Add($"lore: door {d.id} is not on the hull's drawing");
    }
}
