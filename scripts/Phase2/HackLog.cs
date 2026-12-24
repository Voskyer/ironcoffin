using System.Collections.Generic;
using System.Linq;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>One reel of the service drum behind the A.E.G.I.S. terminal: what it holds, how deep the hull must be before it can be pulled,
/// what pulling it costs, and what it is filed against.</summary>
public sealed record Reel(string Id, string Label, int Depth, string[] Requires, string Text, string Claim, string Note, Dict Effects);

/// <summary>The hacked log (v0.30). Once the Commander has had a wire spliced into the terminal's service drum (flag `log_open`, a card in
/// data/aegis/events_hel.json), every layer reached puts one more reel within reach. Pulling a reel is the Commander's choice: it costs what the
/// data says, files a dossier page and sets `log_<id>`. Sealing the drum again (order LOG-SEAL) stops new pulls; what was read stays read.
/// Words: data/lore/hacklog.json. No dice, and nothing here is saved by itself: it is all flags.</summary>
public static class HackLog
{
    public const string Opened = "log_open", Sealed = "log_sealed";
    static Dict _root;
    static List<Reel> _reels;
    static Dict Root => _root ??= DataFile.Files(Lore.Dir, Lore.Errors).Select(f => f.root).FirstOrDefault(r => r.ContainsKey("hacklog")) is { } root ? Sv.D(root, "hacklog") : new Dict();
    public static string Line(string key) => Sv.S(Root, key);
    public static List<Reel> Reels => _reels ??= DataFile.Objects(Root, "reels").Select(d => new Reel(Sv.S(d, "id"), Sv.S(d, "label"), Sv.I(d, "depth", 1), DataFile.Strings(d, "requires"),
        Sv.S(d, "text"), Sv.S(d, "claim"), Sv.S(d, "note"), Sv.D(d, "effects"))).ToList();

    public static string Flag(Reel r) => "log_" + r.Id;
    /// <summary>Has the drum ever been opened? Then the sheet can be looked at.</summary>
    public static bool Known(TankSim s) => s.Story.Has(Opened);
    /// <summary>Is the wire still on it?</summary>
    public static bool Spliced(TankSim s) => Known(s) && !s.Story.Has(Sealed);
    public static bool Pulled(TankSim s, Reel r) => s.Story.Has(Flag(r));
    public static bool InReach(TankSim s, Reel r) => s.March.Layer >= r.Depth && Conditions.All(r.Requires, s);
    public static int Read(TankSim s) => Reels.Count(r => Pulled(s, r));

    /// <summary>Why this reel cannot be pulled now, or "".</summary>
    public static string WhyNot(TankSim s, Reel r) => Pulled(s, r) ? Line("already") : !Spliced(s) ? Line("sealed") : !InReach(s, r) ? Line("deeper") : "";

    public static bool Pull(TankSim s, Reel r)
    {
        if (r == null || WhyNot(s, r) != "") return false;
        s.Story.Flags.Add(Flag(r));
        Effects.Apply(s, r.Effects);
        s.FileRecord("LOG", Flag(r), Line("source"), r.Label, r.Text, r.Claim, r.Note);
        s.Say($"{Line("source")}: {r.Label}. {Line("pulled")}");
        Lore.Unlock(s);
        return true;
    }
}
