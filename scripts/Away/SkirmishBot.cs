using System.Collections.Generic;
using System.Linq;
using Godot;
using Dict = Godot.Collections.Dictionary;
using IronCoffin.Core;

namespace IronCoffin.Away;

/// <summary>Who moves the pieces nobody is holding: always theirs, and ours when the Commander says FIGHT IT OUT (and in the checks).</summary>
public static class SkirmishBot
{
    public static void Foes(Skirmish k)
    {
        foreach (var u in k.Units.Where(u => !u.Ours).ToList())
        {
            if (k.Over || !u.Active) continue;
            u.Ap = k.Ap; u.Hunkered = false;
            Act(k, u);
            u.Ap = 0;
        }
    }

    /// <summary>One round for our side, played sensibly rather than well.</summary>
    public static void OursRound(Skirmish k)
    {
        foreach (var u in k.Ours.ToList())
        {
            if (k.Over) return;
            if (u.Robot && u.Gun == null) { Machine(k, u); continue; }
            if (k.Patch(u)) continue;
            // somebody goes through the lockers while the others keep heads down, if this is a room to be held
            if (k.Def.Goal == "hold" && k.CacheBy(u) != null && k.Search(u)) continue;
            Act(k, u);
        }
        if (!k.Over) k.EndTurn();
    }

    static void Machine(Skirmish k, Unit u)
    {
        if (k.Search(u)) return;
        var open = k.Def.Caches.Where((c, i) => !k.Opened.Contains(i)).Select(c => c.At).ToList();
        if (open.Count > 0 && u.M.Bot.Role == "salvage") { Toward(k, u, open); if (!k.Search(u)) { Toward(k, u, open); k.Search(u); } return; }
        if (u.Hand != null && Near(k, u) is { } foe && Cover.Distance(foe.At, u.At) <= u.Move + 1) { Toward(k, u, new() { foe.At }); if (!k.Strike(u, foe)) k.Hunker(u); return; }
        k.Hunker(u);
    }

    static Unit Near(Skirmish k, Unit u) => k.Units.Where(t => t.Active && t.Ours != u.Ours).OrderBy(t => Cover.Distance(t.At, u.At)).ThenBy(t => k.Units.IndexOf(t)).FirstOrDefault();

    /// <summary>The best they can be shot at from here, and whom. A hauler in the open draws the eye.</summary>
    static (Unit who, int odds) Best(Skirmish k, Unit u, Vector2I from)
    {
        Unit best = null; int top = 0;
        foreach (var t in k.Units.Where(t => t.Active && t.Ours != u.Ours))
        {
            int odds = k.OddsOf(u, t, from).Final + (t.Robot && t.M.Bot.Role == "salvage" ? 8 : 0);
            if (odds > top) { top = odds; best = t; }
        }
        return (best, top);
    }

    static void Act(Skirmish k, Unit u)
    {
        var near = Near(k, u);
        if (near == null) return;
        bool rush = u.Gun == null;
        if (u.Hand != null && Cover.Distance(near.At, u.At) <= 1 && (rush || u.Hand.Max > u.Gun.Max)) { k.Strike(u, near); return; }
        if (rush)
        {
            for (int i = 0; i < 2 && u.Ap > 0 && Cover.Distance(Near(k, u).At, u.At) > 1; i++) if (!Toward(k, u, new() { Near(k, u).At })) break;
            if (u.Ap > 0 && !k.Strike(u, Near(k, u))) k.Hunker(u);
            return;
        }
        var (who, odds) = Best(k, u, u.At);
        if (u.Move > 0 && odds < 45)
        {
            // somewhere to shoot from that has something in front of it
            Vector2I to = u.At; float score = odds + Shelter(k, u, u.At, near);
            foreach (var (cell, steps) in k.Reach(u).OrderBy(c => c.Key.Y * 100 + c.Key.X))
            {
                float s = Best(k, u, cell).odds + Shelter(k, u, cell, near) - steps * 0.5f;
                if (s > score + 0.5f) { score = s; to = cell; }
            }
            if (to != u.At) k.Move(u, to);
            (who, odds) = Best(k, u, u.At);
        }
        if (who != null && odds >= 15 && u.Ap > 0 && k.Shoot(u, who)) return;
        if (u.Ap > 0 && u.Move > 0 && who == null && Toward(k, u, new() { near.At })) { (who, odds) = Best(k, u, u.At); if (who != null && u.Ap > 0 && k.Shoot(u, who)) return; }
        if (u.Ap > 0) k.Hunker(u);
    }

    static float Shelter(Skirmish k, Unit u, Vector2I at, Unit from) => Cover.Between(k.Cover, at, from.At).Mitigation * 0.4f;

    /// <summary>One move towards the nearest of these places, as far as the legs go.</summary>
    static bool Toward(Skirmish k, Unit u, List<Vector2I> goals)
    {
        if (u.Ap <= 0 || u.Move <= 0 || goals.Count == 0) return false;
        var reach = k.Reach(u);
        // how far every cell is from a goal, walking
        var far = new Dictionary<Vector2I, int>();
        foreach (var g in goals)
            foreach (var (c, d) in k.Flood(g, 60, true)) if (!far.TryGetValue(c, out int old) || d < old) far[c] = d;
        // a goal that is a thing, not floor: count from the floor beside it
        if (far.Count <= goals.Count)
            foreach (var g in goals)
                foreach (var side in new[] { new Vector2I(1, 0), new(0, 1), new(-1, 0), new(0, -1) })
                    if (k.Floor(g + side)) foreach (var (c, d) in k.Flood(g + side, 60, true)) if (!far.TryGetValue(c, out int old) || d + 1 < old) far[c] = d + 1;
        int Far(Vector2I c) => far.TryGetValue(c, out int d) ? d : 999;
        var to = reach.Keys.Where(c => c != u.At).OrderBy(Far).ThenBy(c => reach[c]).ThenBy(c => c.Y * 100 + c.X).FirstOrDefault(u.At);
        return to != u.At && Far(to) < Far(u.At) && k.Move(u, to);
    }
}

public sealed partial class Skirmish
{
    public Dict Capture() => new()
    {
        ["id"] = Def.Id, ["ours"] = Sv.Strings(Units.Where(u => u.Ours).Select(u => u.M.Id)), ["round"] = Round, ["result"] = Result, ["scouted"] = Scouted, ["log"] = Sv.Strings(Log.TakeLast(12)),
        ["opened"] = new Godot.Collections.Array(Opened.Select(i => (Variant)i)),
        ["broken"] = new Godot.Collections.Array(Broken.Select(c => (Variant)new Godot.Collections.Array { c.X, c.Y })),
        ["units"] = new Godot.Collections.Array(Units.Select(u => (Variant)new Dict
        {
            ["x"] = u.At.X, ["y"] = u.At.Y, ["hp"] = u.Hp, ["ap"] = u.Ap, ["down"] = u.Down, ["gone"] = u.Gone, ["hunkered"] = u.Hunkered, ["work"] = u.Work, ["turns"] = u.Turns,
        })),
    };

    /// <summary>The same fight again, as it stood. The party must already be as it was when the fight began (who was able), then as it is now.</summary>
    public void Restore(Dict d)
    {
        Round = Sv.I(d, "round", 1); Result = Sv.S(d, "result"); Scouted = Sv.B(d, "scouted");
        foreach (var v in d["opened"].AsGodotArray()) Opened.Add(v.AsInt32());
        foreach (var c in AwayData.Cells(d, "broken")) { Cover.Remove(c); Broken.Add(c); }
        var units = DataFile.Objects(d, "units");
        for (int i = 0; i < Units.Count && i < units.Count; i++)
        {
            var (u, x) = (Units[i], units[i]);
            u.At = new Vector2I(Sv.I(x, "x"), Sv.I(x, "y")); u.Hp = Sv.I(x, "hp"); u.Ap = Sv.I(x, "ap"); u.Down = Sv.B(x, "down"); u.Gone = Sv.B(x, "gone"); u.Hunkered = Sv.B(x, "hunkered"); u.Work = Sv.I(x, "work", -1); u.Turns = Sv.I(x, "turns");
            u.Body.Pos = u.At;
        }
        Feed.Clear();
        if (d.ContainsKey("log")) { Log.Clear(); Log.AddRange(Sv.Strings(d, "log")); }
    }
}
