using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>Reads somebody's face: their stress, needs, trust and resentment, this morning's order and the last day's events add up to one
/// of six moods and the thing that weighs most. Reading only: it never changes a number, rolls no dice and is not saved.
/// The words are data (data/crew/moods.json).</summary>
public static class MoodSense
{
    /// <summary>A mood, and the one cause that weighs most ("" when nothing does).</summary>
    public readonly record struct Reading(CrewMood Mood, string Cause);

    /// <summary>How much each kind of load it takes to show. Whichever load is furthest past its line decides the face.</summary>
    public const float NervesAt = 62f, SorrowAt = 30f, AngerAt = 55f, BreakAt = 108f, BreakStress = 70f, ContentNerves = 34f;

    // what a day's news does to people: how frightening, how sad
    static readonly Dictionary<string, (float fear, float sorrow)> News = new()
    {
        ["impact"] = (14f, 0f), ["spike"] = (12f, 0f), ["broadcast"] = (8f, 8f), ["hatch"] = (10f, 0f), ["exile"] = (10f, 26f), ["theft"] = (3f, 5f), ["steward"] = (12f, 0f),
    };

    /// <summary>What is on their mind, by cause: nerves (fear and strain), sorrow (want and loss), anger (at the Commander).</summary>
    static (Dictionary<string, float> nerves, Dictionary<string, float> sorrow, Dictionary<string, float> anger) Weigh(TankSim s, CrewMember c)
    {
        static float Over(float v, float line, float k) => Mathf.Max(0f, v - line) * k;
        var nerves = new Dictionary<string, float> { ["nerves"] = c.Stress, ["fatigue"] = Over(c.Fatigue, 65f, 0.6f), ["hurt"] = Over(60f, c.Health, 0.4f) };
        var sorrow = new Dictionary<string, float>
        {
            ["hunger"] = Over(c.Hunger, 45f, 1f), ["thirst"] = Over(c.Thirst, 45f, 1f), ["fatigue"] = Over(c.Fatigue, 60f, 0.5f),
            ["hurt"] = Over(70f, c.Health, 0.6f), ["dirty"] = Over(25f, c.Hygiene, 0.5f),
        };
        var anger = new Dictionary<string, float>();
        foreach (string id in s.Recent.Union(s.Overnight))
        {
            if (!News.TryGetValue(id, out var n) || id == "steward" && !s.StewardsKnown) continue; // a secret nobody can be afraid of yet
            float fear = id == "steward" && c.Flaw == "Terrified of Stewards" ? n.fear * 2.5f : n.fear;
            nerves[id] = fear;
            sorrow[id] = n.sorrow;
        }
        if (c.IsCommander) return (nerves, sorrow, anger); // they do not resent themselves; they only get tired
        sorrow["trust"] = Over(60f, c.Trust, 0.4f);
        anger["resentment"] = c.Resentment;
        anger["trust"] = Over(35f, c.Trust, 0.5f);
        if (s.RivalOf(c) != null) anger["rival"] = 12f;
        float lean = TankSim.Lean(c.Belief);
        if (s.LastReply?.Invoke() is { } reply)
        {
            if (reply == OrderReply.Obey && lean < 0f) anger["obeyed"] = -lean * 40f;
            if (reply == OrderReply.Defy && lean > 0f) anger["defied"] = lean * 40f;
        }
        return (nerves, sorrow, anger);
    }

    public static Reading Of(TankSim s, CrewMember c)
    {
        if (c.IsDead) return new(CrewMood.Steady, "");
        var (nerves, sorrow, anger) = Weigh(s, c);
        float fear = nerves.Values.Sum(), low = sorrow.Values.Sum(), rage = anger.Values.Sum();
        if (c.Stress >= 92f || c.Stress >= BreakStress && fear >= BreakAt) return new(CrewMood.Fractured, Most(nerves));
        var top = new[] { (CrewMood.Stressed, fear / NervesAt, nerves), (CrewMood.Angry, rage / AngerAt, anger), (CrewMood.Upset, low / SorrowAt, sorrow) }.MaxBy(l => l.Item2);
        if (top.Item2 >= 1f) return new(top.Item1, Most(top.Item3));
        bool fine = fear <= ContentNerves && low <= 8f && rage <= 14f && Mathf.Max(c.Hunger, c.Thirst) < 45f;
        return new(fine ? CrewMood.Content : CrewMood.Steady, "");
    }

    /// <summary>The heaviest cause. General nerves only count as the reason when nothing in particular explains a good part of them.</summary>
    static string Most(Dictionary<string, float> load)
    {
        var named = load.Where(l => l.Key != "nerves" && l.Value >= 8f).OrderByDescending(l => l.Value).ThenBy(l => l.Key, StringComparer.Ordinal).ToList();
        return named.Count > 0 ? named[0].Key : load.OrderByDescending(l => l.Value).First().Key;
    }

    /// <summary>What a Steward's optic shows. Its stage is its own (WARDEN drifts); a machine without power has no stage worth showing.</summary>
    public static UnitState Of(TankSim s, CrewMember unit, bool booting) =>
        unit.Deactivated ? UnitState.Off : unit.Inert ? UnitState.Flat : booting ? UnitState.Boot : s.StageOf(unit) switch
        {
            StewardStage.Lockdown => UnitState.Lockdown, StewardStage.Interfering => UnitState.Interfering,
            _ when unit.Battery < 25f => UnitState.Low,
            StewardStage.Logging => UnitState.Logging, _ => UnitState.Docile,
        };

    public static UnitState StateOf(TankSim s, CrewMember unit) => Of(s, unit, unit.Anim.Action == CrewAction.Boot);

    // ---------- the words ----------
    static readonly List<string> Errors = new();
    static Dictionary<string, Dict> _moods, _causes;
    static Dictionary<string, Dict> Load(string list) => DataFile.List(CrewVoices.Dir, list, Errors).ToDictionary(e => Sv.S(e.entry, "id"), e => e.entry);
    static Dict MoodWords(CrewMood m) => (_moods ??= Load("moods")).GetValueOrDefault(m.ToString().ToLowerInvariant(), new Dict());

    /// <summary>One word for a card.</summary>
    public static string Label(TankSim s, CrewMember c) => c.IsSteward ? StewardData.Of(c.Id)?.State(StateOf(s, c).ToString().ToLowerInvariant()).label ?? ""
        : c.IsDead ? "DEAD" : Sv.S(MoodWords(Of(s, c).Mood), "label");

    /// <summary>The sentence in their file: the reason if there is one.</summary>
    public static string Why(TankSim s, CrewMember c)
    {
        if (c.IsSteward) return StewardData.Of(c.Id)?.State(StateOf(s, c).ToString().ToLowerInvariant()).note ?? "";
        if (c.IsDead) return "";
        var r = Of(s, c);
        return (_causes ??= Load("causes")).TryGetValue(r.Cause, out var cause) ? s.Fill(Sv.S(cause, "text"), c) : Sv.S(MoodWords(r.Mood), "calm");
    }

    /// <summary>Every cause the code can name, for the data check.</summary>
    public static IEnumerable<string> Causes => News.Keys.Concat(new[] { "nerves", "hunger", "thirst", "fatigue", "hurt", "dirty", "trust", "resentment", "obeyed", "defied", "rival" });
}
