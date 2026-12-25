using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Mercy;

/// <summary>What came of the 90 seconds.</summary>
public sealed class MercyResult
{
    public readonly HashSet<string> Saved = new();
    /// <summary>Who was alive when the hatch opened; found dead; and those nobody got near enough to see.</summary>
    public readonly HashSet<string> Alive = new(MercyBook.Ids), Gone = new(), Unseen = new();
    /// <summary>What was carried through the hatch (item ids).</summary>
    public readonly List<string> Loot = new();
    /// <summary>The Commander did not get back to the hatch and had to be fetched / the log book and the captain's ledger were brought out.</summary>
    public bool Dragged, Log, Ledger;
    /// <summary>The two of the crew who went in as well.</summary>
    public string[] With = System.Array.Empty<string>();
}

/// <summary>The words for the rescue (data/lore/mercy.json), what it leaves behind, and what the people who were saved do aboard afterwards.
/// Nothing here is rolled: who lives is who was brought out.</summary>
public static class MercyBook
{
    static Dict _data;
    public static Dict Data => _data ??= DataFile.Files(Bulkheads.Dir, Bulkheads.Errors).First(f => f.file.EndsWith("/mercy.json")).root;
    public static List<Dict> People => DataFile.Objects(Data, "people");
    public static Dict Person(string id) => People.First(p => Sv.S(p, "id") == id);
    public static string[] Ids => People.Select(p => Sv.S(p, "id")).ToArray();
    /// <summary>One word for a crowded line: HASK, RENN, GOAT.</summary>
    public static string Short(string id) => id.ToUpper();
    public static bool Human(string id) => id != "goat";

    public static IEnumerable<string> Saved(TankSim s) => Ids.Where(id => s.Story.Has("mercy_saved_" + id));

    /// <summary>For {saved}: "TOBIN HASK, RENN and THE QUARTERMASTER".</summary>
    public static string SavedNames(TankSim s)
    {
        var names = Saved(s).Select(id => Sv.S(Person(id), "name")).ToList();
        return names.Count == 0 ? "NOBODY" : names.Count == 1 ? names[0] : string.Join(", ", names.SkipLast(1)) + " and " + names[^1];
    }

    /// <summary>For {haul}: what of hers is on the floor beside the people.</summary>
    public static string HaulLine(TankSim s) => s.Haul.Count == 0 ? "" : Sv.S(Data, "haul").Replace("%s", Named(s.Haul));
    static string Named(IEnumerable<string> items) => string.Join(", ", items.GroupBy(i => i).Select(g => Items.Get(g.Key).Name + (g.Count() > 1 ? $" x{g.Count()}" : "")));

    /// <summary>For {lost_line}: one sentence for each of them who is not here. Nobody claims to know what became of somebody they never got to.</summary>
    public static string LostLines(TankSim s)
    {
        var gone = Ids.Except(Saved(s)).Select(id => s.Story.Has("mercy_gone_" + id) ? Sv.S(Person(id), "was_gone")
            : s.Story.Has("mercy_unseen_" + id) ? Sv.S(Data, "unseen").Replace("%s", Sv.S(Person(id), "called")) : Sv.S(Person(id), "lost")).ToList();
        return gone.Count == 0 ? "That is all of them. You count again, and it is still all of them." : string.Join(" ", gone);
    }

    /// <summary>Who the Commander would take along: the ones who can cut, carry and mend first.</summary>
    public static string[] Party(TankSim s)
    {
        string[] order = { "reyes", "tanaka", "brandt", "novak", "volkova", "kessler", "okafor", "pereira", "ashdown", "rook" };
        return order.Where(id => s.Living.Any(c => c.Id == id)).Take(2).ToArray();
    }

    /// <summary>The hatch is shut. File it, let it land on the crew, and open the scene on the floor of Deck 3.</summary>
    public static void Settle(TankSim s, MercyResult r)
    {
        var f = s.Story.Flags;
        f.UnionWith(r.Saved.Select(id => "mercy_saved_" + id));
        f.UnionWith(r.Gone.Select(id => "mercy_gone_" + id));
        f.UnionWith(r.Unseen.Except(r.Saved).Select(id => "mercy_unseen_" + id));
        f.Add(IronCoffin.Away.Expeditions.OpenFlag); // the Commander has been off the hull on foot once: from now on it is a thing that is done
        s.Haul.Clear();
        s.Haul.AddRange(r.Loot);
        foreach (string item in r.Loot) s.Stow(item);
        if (r.Loot.Count > 0) s.Say($"Carried out of the Small Mercy: {Named(r.Loot)}.");
        if (r.Log) f.Add("mercy_log");
        if (r.Dragged) f.Add("mercy_dragged");
        int people = r.Saved.Count(Human), alive = r.Alive.Count(Human), lost = alive - people; // the dead were dead already: nobody blames the Commander for them
        foreach (var c in s.Living)
        {
            TankSim.Mood(c, c.IsCommander ? 0f : 2f * people - lost, 0f, 2f * lost - people + r.Gone.Count(Human));
            if (c.IsCommander || r.With.Contains(c.Id)) { c.Fatigue += 12f; c.Stress += 4f; }
            if (c.IsCommander && r.Dragged) { c.Health = Mathf.Max(20f, c.Health - 18f); c.Stress += 6f; }
            TankSim.ClampNeeds(c);
        }
        if (r.Dragged) s.Say(Sv.S(Data, "dragged"));
        s.FileRecord("LOG", "mercy_run", "THE DRY LOCK", "NINETY SECONDS",
            $"We went in through her hatch and cut the lift door. Out: {SavedNames(s)}. {LostLines(s)}{(r.Loot.Count > 0 ? $" Stores brought out: {Named(r.Loot)}." : "")}",
            "THERE ARE NO OTHER HULLS IN YOUR SECTOR.", "Whatever did it was standing over us the whole time. Nobody saw it.");
        if (r.Log && Sv.D(Data, "log") is { } log) s.FileRecord("LOG", "mercy_log", "SMALL MERCY", Sv.S(log, "title"), Sv.S(log, "text"), Sv.S(log, "claim"), Sv.S(log, "note"));
        if (r.Ledger) Ledger.Found(s);
        s.Overnight.Add("ally");
        s.Raise(people > 0 && lost == 0 ? "mercy_after_all" : r.Saved.Count > 0 ? "mercy_after_some" : "mercy_after_none");
    }

    /// <summary>Lights out: they work for their plates, unless they have been given no reason to get up.</summary>
    public static void Night(TankSim s)
    {
        var here = s.Passengers.Where(id => s.SpiritOf(id) >= TankSim.TooLow).ToList();
        if (here.Count == 0) return;
        float calm = 0f;
        foreach (string id in here)
            switch (id)
            {
                case "hask": s.Ammo += 1f; break;
                case "wick": s.Heat = Mathf.Max(20f, s.Heat - 6f); break;
                case "renn": s.March.Calm = Mathf.Max(s.March.Calm, 2); break;
                case "marrow": calm += 3f; break;
                case "goat": calm += 1f; break;
            }
        foreach (var c in s.Living) { c.Stress -= calm; TankSim.ClampNeeds(c); }
        s.Say(string.Join(" ", here.Select(id => Sv.S(Person(id), "work"))));
    }
}
