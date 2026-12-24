using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>Where the hull is going: the open mission, its sector map, the road that was set and how far along it we are.
/// Pure state plus the rules for changing the road. What a watch of walking does is in MarchSim.cs.</summary>
public sealed class March
{
    /// <summary>Decides which sectors this run is played in. Saved; it never touches the simulation's own dice.</summary>
    public int RunSeed;
    public string MissionId { get; private set; } = "";
    public Mission Mission => RouteData.Mission(MissionId);
    public RouteMap Map { get; private set; }
    /// <summary>The road, starting with the place the hull is at (or last left).</summary>
    public readonly List<int> Plan = new();
    /// <summary>The places already left behind, in order, and the ones where the hull stood still. Only the map looks at these.</summary>
    public readonly List<int> Trail = new();
    public readonly HashSet<int> Rested = new();
    /// <summary>Stops the Commander added to the ones that have to be made.</summary>
    public readonly HashSet<int> Chosen = new();
    public bool Underway, OnTarget;
    /// <summary>Watches spent on the present leg / since the crew last had a proper look at the hull.</summary>
    public int Walked, Since;
    /// <summary>Watches the hull has to stand still for / during which the road is quieter than usual.</summary>
    public int Delay, Calm;
    /// <summary>Watches still to walk away from the road, whatever road there is, and the scene that opens at the end of them (the Small Mercy's call).</summary>
    public int Detour;
    public string DetourThen = "";
    /// <summary>Kilometres covered on this mission, things met on it, and the day it was given.</summary>
    public int Km, Met, GivenDay;
    public bool Late, Committed;
    public readonly HashSet<string> Used = new();
    public readonly List<string> Done = new();
    /// <summary>The morning the next mission arrives (0 = nothing is coming).</summary>
    public int NextDay;
    /// <summary>The last day Hale's words still hold: people take strain better until then.</summary>
    public int SteelUntil;
    /// <summary>Everybody is held at battle stations: from the first dispatch until the course after the weapons test is set.</summary>
    public bool Stations;
    /// <summary>The first watch of a stand-down (the hull halted, everybody off duty until morning), or -1.</summary>
    public int RestFrom = -1;
    public bool Resting => RestFrom >= 0;
    /// <summary>What the scope shows here instead of the open ground ("" = nothing special), and the last ground the hull walked on.</summary>
    public string Vista = "", Ground = "";
    /// <summary>Standing orders carried out so far. The road gets worse with every one (RouteData.Escalation).</summary>
    public int Tour => Done.Count(id => RouteData.Mission(id) is { Repeat: true });
    public int Escalated => Mission is { Repeat: true } ? Mathf.Min(Tour, RouteData.Escalation("cap")) : 0;
    public float RiskFactor => (Mission?.Risk ?? 1f) * (1f + Escalated * RouteData.Climb("risk"));
    public float WearFactor => (Mission?.Wear ?? 1f) * (1f + Escalated * RouteData.Climb("wear"));
    /// <summary>Has she gone down into the layer her mission is in? False only between the order that lures her and the thing that takes her (v0.30).</summary>
    public bool Down => Mission is not { Lure.Length: > 0 } m || Used.Contains(m.Lure);
    public float ExtraStress => Escalated * RouteData.Climb("stress");

    /// <summary>How deep she is (v0.29, nine circles since v0.31): the mission she is on, else the deepest one done. Standing orders are walked at the depth reached.</summary>
    public Mission Deepest => Mission is { Layer: > 0 } now && Down ? now : Done.Select(RouteData.Mission).Where(d => d is { Layer: > 0 }).OrderByDescending(d => d.Layer).FirstOrDefault() ?? RouteData.Missions.FirstOrDefault();
    public int Layer => Deepest?.Layer ?? 1;
    /// <summary>Minutes ORTHO takes to answer here. It gets less on the way down.</summary>
    public int Reply => Deepest is { Delay: >= 0 } d ? d.Delay : 11;
    public static string Roman(int n) => n is >= 1 and <= 9 ? new[] { "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX" }[n - 1] : n.ToString();
    public string Depth => Deepest is { Layer: > 0 } d ? $"CIRCLE {Roman(d.Layer)}: {d.LayerName}" : "";

    public bool HasMission => Mission != null;
    public int At => Plan.Count > 0 ? Plan[0] : 0;
    public RouteLeg Leg => Map != null && Plan.Count > 1 ? Map.Leg(Plan[0], Plan[1]) : null;
    public bool Complete => Map != null && Map.Complete(Plan);
    public int WatchesLeft => Map == null ? 0 : Mathf.Max(0, Map.Sum(Plan).Watches - Walked);
    public HashSet<int> Must => Map == null ? new() : Map.MustHalt(Plan, Since - Walked);
    /// <summary>Everywhere the hull will stop on the road ahead.</summary>
    public HashSet<int> Halts { get { var all = Must; all.UnionWith(Chosen.Where(Plan.Skip(1).Contains)); return all; } }
    /// <summary>Will the next watch carry the hull along the road? Whether she is moving at this moment is HullMotion's to say.</summary>
    public bool Walking(TankSim s) => !Resting && !s.SilentRunning && (Detour > 0 || Underway && Delay == 0 && Leg != null);

    /// <summary>One line for the HUD. `moving` = a watch is running (HullMotion), else a hull with a road ahead is only standing on it.</summary>
    public string Status(TankSim s, bool moving = false) => Detour > 0 ? s.SilentRunning ? "STANDING SILENT" : Resting ? "HALTED, CREW RESTING" : $"OFF THE ROAD, TO THE SMALL MERCY: {Detour} WATCH{(Detour == 1 ? "" : "ES")}"
        : !HasMission ? "HALTED" : OnTarget ? "AT " + Mission.Target : !Underway ? Plan.Count > 1 && Committed ? "HALTED" : "NO ROAD SET"
        : s.SilentRunning ? "STANDING SILENT" : Resting ? "HALTED, CREW RESTING" : Delay > 0 ? "HALTED, WORK UNDER WAY" : $"{(moving ? "WALKING" : "WAITING")}: {Leg?.Terrain.Name}, {WatchesLeft} WATCH{(WatchesLeft == 1 ? "" : "ES")} LEFT";

    public void Give(string id, int day)
    {
        MissionId = id;
        Lay();
        Plan.Clear(); Plan.Add(0);
        Chosen.Clear(); Used.Clear(); Trail.Clear(); Rested.Clear();
        Underway = OnTarget = Late = Committed = false;
        Walked = Since = Delay = Calm = Km = Met = NextDay = 0;
        GivenDay = day;
    }

    void Lay() => Map = Mission is { } m ? RouteMap.Build(Mix(RunSeed, m.Id, Done.Count), m.Columns, Done.Count == 0 ? "DROP POINT" : "HERE", m.Target, m.Brisk, m.Stops, m.Grounds) : null;

    /// <summary>The same everywhere and every time, unlike string.GetHashCode.</summary>
    public static int Mix(int seed, string id, int n)
    {
        uint h = 2166136261u ^ (uint)seed;
        foreach (char c in id) h = (h ^ c) * 16777619u;
        return (int)(((h ^ (uint)n) * 16777619u) & 0x7fffffff);
    }

    // ---------- drawing the road ----------
    /// <summary>Places that can no longer be changed: where we are and, once a foot is down, where that leg ends.</summary>
    public int Fixed => Walked > 0 ? 2 : 1;
    /// <summary>Where the road could go next from its present end.</summary>
    public IEnumerable<int> Next => Map == null || Plan.Count == 0 ? Array.Empty<int>() : Map.From(Plan[^1]).Select(l => l.To);

    /// <summary>Click a place: carry the road on to it, or bend the road back so that it goes there. False if no road leads there.</summary>
    public bool Pick(int node)
    {
        if (Map == null || OnTarget || node < 0 || node >= Map.Nodes.Count || Plan.Take(Fixed).Contains(node)) return false;
        for (int keep = Plan.Count; keep >= Fixed; keep--)
        {
            if (Map.Leg(Plan[keep - 1], node) == null) continue;
            Plan.RemoveRange(keep, Plan.Count - keep);
            Plan.Add(node);
            Underway = false;
            return true;
        }
        return false;
    }

    /// <summary>Take one of the ready-made roads from wherever the road can still be changed.</summary>
    public void Take(Func<int, List<int>> road)
    {
        if (Map == null || OnTarget) return;
        int from = Plan[Mathf.Min(Fixed, Plan.Count) - 1];
        Plan.RemoveRange(Mathf.Min(Fixed, Plan.Count) - 1, Plan.Count - Mathf.Min(Fixed, Plan.Count) + 1);
        Plan.AddRange(road(from));
        Underway = false;
    }

    /// <summary>Add or drop a stop. The ones that have to be made cannot be dropped.</summary>
    public bool ToggleHalt(int node)
    {
        if (Map == null || !Plan.Skip(1).Contains(node) || !Map.Node(node).CanHalt || Must.Contains(node)) return false;
        if (!Chosen.Remove(node)) Chosen.Add(node);
        return true;
    }

    /// <summary>The leg is behind us.</summary>
    internal void Step() { Km += Leg.Km; Trail.Add(Plan[0]); Plan.RemoveAt(0); Walked = 0; }

    internal void Finish(int day)
    {
        Done.Add(MissionId);
        MissionId = "";
        Map = null;
        Plan.Clear(); Chosen.Clear(); Trail.Clear(); Rested.Clear();
        Underway = OnTarget = Committed = false;
        NextDay = day + 1;
    }

    /// <summary>The next mission in the book: the first that has not been done, else the standing orders, in turn. She never climbs back up to a
    /// circle she has passed: a run saved before the road had nine circles (v0.30) goes on down from where it was.</summary>
    public string Following
    {
        get
        {
            int depth = Done.Select(id => RouteData.Mission(id)?.Layer ?? 0).DefaultIfEmpty(0).Max();
            if (RouteData.Missions.FirstOrDefault(m => !m.Repeat && !Done.Contains(m.Id) && m.Layer >= depth) is { } next) return next.Id;
            var standing = RouteData.Missions.Where(m => m.Repeat).ToList();
            return standing.Count == 0 ? "" : standing[Tour % standing.Count].Id;
        }
    }

    public Dict Capture() => new()
    {
        ["seed"] = RunSeed, ["mission"] = MissionId, ["plan"] = new Godot.Collections.Array(Plan.Select(p => (Variant)p)), ["chosen"] = new Godot.Collections.Array(Chosen.OrderBy(c => c).Select(p => (Variant)p)),
        ["underway"] = Underway, ["on_target"] = OnTarget, ["walked"] = Walked, ["since"] = Since, ["delay"] = Delay, ["detour"] = Detour, ["detour_then"] = DetourThen, ["calm"] = Calm, ["km"] = Km, ["met"] = Met,
        ["given"] = GivenDay, ["late"] = Late, ["committed"] = Committed, ["used"] = Sv.Strings(Used.OrderBy(u => u, StringComparer.Ordinal)), ["done"] = Sv.Strings(Done), ["next_day"] = NextDay, ["steel"] = SteelUntil, ["stations"] = Stations, ["rest_from"] = RestFrom, ["vista"] = Vista, ["ground"] = Ground,
        ["trail"] = new Godot.Collections.Array(Trail.Select(p => (Variant)p)), ["rested"] = new Godot.Collections.Array(Rested.OrderBy(c => c).Select(p => (Variant)p)),
    };

    public void Restore(Dict d)
    {
        RunSeed = Sv.I(d, "seed"); MissionId = Sv.S(d, "mission");
        Done.Clear(); Done.AddRange(Sv.Strings(d, "done"));
        Used.Clear(); Used.UnionWith(Sv.Strings(d, "used"));
        Lay();
        static IEnumerable<int> Ints(Dict d, string k) => d.ContainsKey(k) ? d[k].AsGodotArray().Select(v => v.AsInt32()) : Array.Empty<int>();
        Plan.Clear(); Plan.AddRange(Ints(d, "plan"));
        Chosen.Clear(); Chosen.UnionWith(Ints(d, "chosen"));
        Trail.Clear(); Trail.AddRange(Ints(d, "trail"));
        Rested.Clear(); Rested.UnionWith(Ints(d, "rested"));
        Underway = Sv.B(d, "underway"); OnTarget = Sv.B(d, "on_target"); Late = Sv.B(d, "late"); Committed = Sv.B(d, "committed");
        Walked = Sv.I(d, "walked"); Since = Sv.I(d, "since"); Delay = Sv.I(d, "delay"); Detour = Sv.I(d, "detour"); DetourThen = Sv.S(d, "detour_then"); Calm = Sv.I(d, "calm"); Km = Sv.I(d, "km"); Met = Sv.I(d, "met");
        GivenDay = Sv.I(d, "given"); NextDay = Sv.I(d, "next_day"); SteelUntil = Sv.I(d, "steel");
        Stations = Sv.B(d, "stations"); RestFrom = Sv.I(d, "rest_from", -1); Vista = Sv.S(d, "vista"); Ground = Sv.S(d, "ground");
    }
}
