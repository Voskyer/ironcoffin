using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Godot;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>The part of the proof-read that covers what people say: breakfast topics and replies, each person's own lines, and dossier talk.
/// Moved out of DataCheck.cs in v0.28 to keep that file to size; nothing in it changed.</summary>
public static partial class DataCheck
{
    /// <summary>True if this condition is only about the speaker's belief, and that belief passes it.</summary>
    static bool OpenTo(string c, string belief) =>
        c.StartsWith("belief:") ? c[7..] == belief : c.StartsWith("!belief:") && c[8..] != belief;

    static bool Exclusive(string[] a, string[] b) =>
        a.Any(x => b.Contains(x.StartsWith('!') ? x[1..] : "!" + x)) ||
        a.Where(x => x.StartsWith("track:")).Any(x => b.Any(y => y.StartsWith("track:") && y != x));

    static void Voices(List<(string file, Dict root)> roots)
    {
        var topics = Lists["topics"].ToDictionary(t => Sv.S(t.entry, "id"), t => t.entry);
        foreach (string id in Briefing.Raised.Where(id => !topics.ContainsKey(id))) _bad.Add($"topics.json has no topic '{id}'");
        foreach (var (file, t) in Lists["topics"])
        {
            var replies = DataFile.Objects(t, "replies");
            foreach (var r in replies) Keys(file, Sv.S(t, "id") + " reply", r, OptionNeed, OptionMay);
            // whoever is speaking, at least two replies must be on offer
            foreach (string belief in Beliefs)
                if (replies.Count(r => DataFile.Strings(r, "requires").All(c => OpenTo(c, belief))) < 2)
                    Bad(file, $"topic {Sv.S(t, "id")}: fewer than 2 replies are always available to '{belief}'");
        }
        var voices = roots.Where(r => r.file.StartsWith(CrewVoices.Dir) && r.root.ContainsKey("id")).ToDictionary(r => Sv.S(r.root, "id"), r => r);
        foreach (string id in Crew.Where(id => !voices.ContainsKey(id))) _bad.Add($"data/crew has no file for '{id}'");
        foreach (var (id, (file, root)) in voices)
        {
            Keys(file, id, root, new[] { "id", "manner", "lines", "requests", "abandoned", "bio", "talk" }, new[] { "flaw_unsaid" });
            if (!Crew.Contains(id)) { Bad(file, $"'{id}' is not in the roster"); continue; }
            var lines = Sv.D(root, "lines");
            bool boss = id == CrewRoster.Commander().Id;
            foreach (string topic in boss ? new[] { "quiet", "golems_found" } : Briefing.Raised)
                if (DataFile.Strings(lines, topic).Length < (boss ? 1 : 2)) Bad(file, $"{id} needs {(boss ? 1 : 2)}+ lines for '{topic}'");
            foreach (var (topic, _) in lines)
                if (topic.AsString() != "quiet" && !topics.ContainsKey(topic.AsString())) Bad(file, $"{id} has lines for an unknown topic '{topic}'");
            if (boss) continue;
            foreach (string stage in CrewVoices.Stages)
                if (DataFile.Strings(Sv.D(root, "abandoned"), stage).Length < 3) Bad(file, $"{id} needs 3+ abandoned lines for '{stage}'");
            var asks = DataFile.Objects(root, "requests");
            Unique(id + " requests", asks.Select(r => Sv.S(r, "id")));
            if (asks.Count(r => Sv.B(r, "repeat")) < 2 || asks.Count(r => !Sv.B(r, "repeat")) < 2) Bad(file, $"{id} needs 2+ everyday and 2+ one-off requests");
            foreach (var r in asks)
            {
                var options = DataFile.Objects(r, "options");
                if (DataFile.Strings(r, "lines").Length == 0 || options.Count < 2) Bad(file, $"{id}/{Sv.S(r, "id")}: needs lines and 2+ options");
                if (options.All(o => o.ContainsKey("requires"))) Bad(file, $"{id}/{Sv.S(r, "id")}: one option must always be available");
                foreach (var o in options) Keys(file, $"{id}/{Sv.S(r, "id")} option", o, OptionNeed, OptionMay);
            }
        }
    }

    /// <summary>Everybody has two or more lines for every way a talk can go, no pool is written that nothing uses, and nobody mentions the Stewards out of turn.</summary>
    static void Talk(List<(string file, Dict root)> roots)
    {
        var pools = new Dictionary<string, HashSet<string>> { ["crew"] = new(), ["commander"] = new(), ["steward"] = new() };
        foreach (var (file, t) in Lists["subjects"])
        {
            string id = Sv.S(t, "id"), who = Sv.S(t, "for");
            var ways = DataFile.Objects(t, "variants");
            if (!pools.ContainsKey(who)) { Bad(file, $"{id}: \"for\" must be crew, commander or steward"); continue; }
            foreach (var v in ways) { Keys(file, id + " variant", v, new[] { "say" }, new[] { "requires", "effects" }); pools[who].Add(Sv.S(v, "say")); }
            if (ways.Count == 0 || ways[^1].ContainsKey("requires")) Bad(file, $"{id}: the last variant must have no \"requires\"");
        }
        foreach (var (file, root) in roots.Where(r => r.root.ContainsKey("talk")))
        {
            string id = Sv.S(root, "id");
            var need = pools[root.ContainsKey("doctrine") ? "steward" : id == CrewRoster.Commander().Id ? "commander" : "crew"];
            var talk = Sv.D(root, "talk");
            foreach (string pool in need.Where(p => DataFile.Strings(talk, p).Length < 2)) Bad(file, $"talk.{pool}: 2+ lines needed");
            foreach (var (pool, _) in talk) if (!need.Contains(pool.AsString())) Bad(file, $"talk.{pool}: no subject in talk.json uses it");
            if (Sv.S(root, "bio").Length < 80) Bad(file, "bio: a few sentences needed");
            if (root.ContainsKey("doctrine")) continue;
            foreach (string line in talk.Where(p => !p.Key.AsString().StartsWith("stewards_")).SelectMany(p => DataFile.Strings(talk, p.Key.AsString())).Append(Sv.S(root, "bio")))
                if (new[] { "Steward", "CANTOR", "WARDEN", "golem", "tin-head" }.Any(line.Contains)) Bad(file, $"talk gives the Stewards away: \"{line}\"");
        }
    }
}
