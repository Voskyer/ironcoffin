using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace IronCoffin.Phase2;

/// <summary>What the hull is like once A.E.G.I.S. has been taken out of her (v0.32). Nobody sends orders, counts compliance or audits a plate;
/// nothing written may have the terminal speak; and what it did unseen has to be done by hand.</summary>
public static class Silence
{
    static readonly Regex Voice = new(@"A\.E\.G\.I\.S|(?<!\b[Hh]er |\b[Tt]heir )\bterminal\b|\bprinter\b|\bTERMINAL\b", RegexOptions.Compiled);

    /// <summary>Does this text need a terminal that answers?</summary>
    public static bool Speaks(string text) => Voice.IsMatch(text);

    /// <summary>A notice printed in capitals is the terminal's own hand.</summary>
    public static bool Printed(string text) => text.Count(char.IsUpper) > 2 * text.Count(char.IsLower);

    /// <summary>Something that was written for a hull with a terminal in it, and does not say what it is like without one.</summary>
    public static bool Mutes(TankSim s, StoryEntry e, IEnumerable<StoryOption> options = null) =>
        s.Dark && !e.Requires.Contains(TankSim.DarkFlag) && (options?.All(o => Speaks(o.Label)) == true || Speaks(Inline.Read(e.Title + " " + e.Text, s)));

    /// <summary>What stood on Deck 1 as the terminal is where the crew keep their own log now.</summary>
    public static void Relabel(TankSim s, IEnumerable<Station> stations)
    {
        if (!s.Dark || stations.FirstOrDefault(x => x.Id == "terminal") is not { } desk || desk.Name == Shutdown.Line("station")) return;
        (desk.Name, desk.Effect) = (Shutdown.Line("station"), Shutdown.Line("station_hint"));
    }

    /// <summary>Lines somebody can say now. In a dark hull nobody speaks of the terminal as if it were there; if that leaves nothing, they speak of the quiet.</summary>
    public static string[] Spoken(TankSim s, string[] pool, string[] quiet)
    {
        if (!s.Dark) return pool;
        var left = pool.Where(l => !Speaks(l)).ToArray();
        return left.Length > 0 || pool.Length == 0 || quiet.Length == 0 ? left.Length > 0 ? left : pool : quiet;
    }
}

public sealed partial class TankSim
{
    public const string DarkFlag = "aegis_dark";
    /// <summary>The terminal has been taken out. For good: nothing in the game puts it back.</summary>
    public bool Dark => Story.Has(DarkFlag);

    float _compliance = 60f;
    /// <summary>What A.E.G.I.S. thinks of the Commander. When there is nobody left to think it, the figure stays where it was.</summary>
    public float Compliance { get => _compliance; set { if (!Dark) _compliance = value; } }

    /// <summary>Wires left hanging behind the terminal: torn out, or moved while somebody was listening to it.</summary>
    public bool LooseWires => Dark && !Story.Has("aegis_clean") && !Story.Has("wires_traced");
    /// <summary>Somebody keeps the log by hand where the terminal stood, and reads the core and the pumps as it did.</summary>
    public bool LogKept => Staffed("terminal") || RoundsIn(IronCoffin.Core.Zone.Engineering);
    public const float ByHand = 3f, ByHandLoose = 6f;
    /// <summary>The heat that nobody trims any more: only when the core and the log are both left alone.</summary>
    float ManualDrift => !Dark || StandingDown || LogKept ? 0f : LooseWires ? ByHandLoose : ByHand;
}
