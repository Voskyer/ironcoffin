using System.Collections.Generic;
using System.Linq;
using IronCoffin.Phase2;

namespace IronCoffin.Away;

/// <summary>The robot memory boundary (v0.34, lock 64). A machine that belongs to the hull is equipment, not a shipmate:
/// it is on no roll call, eats no plate, has no mood and is nobody's cause for one, and nobody speaks of it by a name unless the Commander
/// has let it be given one (flag <c>robot_named_&lt;id&gt;</c>). What it saw off the hull is on its own spool: the crew know it only once the machine is
/// back on its hook and the spool has been read out (flag <c>spool_&lt;site&gt;</c>), and never if it did not come back.</summary>
public static class RobotMemory
{
    public static string NamedFlag(string id) => "robot_named_" + id;
    public static string LostFlag(string id) => "robot_lost_" + id;
    public static string SpoolFlag(string site) => "spool_" + site;
    /// <summary>The only flag that lets the writing treat a machine as one of the crew. Nothing in the game sets it yet: it is kept free, and checked.</summary>
    public static string MateFlag(string id) => "robot_shipmate_" + id;

    /// <summary>Has the crew been allowed to call it something? The two units in the bays have the names on their plates, once anybody knows of them.</summary>
    public static bool Named(TankSim s, RobotDef r) => r.Role == "heavy" ? s.StewardsKnown : r.Given != "" && s.Story.Has(NamedFlag(r.Id));
    public static bool Shipmate(TankSim s, string id) => s.Story.Has(MateFlag(id));

    /// <summary>What is printed on the sheet and over its head.</summary>
    public static string Name(TankSim s, RobotDef r) => r.Role == "heavy" ? r.Name : Named(s, r) ? r.Given : r.Name;

    /// <summary>What somebody says in a sentence: "Penny", "the crawler", or "the crawler we lost".</summary>
    public static string Word(TankSim s, string id)
    {
        if (AwayData.Robot(id) is not { } r) return "the machine";
        string kind = "the " + r.Name.ToLower();
        if (s.Away.Gone.Contains(id)) return kind + " we lost";
        return Named(s, r) && r.Role != "heavy" ? r.Given[..1] + r.Given[1..].ToLower() : kind;
    }

    /// <summary>The machine is back on its hook: now, and only now, the crew have what it saw.</summary>
    public static void Dock(TankSim s, SiteDef site, Member m)
    {
        if (!m.Robot || m.Lost || m.Spool.Count == 0) return;
        string what = string.Join(" ", m.Spool);
        s.Story.Flags.Add(SpoolFlag(site.Id));
        s.FileRecord("LOG", $"spool_{site.Id}_{m.Id}", m.Bot.Name + ", SPOOL", site.Name, what, "", "Read off the spool on the hook in 3-D. Nobody was there to see it.");
        s.Say(AwayData.Line("spool", m.Name, "what", what));
        m.Spool.Clear();
    }

    /// <summary>It did not come back: what it saw stays where it is, and nothing aboard can ask for it again.</summary>
    public static void Lose(TankSim s, Member m)
    {
        if (!m.Robot || m.Bot.Role == "heavy") return; // a unit that stops is carried home: it belongs to somebody else
        s.Away.Gone.Add(m.Id);
        s.Story.Flags.Add(LostFlag(m.Id));
        m.Spool.Clear();
        s.Say(AwayData.Line("robot_lost", m.Name));
    }

    /// <summary>Anything that treats a machine as a person, or remembers what it never brought home. Empty is right.</summary>
    public static List<string> Stale(TankSim s)
    {
        var bad = new List<string>();
        var ids = AwayData.Robots.Where(r => r.Role != "heavy").Select(r => r.Id).ToHashSet();
        foreach (var c in s.Humans) if (ids.Contains(c.Id)) bad.Add($"{c.Id} is on the roll call");
        foreach (string id in s.Passengers) if (ids.Contains(id)) bad.Add($"{id} is a passenger");
        foreach (string id in ids)
        {
            if (Shipmate(s, id) && s.Away.Gone.Contains(id)) bad.Add($"{id} is a shipmate and was lost");
            if (s.Story.Flags.Any(f => f.StartsWith("mercy_saved_" + id) || f == "recruit_" + id + "_aboard")) bad.Add($"{id} has a person's flag");
        }
        foreach (var site in AwayData.Sites)
            if (s.Story.Has(SpoolFlag(site.Id)) && !s.Story.Dossier.Any(d => d.Id.StartsWith($"spool_{site.Id}_"))) bad.Add($"spool of {site.Id} is known and was never read out");
        if (s.Away.Run is { } run)
            foreach (var m in run.Party.Where(m => m.Robot && m.Lost && m.Spool.Count > 0)) bad.Add($"{m.Id} is lost and its spool is still held");
        return bad;
    }
}
