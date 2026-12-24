using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Godot;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>The part of the proof-read that covers the campaign (v0.17): scenes that lead to scenes, ambush options that fire a gun, halt events,
/// the field manual, and above all that nothing is written that no run could ever reach.</summary>
public static partial class DataCheck
{
    static readonly string[] SnapGuns = { "cannon", "cannon2", "salvo", "mortar", "mines", "bolters", "mgbelly", "torpedo" };

    /// <summary>Scenes opened by an option (`next`) or by a finished mission (`then`) count as sent.</summary>
    static void Scenes()
    {
        foreach (var (_, e) in Lists["events"]) Scheduled.UnionWith(DataFile.Objects(e, "options").Select(o => Sv.S(o, "next")).Where(n => n != ""));
        foreach (string list in new[] { "encounters", "halt_events" })
            foreach (var (_, e) in Lists[list]) Scheduled.UnionWith(DataFile.Objects(e, "options").Select(o => Sv.S(o, "next")).Where(n => n != ""));
        Scheduled.UnionWith(Lists["missions"].Select(m => Sv.S(m.entry, "then")).Where(t => t != ""));
        Scheduled.UnionWith(Lists["missions"].SelectMany(m => DataFile.Strings(m.entry, "after")));
    }

    static void Campaign(List<(string file, Dict root)> roots)
    {
        var events = Lists["events"].Select(e => Sv.S(e.entry, "id")).ToHashSet();
        var road = RouteData.Encounters.Select(e => e.Id).ToHashSet();
        var places = RouteData.Halts.Select(h => h.Id).ToHashSet();
        foreach (var m in RouteData.Missions)
        {
            if (m.Then != "" && !events.Contains(m.Then)) _bad.Add($"mission {m.Id}: then '{m.Then}' does not exist");
            foreach (string id in m.After.Where(id => !events.Contains(id))) _bad.Add($"mission {m.Id}: after '{id}' does not exist");
            foreach (string g in m.Grounds.Where(g => RouteData.Terrains.All(t => t.Id != g))) _bad.Add($"mission {m.Id}: no ground '{g}'");
            if (m.Own && RouteData.Encounters.Count(e => e.Missions.Contains(m.Id)) < m.Least) _bad.Add($"mission {m.Id}: needs {m.Least}+ encounters of its own");
            foreach (string id in m.First.Where(id => !road.Contains(id))) _bad.Add($"mission {m.Id}: first '{id}' is not an encounter");
            if (m.Blind is < 0 or > 80 || m.Risk is < 0f or > 2f) _bad.Add($"mission {m.Id}: blind must be 0-80 and risk 0-2");
            foreach (var (k, _) in m.Upkeep) if (k.AsString() is not ("heat" or "coolant" or "hull" or "stress" or "floor")) _bad.Add($"mission {m.Id}: upkeep knows heat, coolant, hull, stress and floor, not '{k}'");
            if (m.Lure != "" && RouteData.Encounters.FirstOrDefault(e => e.Id == m.Lure) is not { } pull) _bad.Add($"mission {m.Id}: lure '{m.Lure}' is not an encounter");
            else if (m.Lure != "" && !RouteData.Encounters.First(e => e.Id == m.Lure).Missions.Contains(m.Id)) _bad.Add($"mission {m.Id}: its lure must belong to it");
            foreach (string kind in m.Threats.Where(k => !GunTable.Classes.Contains(k) && !Threat.Kinds.Contains(k))) _bad.Add($"mission {m.Id}: no enemy '{kind}'");
            if (m.Wear is < 0.5f or > 3f) _bad.Add($"mission {m.Id}: wear must be 0.5 to 3");
            if (!m.Peaceful) continue;
            var own = RouteData.Encounters.Where(e => e.Missions.Contains(m.Id)).ToList();
            if (own.Count < m.Least || own.Any(e => e.Kind == "enemy" || e.Options.Any(o => o.Gun != "" || Contact(o.Effects)))) _bad.Add($"mission {m.Id} is peaceful: it needs {m.Least}+ encounters of its own, and none may bring an enemy");
        }
        foreach (string k in new[] { "risk", "wear", "stress", "cap" }) if (RouteData.Climb(k) <= 0f) _bad.Add($"missions: escalation.{k} is missing");

        foreach (string list in new[] { "encounters", "halt_events" })
            foreach (var (file, e) in Lists[list])
                foreach (var o in DataFile.Objects(e, "options"))
                {
                    string id = Sv.S(e, "id"), gun = Sv.S(o, "gun");
                    Keys(file, id + " option", o, OptionNeed, OptionMay.Concat(new[] { "gun", "miss", "miss_effects" }));
                    if (o.ContainsKey("next") && !events.Contains(Sv.S(o, "next"))) Bad(file, $"{id}: next '{Sv.S(o, "next")}' does not exist");
                    if (gun != "" && !SnapGuns.Contains(gun)) Bad(file, $"{id}: unknown gun '{gun}'");
                    if (gun != "" && (Sv.S(o, "miss") == "" || !o.ContainsKey("miss_effects"))) Bad(file, $"{id}: a shot needs words and effects for a miss");
                    if (gun == "" && (o.ContainsKey("miss") || o.ContainsKey("miss_effects"))) Bad(file, $"{id}: a miss without a gun");
                }
        foreach (var e in RouteData.Encounters.Concat(RouteData.HaltEvents))
        {
            foreach (string m in e.Missions.Where(m => RouteData.Mission(m) == null)) Bad(e.File, $"{e.Id}: no mission '{m}'");
            if (e.Options[^1].Gun != "") Bad(e.File, $"{e.Id}: the last option must not need a gun");
        }
        foreach (var e in RouteData.HaltEvents)
        {
            foreach (string p in e.Places.Where(p => !places.Contains(p))) Bad(e.File, $"{e.Id}: no kind of halt '{p}'");
            if (e.Kind != "halt" || e.Options.Count < 2 || e.Options[^1].Requires.Length > 0) Bad(e.File, $"{e.Id}: kind must be halt, with two options and the last always open");
            if (e.Voices.Count < 2 || e.Voices.Any(v => !Crew.Contains(v.Who) || v.Favours < 0 || v.Favours >= e.Options.Count)) Bad(e.File, $"{e.Id}: needs two voices, each for an option that exists");
        }
        foreach (var e in StoryData.Events.Where(e => e.Voices.Count > 0))
            if (e.Voices.Any(v => !Crew.Contains(v.Who) || v.Favours < 0 || v.Favours >= e.Options.Count)) Bad(e.File, $"{e.Id}: a voice for somebody or something that does not exist");
        foreach (var p in RouteData.Guide)
            if (!Guide.Whens.Contains(p.When) || !Guide.Endings.Contains(p.Ends) || p.Text.Length > 260) Bad(p.File, $"guide {p.Id}: bad when or ends, or longer than 260 letters");

        foreach (var (file, root) in roots) Walk(root, (key, v) =>
        {
            if (key is not ("effects" or "miss_effects") || v.VariantType != Variant.Type.Dictionary) return;
            var e = v.AsGodotDictionary();
            if (Contact(e) && !Threat.Kinds.Concat(GunTable.Classes).Contains(Sv.S(Sv.D(e, "contact"), "kind"))) Bad(file, $"contact: no enemy '{Sv.S(Sv.D(e, "contact"), "kind")}'");
            if (Sv.S(e, "mission") is { Length: > 0 } go && go != "next" && RouteData.Mission(go) == null) Bad(file, $"mission: '{go}' does not exist");
        });
        Reach(roots);
    }

    static bool Contact(Dict effects) => effects.ContainsKey("contact");

    // ---------- can it ever happen? ----------
    /// <summary>Every event and follow-up order can be got to from something that happens by itself, and no choice asks for two things that exclude each other.</summary>
    static void Reach(List<(string file, Dict root)> roots)
    {
        var links = new Dictionary<string, HashSet<string>>();
        var open = new Queue<string>();
        void From(string id, Dict entry)
        {
            var to = links[id] = new();
            Walk(entry, (key, v) =>
            {
                if (key == "next") to.Add(v.AsString());
                else if (key == "schedule" && v.VariantType == Variant.Type.Array) foreach (var s in v.AsGodotArray()) to.Add(Sv.S(s.AsGodotDictionary(), "id"));
                else if (key == "detour") to.Add(Sv.S(v.AsGodotDictionary(), "then"));
            });
        }
        var story = Lists["orders"].Concat(Lists["events"]).ToList();
        foreach (var (_, e) in story) From(Sv.S(e, "id"), e);
        // whatever stands outside the orders and events happens on its own account
        foreach (var (list, entries) in Lists.Where(l => l.Key is not ("orders" or "events")))
            foreach (var (_, e) in entries)
            {
                string id = list + "/" + Sv.S(e, "id");
                From(id, e);
                if (Sv.S(e, "then") is { Length: > 0 } then) links[id].Add(then);
                links[id].UnionWith(DataFile.Strings(e, "after"));
                open.Enqueue(id);
            }
        foreach (var (_, o) in Lists["orders"].Where(o => !Sv.B(o.entry, "follow_up"))) open.Enqueue(Sv.S(o, "id"));
        foreach (var (_, e) in Lists["events"].Where(e => Sv.B(e.entry, "ambient") || Sv.S(e.entry, "when") == "broadcast")) open.Enqueue(Sv.S(e, "id"));
        foreach (string id in SentByCode.Concat(LabSent)) open.Enqueue(id);
        var seen = new HashSet<string>(open);
        while (open.Count > 0) foreach (string id in links.GetValueOrDefault(open.Dequeue()) ?? new()) if (seen.Add(id)) open.Enqueue(id);
        foreach (var (file, e) in story.Where(e => !seen.Contains(Sv.S(e.entry, "id")))) Bad(file, $"{Sv.S(e, "id")}: no run can ever get to it");

        foreach (var (file, root) in roots) Together(file, root, Array.Empty<string>());
    }

    /// <summary>Walk down, collecting every `requires` on the way: an option is only offered if its card's tests and its own hold at once.</summary>
    static void Together(string file, Variant v, string[] above)
    {
        if (v.VariantType == Variant.Type.Array) { foreach (var x in v.AsGodotArray()) Together(file, x, above); return; }
        if (v.VariantType != Variant.Type.Dictionary) return;
        var d = v.AsGodotDictionary();
        var all = above.Concat(DataFile.Strings(d, "requires")).ToArray();
        if (d.ContainsKey("requires") && Clash(all) is { } why) Bad(file, $"{Sv.S(d, "id")}{Sv.S(d, "label")}: can never be chosen, {why}");
        foreach (var (_, x) in d) Together(file, x, all);
    }

    static readonly Regex Limit = new(@"^(\w+)(<=|>=|==|<|>)(-?[\d.]+)$", RegexOptions.Compiled);

    /// <summary>What makes these tests impossible together, or null.</summary>
    public static string Clash(string[] tests)
    {
        foreach (string t in tests) if (!t.StartsWith('!') && tests.Contains("!" + t)) return $"'{t}' and '!{t}'";
        foreach (string head in new[] { "track:", "mission:" })
            if (tests.Where(t => t.StartsWith(head)).Distinct().Count() > 1) return $"two different '{head}'";
        foreach (var g in tests.Select(t => Limit.Match(t)).Where(m => m.Success).GroupBy(m => m.Groups[1].Value))
        {
            float lo = float.MinValue, hi = float.MaxValue;
            foreach (var m in g)
            {
                float n = float.Parse(m.Groups[3].Value, System.Globalization.CultureInfo.InvariantCulture);
                string op = m.Groups[2].Value;
                if (op is ">=" or "==" or ">") lo = Mathf.Max(lo, op == ">" ? n + 0.001f : n);
                if (op is "<=" or "==" or "<") hi = Mathf.Min(hi, op == "<" ? n - 0.001f : n);
            }
            if (lo > hi) return $"'{g.Key}' cannot be both at least {lo} and at most {hi}";
        }
        return null;
    }

    /// <summary>A march off the road ends in a scene, and that scene has to exist.</summary>
    static void Detour(string file, Dict e, HashSet<string> sendable)
    {
        if (!e.ContainsKey("detour")) return;
        string then = Sv.S(Sv.D(e, "detour"), "then");
        Scheduled.Add(then);
        if (!sendable.Contains(then)) Bad(file, $"detour: '{then}' does not exist");
    }
}
