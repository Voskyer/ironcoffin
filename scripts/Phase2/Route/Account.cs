using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>The account of the run (v0.31): a page in the dossier with a line for each circle and one for everybody met on the way, written when
/// the descent comes to an end and brought up to date after each standing order walked since. It only reads what was done: no dice, no stats, and
/// nothing saved but the page itself. Words: data/story/account.json and data/lore/survivors.json.</summary>
public static class Account
{
    public const string Page = "account";
    static Dict _root;
    static Dict Root => _root ??= DataFile.Files(StoryData.StoryDir, new List<string>()).Select(f => f.root).FirstOrDefault(r => r.ContainsKey(Page)) is { } root ? Sv.D(root, Page) : new Dict();
    public static string Line(string key) => Sv.S(Root, key);

    /// <summary>One line for each circle that has been walked to its end: the first one that fits what was done there.</summary>
    public static List<string> Circles(TankSim s) => DataFile.Objects(Root, "lines").Where(l => s.March.Done.Contains(Sv.S(l, "mission")))
        .Select(l => $"{March.Roman(Sv.I(l, "circle"))}  {First(s, l, "says")} {First(s, l, "also")}".TrimEnd()).ToList();
    static string First(TankSim s, Dict line, string key) => DataFile.Objects(line, key).Where(v => Conditions.All(DataFile.Strings(v, "requires"), s)).Select(v => s.Fill(Sv.S(v, "text"))).FirstOrDefault();

    /// <summary>One line for everybody who was met.</summary>
    public static List<string> People(TankSim s) => Survivors.All.Select(p => Sv.S(p.Says, Survivors.State(s, p))).Where(t => t != "").ToList();

    /// <summary>What became of the terminal (v0.32), if it was ever put to a vote.</summary>
    static string Terminal(TankSim s) => First(s, Root, "terminal") is { } said ? said + "\n\n" : "";

    public static string Text(TankSim s)
    {
        string Count(string key) => Line(key).Replace("%DAY%", s.Day.ToString()).Replace("%TOUR%", s.March.Tour.ToString()).Replace("%CREW%", s.Humans.Count.ToString()).Replace("%ALIVE%", s.Humans.Count(h => h.Health > 0f).ToString());
        return $"{Line("intro")}\n\n{string.Join("\n", Circles(s))}\n\n{Terminal(s)}{Line("people")}\n{Count("crew")}\n{string.Join("\n", People(s))}\n\n{Count("walked")}";
    }

    /// <summary>Write the page, over the one from last time if there is one.</summary>
    public static void Write(TankSim s)
    {
        s.Story.Dossier.RemoveAll(r => r.Kind == "OUTCOME" && r.Id == Page);
        s.FileRecord("OUTCOME", Page, Line("source"), Line("title"), Text(s), Line("claim"), Line("note"));
    }
}
