using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>What the crew know of one place on the hull's drawing.</summary>
public enum PlanState { Masked, Doubted, True }

/// <summary>One place on the drawing: what A.E.G.I.S. has written there, what is really there, and what has to happen before anybody knows.
/// Deck 1 to 3 is a real deck and At a cell of its plan; any other number is a level only the drawing claims.</summary>
public sealed record PlanEntry(string Id, int Deck, Vector2I At, string Filed, string FiledNote, string Label, string Note, string[] Reveal, string[] Doubt, int Drawn, int Found);

/// <summary>The hull's own drawing (v0.31, key B). It was issued wrong on purpose: rooms drawn as steel, beds that were cut out, two decks that are
/// not there. A place stays as filed until ONE of its `reveal` tests holds (a door opened, a reel read, a scan); nothing on the sheet ever says
/// that a masked line is hiding something. The hull is never larger than its three decks: what the drawing has too much of was cut out.
/// Every file in data/lore/ may hold a "floorplan" list, so a new room brings its own line. No dice, nothing saved: it is all flags.</summary>
public static class FloorLog
{
    public const int CrewOfRecord = 40;
    static Dict _lines;
    static List<PlanEntry> _all;
    static Dict Lines => _lines ??= DataFile.Files(Lore.Dir, Lore.Errors).Select(f => f.root).FirstOrDefault(r => r.ContainsKey("floorlog")) is { } root ? Sv.D(root, "floorlog") : new Dict();
    public static string Line(string key) => Sv.S(Lines, key);

    public static List<PlanEntry> All => _all ??= DataFile.List(Lore.Dir, "floorplan", Lore.Errors).Select(e => Read(e.entry)).ToList();
    static PlanEntry Read(Dict d)
    {
        var at = d.ContainsKey("at") ? d["at"].AsGodotArray() : new Godot.Collections.Array { -1, -1 };
        var berths = d.ContainsKey("berths") ? d["berths"].AsGodotArray() : new Godot.Collections.Array { 0, 0 };
        return new PlanEntry(Sv.S(d, "id"), Sv.I(d, "deck", 1), new(at[0].AsInt32(), at[1].AsInt32()), Sv.S(d, "filed"), Sv.S(d, "filed_note"), Sv.S(d, "label"), Sv.S(d, "note"),
            DataFile.Strings(d, "reveal"), DataFile.Strings(d, "doubt"), berths[0].AsInt32(), berths[1].AsInt32());
    }

    public static bool RealDeck(int deck) => deck >= 1 && deck <= TankLayout.DeckNames.Length;
    /// <summary>Every level the drawing claims, top to bottom.</summary>
    public static List<int> Levels => All.Select(e => e.Deck).Concat(Enumerable.Range(1, TankLayout.DeckNames.Length)).Distinct().OrderBy(d => d).ToList();
    public static List<PlanEntry> On(int deck) => All.Where(e => e.Deck == deck).ToList();

    public static PlanState State(TankSim s, PlanEntry e) =>
        e.Reveal.Any(r => Conditions.Met(r, s)) ? PlanState.True : e.Doubt.Any(r => Conditions.Met(r, s)) ? PlanState.Doubted : PlanState.Masked;

    /// <summary>What the sheet prints beside the mark. A masked place gives only what was filed.</summary>
    public static string Caption(TankSim s, PlanEntry e) => State(s, e) switch { PlanState.True => e.Label, PlanState.Doubted => e.Filed + " (?)", _ => e.Filed };

    /// <summary>What a click on the line reads out.</summary>
    public static string Text(TankSim s, PlanEntry e) => State(s, e) switch
    {
        PlanState.True => $"{Line(RealDeck(e.Deck) ? "true" : "off_none")}\n{e.Label}. {e.Note}\n\nTHE DRAWING SAYS: {e.Filed}. {e.FiledNote}",
        PlanState.Doubted => $"{Line("doubted")}\n\nTHE DRAWING SAYS: {e.Filed}. {e.FiledNote}",
        _ => $"{Line(RealDeck(e.Deck) ? "masked" : "off_deck")}\n\nTHE DRAWING SAYS: {e.Filed}. {e.FiledNote}",
    };

    /// <summary>Beds: how many the crew have counted, how many of the forty are known to have been cut out, how many nobody has looked for.</summary>
    public static (int found, int cut, int open) Berths(TankSim s)
    {
        var known = All.Where(e => e.Drawn > 0 && State(s, e) == PlanState.True).ToList();
        int found = known.Sum(e => e.Found), cut = known.Sum(e => e.Drawn - e.Found);
        return (found, cut, CrewOfRecord - found - cut);
    }
    public static string BerthLine(TankSim s)
    {
        var (found, cut, open) = Berths(s);
        return Line("berths").Replace("%FOUND%", found.ToString()).Replace("%CUT%", cut.ToString()).Replace("%OPEN%", open.ToString());
    }
}
