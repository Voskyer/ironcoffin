using System.Collections.Generic;
using System.Linq;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>Something one crewmate asks for. One-off unless Repeat.</summary>
public sealed class Request : StoryEntry
{
    public string Tag = "REQUEST";
    public bool Repeat;
    public string[] Lines;
    public List<StoryOption> Options;
    public static Request From(string file, Dict d) => new Request
    {
        Tag = Sv.S(d, "tag", "REQUEST"), Repeat = Sv.B(d, "repeat"), Lines = DataFile.Strings(d, "lines"),
        Options = DataFile.Objects(d, "options").Select(StoryOption.From).ToList(),
    }.Read<Request>(file, d);
}

/// <summary>A subject people bring up at breakfast, with the Commander's possible replies.</summary>
public sealed class Topic
{
    public string Id, Tag;
    public List<StoryOption> Replies;
}

/// <summary>One person's writing: data/crew/&lt;id&gt;.json.</summary>
public sealed class Voice
{
    public string Id, File, Manner, Bio;
    /// <summary>What the dossier says for their flaw while the Stewards are still a secret (only if the flaw would give them away).</summary>
    public string FlawUnsaid;
    /// <summary>What they say when the Commander stops to talk (dossier window), by pool. See talk.json.</summary>
    public readonly Dictionary<string, string[]> Talk = new();
    public readonly Dictionary<string, string[]> Lines = new();
    public readonly Dictionary<string, string[]> Abandoned = new();
    public List<Request> Requests = new();
}

/// <summary>Loads everything the crew say from res://data/crew/ (topics.json plus one file per person).</summary>
public static class CrewVoices
{
    public const string Dir = "res://data/crew/";
    public static readonly string[] Stages = { "pleading", "rage", "paranoia" };
    public static readonly List<string> Errors = new();
    static Dictionary<string, Topic> _topics;
    static Dictionary<string, Voice> _voices;

    public static Dictionary<string, Topic> Topics { get { Load(); return _topics; } }
    public static Dictionary<string, Voice> Voices { get { Load(); return _voices; } }

    static void Load()
    {
        if (_topics != null) return;
        _topics = new(); _voices = new();
        foreach (var (file, root) in DataFile.Files(Dir, Errors))
        {
            foreach (var d in DataFile.Objects(root, "topics"))
            {
                string id = Sv.S(d, "id");
                if (!_topics.TryAdd(id, new Topic { Id = id, Tag = Sv.S(d, "tag"), Replies = DataFile.Objects(d, "replies").Select(StoryOption.From).ToList() }))
                    Errors.Add($"{file}: duplicate topic '{id}'");
            }
            if (!root.ContainsKey("id")) continue;
            var v = new Voice { Id = Sv.S(root, "id"), File = file, Manner = Sv.S(root, "manner"), Bio = Sv.S(root, "bio"), FlawUnsaid = Sv.S(root, "flaw_unsaid") };
            foreach (var (k, _) in Sv.D(root, "talk")) v.Talk[k.AsString()] = DataFile.Strings(Sv.D(root, "talk"), k.AsString());
            foreach (var (k, _) in Sv.D(root, "lines")) v.Lines[k.AsString()] = DataFile.Strings(Sv.D(root, "lines"), k.AsString());
            foreach (var (k, _) in Sv.D(root, "abandoned")) v.Abandoned[k.AsString()] = DataFile.Strings(Sv.D(root, "abandoned"), k.AsString());
            v.Requests = DataFile.Objects(root, "requests").Select(r => Request.From(file, r)).ToList();
            if (!_voices.TryAdd(v.Id, v)) Errors.Add($"{file}: '{v.Id}' has two files");
        }
    }

    public static string[] LinesFor(string crewId, string topic) =>
        Voices.TryGetValue(crewId, out var v) && v.Lines.TryGetValue(topic, out var l) ? l : System.Array.Empty<string>();

    /// <summary>Days outside turn pleading into rage, and rage into something else.</summary>
    public static string StageOn(int day) => day <= 3 ? Stages[0] : day <= 6 ? Stages[1] : Stages[2];

    public static string Abandoned(string crewId, int day, int n) =>
        Voices.TryGetValue(crewId, out var v) && v.Abandoned.TryGetValue(StageOn(day), out var l) && l.Length > 0 ? l[n % l.Length] : "...";
}
