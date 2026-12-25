using System;
using System.Collections.Generic;
using System.Linq;
using IronCoffin.Core;
using static IronCoffin.Phase2.TankSim;

namespace IronCoffin.Phase2;

public sealed class BriefingLine
{
    public CrewMember Who;
    public string Topic, Tag, Text, Outcome = "";
    public readonly List<EventOption> Options = new();
    public bool Answered => Outcome != "";
}

/// <summary>Breakfast at the galley table. Every surviving crewmate says one thing, picked from how they are doing, what they believe
/// and what has happened. The words and the replies are data (res://data/crew/); this class only decides who raises what.</summary>
public sealed partial class Briefing
{
    public const string AskPrefix = "ask:";
    /// <summary>Every subject Candidates() can raise. Each needs replies in topics.json and lines in every crewmate's file.</summary>
    public static readonly string[] Raised =
    {
        "hunger", "thirst", "hygiene", "fatigue", "health", "grudge", "favoured", "shorted", "impact", "comms", "rescued", "came_back", "exiled", "hatch",
        "scope", "radio", "steward", "golems", "golems_asleep", "golems_found", "reactor", "dark", "friction", "obeyed", "defied", "track_system", "track_defiant",
        "cantor", "warden", "theft", "first_meal", "graveyard", "ally", "ally_gone", "mission_over", "ambush", "blind", "ledger", "uniform", "vault", "old_crew", "guests", "menu", "drift", "recruit", "rig", "ward", "silence",
    };
    public readonly List<BriefingLine> Lines = new();
    /// <summary>What the Commander is thinking while the others talk.</summary>
    public string Thought = "";
    readonly TankSim _sim;
    readonly AegisTerminal _aegis;
    readonly Dictionary<string, string> _lastTopic = new();
    readonly Dictionary<string, int> _said = new(); // "crew/topic" -> times used, so a line is not repeated until the others are spent

    public Briefing(TankSim sim, AegisTerminal aegis) { _sim = sim; _aegis = aegis; }

    public BriefingLine Current => Lines.FirstOrDefault(l => !l.Answered);
    public int Unanswered => Lines.Count(l => !l.Answered);

    public void Build()
    {
        Lines.Clear();
        bool reveal = _sim.Story.Flags.Remove("steward_reaction_due");
        var used = new List<string>();
        foreach (var c in _sim.Living.Where(c => !c.IsCommander))
        {
            string last = _lastTopic.GetValueOrDefault(c.Id, "");
            string topic = reveal ? "golems_found" : Candidates(c)
                .Select(t => (t.topic, score: t.score - (t.topic == last ? 30f : 0f) - 40f * used.Count(u => u == t.topic)))
                .OrderByDescending(t => t.score).First().topic;
            used.Add(topic);
            _lastTopic[c.Id] = topic;
            if (topic.StartsWith(AskPrefix) && AskOf(c, topic) is { Repeat: false }) _sim.Story.Flags.Add(AskedFlag(c, topic));
            Lines.Add(Compose(c, topic, Words(c, topic)));
        }
        if (_sim.Living.FirstOrDefault(c => c.IsCommander) is { } boss)
        {
            string on = reveal ? "golems_found" : Candidates(boss).Where(t => CrewVoices.LinesFor(boss.Id, t.topic).Length > 0)
                .OrderByDescending(t => t.score - (t.topic == _lastTopic.GetValueOrDefault(boss.Id) ? 30f : 0f)).FirstOrDefault().topic ?? "quiet";
            _lastTopic[boss.Id] = on;
            Thought = Words(boss, on);
        }
        // breakfast has dealt with the news, but people carry it in their faces for the rest of the day
        _sim.Recent.Clear(); _sim.Recent.UnionWith(_sim.Overnight);
        _sim.Overnight.Clear();
    }

    /// <summary>Everything on this person's mind, weighted by need, events and belief.</summary>
    IEnumerable<(string topic, float score)> Candidates(CrewMember c)
    {
        var night = _sim.Overnight;
        var story = _sim.Story;
        float Cares(params string[] beliefs) => beliefs.Contains(c.Belief) ? 16f : 0f;
        if (!_sim.StandingDown) foreach (var ask in Asks(c)) yield return (AskPrefix + ask.Id, ask.Repeat ? 33f : 57f + ask.Weight);
        if (c.IsCommander) yield return ("quiet", 30f);
        // the debrief at the end of Mission 1 is about Mission 1 and nothing else
        if (_sim.StandingDown)
        {
            yield return ("first_meal", 200f + Cares("Fair shares for all"));
            yield return ("mission_over", 196f + Cares("Orders are sacred", "Shoot first"));
            if (story.Has("ally_met")) yield return ("ally", 198f + Cares("Every life counts", "Command buries its mistakes"));
            if (story.Has("proof_dump")) yield return ("graveyard", 194f + Cares("Command abandoned us", "Somebody must be in charge"));
            yield break;
        }
        if (night.Contains("mission")) yield return ("mission_over", 86f + Cares("Orders are sacred"));
        if (night.Contains("uniform")) yield return ("uniform", 74f + Cares("Fair shares for all", "Somebody must be in charge", "Orders are sacred", "Every life counts"));
        if (night.Contains("ambush")) yield return ("ambush", 76f + Cares("Shoot first"));
        if (night.Contains("ally")) yield return (story.Has("ally_lost") || story.Has("ally_turned") ? "ally_gone" : story.Has("mercy_down") ? "mercy" : "ally", 80f + Cares("Every life counts"));
        if (night.Contains("ledger")) yield return ("ledger", 84f + Cares("Command buries its mistakes", "Command abandoned us", "Orders are sacred"));
        if (night.Contains("vault")) yield return ("vault", 82f + Cares("Command buries its mistakes", "Shoot first", "Machines don't lie"));
        if (night.Contains("old_crew")) yield return ("old_crew", 82f + Cares("Every life counts", "Fair shares for all", "Somebody must be in charge"));
        if (night.Contains("guests")) yield return ("guests", 81f + Cares("Every life counts", "Fair shares for all"));
        if (night.Contains("drift")) yield return ("drift", 79f + Cares("The scale does not flatter", "The mission outlives us", "Fair shares for all"));
        if (night.Contains("rig")) yield return ("rig", 83f + Cares("Fair shares for all", "Every life counts", "The scale does not flatter"));
        if (night.Contains("ward")) yield return ("ward", 87f + Cares("Every life counts", "The scale does not flatter", "The mission outlives us", "Command buries its mistakes"));
        if (night.Contains("silence")) yield return ("silence", 88f + Cares("Orders are sacred", "Machines don't lie", "Command abandoned us"));
        if (night.Contains("menu")) yield return ("menu", 58f + Cares("Fair shares for all"));
        if (_sim.Vetting.Waiting != null) yield return ("recruit", 72f + Cares("The scale does not flatter", "Every life counts"));
        if (_sim.March.Mission is { Blind: > 0 }) yield return ("blind", 60f + Cares("Machines don't lie"));
        if (c.Hunger >= 45f) yield return ("hunger", c.Hunger + 10f);
        if (c.Thirst >= 45f) yield return ("thirst", c.Thirst + 15f);
        if (c.Hygiene <= 40f) yield return ("hygiene", 100f - c.Hygiene);
        if (c.Fatigue >= 60f) yield return ("fatigue", c.Fatigue + 5f);
        if (c.Health < 65f) yield return ("health", 135f - c.Health);
        if (c.Resentment >= 35f) yield return ("grudge", 50f + c.Resentment / 2f + (c.Flaw == "Paranoid" ? 10f : 0f));
        if (c.Food == Share.Extra && _sim.Living.Any(o => o.Food < Share.Normal)) yield return ("favoured", 61f);
        if (c.Food < Share.Normal && _sim.Living.Any(o => o.Food > c.Food)) yield return ("shorted", 63f + (c.Flaw == "Paranoid" ? 8f : 0f));
        if (night.Contains("impact")) yield return ("impact", 72f + Cares("Shoot first"));
        if (_aegis.MorningComms != "" || night.Contains("broadcast")) yield return ("comms", 58f + Cares("Every life counts"));
        if (night.Contains("rescue")) yield return c.Id == story.RescuedId ? ("came_back", 130f) : ("rescued", 88f);
        if (night.Contains("exile")) yield return ("exiled", 92f);
        if (night.Contains("hatch")) yield return ("hatch", 78f + Cares("Orders are sacred", "Command abandoned us", "Command buries its mistakes"));
        if (night.Contains("scope")) yield return ("scope", 67f + Cares("Shoot first"));
        if (night.Contains("radio")) yield return ("radio", 65f + Cares("Command abandoned us", "Orders are sacred", "Command buries its mistakes"));
        if (!_sim.StewardsCalm) yield return ("steward", 60f + 8f * (int)story.Stage);
        else if (night.Contains("steward")) yield return ("steward", 66f);
        else if (_sim.StewardsKnown) yield return (story.Stage == StewardStage.Offline ? "golems_asleep" : "golems", 42f);
        // the Steward you work beside is the one you have an opinion about
        float dread = c.Flaw == "Terrified of Stewards" ? 14f : 0f;
        if (_sim.WorksBeside(c, _sim.Cantor)) yield return ("cantor", 56f + dread + Cares("Orders are sacred", "Machines don't lie"));
        if (_sim.WorksBeside(c, _sim.Warden)) yield return ("warden", 58f + dread + 5f * (int)_sim.StageOf(_sim.Warden) + Cares("Command buries its mistakes"));
        if (night.Contains("theft") && c.Id != story.ThiefId) yield return ("theft", 62f + Cares("Fair shares for all") + (c.Flaw == "Paranoid" ? 12f : 0f));
        if (_sim.Heat >= 60f) yield return ("reactor", _sim.Heat + Cares("Machines don't lie"));
        if (_sim.SilentRunning) yield return ("dark", 58f);
        if (_sim.RivalOf(c) is { } rival) yield return ("friction", 40f + story.FrictionOf(c.Id, rival.Id) / 2f);
        float politics = Cares("Orders are sacred", "Command abandoned us", "Somebody must be in charge", "Command buries its mistakes");
        if (_aegis.LastReply == OrderReply.Obey) yield return ("obeyed", 52f + politics);
        if (_aegis.LastReply == OrderReply.Defy) yield return ("defied", 52f + politics);
        if (story.Track == Track.System) yield return ("track_system", 46f + politics);
        if (story.Track == Track.Defiant) yield return ("track_defiant", 46f + politics);
    }

    // ---------- personal requests ----------
    static string AskedFlag(CrewMember c, string topic) => $"asked_{c.Id}_{topic[AskPrefix.Length..]}";
    static Request AskOf(CrewMember c, string topic) => CrewVoices.Voices[c.Id].Requests.First(r => AskPrefix + r.Id == topic);

    IEnumerable<Request> Asks(CrewMember c)
    {
        if (!CrewVoices.Voices.TryGetValue(c.Id, out var v)) yield break;
        // the everyday suggestions take turns
        var every = v.Requests.Where(r => r.Repeat && r.Fits(_sim)).ToList();
        if (every.Count > 0) yield return every[_sim.Day % every.Count];
        // at most one special request a day, in the order they were written
        if (v.Requests.FirstOrDefault(r => !r.Repeat && r.Fits(_sim) && !_sim.Story.Has(AskedFlag(c, AskPrefix + r.Id))) is { } special) yield return special;
    }

    // ---------- words ----------
    /// <summary>The next unused line this person has on a subject.</summary>
    string Words(CrewMember c, string topic)
    {
        var pool = topic.StartsWith(AskPrefix) ? AskOf(c, topic).Lines : CrewVoices.LinesFor(c.Id, topic);
        pool = Silence.Spoken(_sim, pool, CrewVoices.LinesFor(c.Id, "silence"));
        if (pool.Length == 0) return "...";
        string key = c.Id + "/" + topic;
        int n = _said.GetValueOrDefault(key, _sim.Day % pool.Length);
        _said[key] = n + 1;
        return _sim.Fill(pool[n % pool.Length], c);
    }

    BriefingLine Compose(CrewMember c, string topic, string text)
    {
        var line = new BriefingLine { Who = c, Topic = topic, Text = text };
        var ask = topic.StartsWith(AskPrefix) ? AskOf(c, topic) : null;
        line.Tag = ask?.Tag ?? CrewVoices.Topics[topic].Tag;
        foreach (var o in (ask?.Options ?? CrewVoices.Topics[topic].Replies).Where(o => Conditions.All(o.Requires, _sim, c)))
            line.Options.Add(new EventOption
            {
                Label = _sim.Fill(o.Label, c), Hint = _sim.Fill(o.Hint, c),
                Apply = () => { string said = _sim.Fill(o.Text, c); Effects.Apply(_sim, o.Effects, c); return said; },
            });
        return line;
    }

    // ---------- the conversation ----------
    public string Answer(BriefingLine line, int index)
    {
        if (line == null || line.Answered || index < 0 || index >= line.Options.Count) return "";
        line.Outcome = line.Options[index].Apply();
        _sim.Say($"BREAKFAST - {line.Who.Name}: {line.Outcome}", false);
        return line.Outcome;
    }

    /// <summary>Stand up from the table. Anyone you didn't answer remembers it.</summary>
    public void Finish()
    {
        foreach (var l in Lines.Where(l => !l.Answered))
        {
            Mood(l.Who, trust: -4f, resentment: 4f);
            l.Outcome = "You left the table without answering.";
        }
    }
}
