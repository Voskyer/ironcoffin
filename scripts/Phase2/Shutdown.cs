using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>How the terminal came out: by the sheet with nobody fooled / by the sheet, but it was believed at least once / torn out by the cables.</summary>
public enum DarkKind { None, Clean, Scarred, Torn }

/// <summary>Taking A.E.G.I.S. out, one drawer at a time (v0.32). The words are cards in data/aegis/events_dark.json; the effect `shutdown` tells this
/// class what was done. It keeps the tally that the later circles ask about, and it is the only thing that can turn the hull dark.</summary>
public sealed class Shutdown
{
    public const int Drawers = 8;
    /// <summary>What the effect may say.</summary>
    public static readonly string[] Steps = { "start", "pull", "scar", "tear", "finish", "halt", "keep" };

    readonly TankSim _s;
    public Shutdown(TankSim s) => _s = s;

    /// <summary>Drawers out now, how often it was believed this time, how often it has been started, and when and how deep it ended.</summary>
    public int Pulled { get; private set; }
    public int Scars { get; private set; }
    public int Tries { get; private set; }
    public int Day { get; private set; }
    public int Circle { get; private set; }
    public DarkKind How => !_s.Dark ? DarkKind.None : _s.Story.Has("aegis_torn") ? DarkKind.Torn : _s.Story.Has("aegis_scarred") ? DarkKind.Scarred : DarkKind.Clean;

    public void Do(string step)
    {
        if (_s.Dark) return;
        switch (step)
        {
            case "start": Pulled = Scars = 0; Tries++; Ballot.Settle(_s, true); break;
            case "keep": Ballot.Settle(_s, false); break;
            case "pull": Pulled++; break;
            case "scar": Pulled++; Scars++; break;
            case "halt": Pulled = 0; break; // the drawers go back in, and so does what was taken from it
            case "finish": Pulled = Drawers; Over(Scars == 0 ? "aegis_clean" : "aegis_scarred"); break;
            case "tear": Pulled = Drawers; Over("aegis_torn"); break;
        }
    }

    void Over(string how)
    {
        Day = _s.Day; Circle = _s.March.Layer;
        _s.Story.Flags.Remove("aegis_kept");
        _s.Story.Flags.Add(how);
        _s.Story.Flags.Add(TankSim.DarkFlag);
        // nobody is left to be obeyed: no order, no quota, and the two in the bays have only the Commander to listen to
        _s.QuotaDays = 0;
        _s.Story.Pressure = 0f;
        _s.Story.Locked.Clear();
        _s.Story.Due.RemoveAll(d => StoryData.Order(d.id) != null);
        if (_s.Story.Stage > StewardStage.Docile) _s.Story.Stage = StewardStage.Docile;
        _s.FileRecord("LOG", "aegis_dark", Lore.Designation, Line("page_title"), Line("page_" + how), Line("page_claim"), Line("page_note"));
        _s.Say(Line("over"));
    }

    public Dict Capture() => new() { ["pulled"] = Pulled, ["scars"] = Scars, ["tries"] = Tries, ["day"] = Day, ["circle"] = Circle };
    /// <summary>A save from before v0.32 has none of this.</summary>
    public void Restore(Dict d) { Pulled = Sv.I(d, "pulled"); Scars = Sv.I(d, "scars"); Tries = Sv.I(d, "tries"); Day = Sv.I(d, "day"); Circle = Sv.I(d, "circle"); }

    // ---------- words ----------
    static Dict _root;
    static Dict Root => _root ??= DataFile.Files(Lore.Dir, new List<string>()).Select(f => f.root).FirstOrDefault(r => r.ContainsKey("shutdown")) is { } r ? Sv.D(r, "shutdown") : new Dict();
    public static string Line(string key) => Sv.S(Root, key);
    public static string[] Lines(string key) => DataFile.Strings(Root, key);
    /// <summary>What one person says as they put their bean or their button in the bowl.</summary>
    public static string Says(string who, bool forIt) => Sv.S(Sv.D(Sv.D(Root, "ballot"), who), forIt ? "out" : "stay");
}

/// <summary>Who wants the terminal out. Worked out from who they are and what they have seen, never rolled: asked twice on the same day the crew say the same.</summary>
public static class Ballot
{
    public static bool ForIt(TankSim s, CrewMember c) => Score(s, c) > 0f;

    public static float Score(TankSim s, CrewMember c)
    {
        var st = s.Story;
        float n = -16f - 45f * TankSim.Lean(c.Belief) - 0.2f * st.Alignment + 1.2f * Mathf.Min(12, st.Proofs) + 0.12f * (c.Trust - 50f);
        if (st.Has("rig_read_out")) n += 10f;
        if (st.Has("rig_ate_in_front")) n += 6f;
        if (st.Has("rig_trays_burned")) n -= 8f;
        if (st.Has("aegis_bought")) n += 12f;
        if (c.Stress > 70f) n -= 8f; // a frightened person does not turn a light off
        if (c.Id == "rook") n += st.Has("rook_turned") ? 70f : -30f;
        return n;
    }

    public static (List<CrewMember> outs, List<CrewMember> stays) Count(TankSim s)
    {
        var crew = s.Living.Where(c => !c.IsCommander).OrderByDescending(c => Mathf.Abs(Score(s, c))).ThenBy(c => c.Id, System.StringComparer.Ordinal).ToList();
        return (crew.Where(c => ForIt(s, c)).ToList(), crew.Where(c => !ForIt(s, c)).ToList());
    }

    public static string Tally(TankSim s)
    {
        var (outs, stays) = Count(s);
        return Shutdown.Line(outs.Count > stays.Count ? "tally_out" : outs.Count == stays.Count ? "tally_even" : "tally_stay").Replace("%OUT%", Beans(outs.Count, "bean")).Replace("%STAY%", Beans(stays.Count, "button"));
    }
    static string Beans(int n, string what) => $"{(n == 0 ? "no" : n < Words.Length ? Words[n] : n.ToString())} {what}{(n == 1 ? "" : "s")}";
    static readonly string[] Words = { "", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve", "thirteen", "fourteen", "fifteen", "sixteen", "seventeen", "eighteen", "nineteen", "twenty" };
    public static string Said(TankSim s) => Shutdown.Line(Count(s) is var (o, k) && o.Count >= k.Count ? "with_them" : "against_them");

    /// <summary>The loudest three at the table: two of the larger side and one of the other, each with their own words.</summary>
    public static IEnumerable<Counsel> Loudest(TankSim s, int outAt, int stayAt)
    {
        var (outs, stays) = Count(s);
        bool most = outs.Count >= stays.Count;
        foreach (var c in outs.Take(most ? 2 : 1)) yield return new Counsel(c, s.Fill(Shutdown.Says(c.Id, true)), 0, outAt);
        foreach (var c in stays.Take(most ? 1 : 2)) yield return new Counsel(c, s.Fill(Shutdown.Says(c.Id, false)), 0, stayAt);
    }

    /// <summary>The Commander has decided. Whoever voted the other way remembers it, more so if they were the larger side.</summary>
    public static void Settle(TankSim s, bool shut)
    {
        var (outs, stays) = Count(s);
        var (won, lost) = shut ? (outs, stays) : (stays, outs);
        foreach (var c in won) TankSim.Mood(c, trust: 3f);
        foreach (var c in lost) TankSim.Mood(c, trust: lost.Count > won.Count ? -8f : -4f, resentment: lost.Count > won.Count ? 8f : 4f);
    }
}

public sealed partial class TankSim
{
    Shutdown _shutdown;
    public Shutdown Shutdown => _shutdown ??= new Shutdown(this);
}
