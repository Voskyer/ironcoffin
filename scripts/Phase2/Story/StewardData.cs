using System;
using System.Collections.Generic;
using System.Linq;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>Something one Steward does in the zone it was given, at one stage of its escalation.</summary>
public sealed class ZoneAct : StoryEntry
{
    public Zone Zone;
    public StewardStage Stage;
    public static ZoneAct From(string file, Dict d) => new ZoneAct
    {
        Zone = Enum.TryParse<Zone>(Sv.S(d, "zone"), true, out var z) ? z : Zone.OffDuty,
        Stage = Enum.TryParse<StewardStage>(Sv.S(d, "stage"), true, out var s) ? s : StewardStage.Offline,
    }.Read<ZoneAct>(file, d);
}

/// <summary>The two units talking to each other overnight, as the terminal overheard it.</summary>
public sealed class CrossTalk : StoryEntry
{
    public string[] Lines = Array.Empty<string>();
    public static CrossTalk From(string file, Dict d) => new CrossTalk { Lines = DataFile.Strings(d, "lines") }.Read<CrossTalk>(file, d);
}

/// <summary>One Steward's written personality: who built it to be what, what its panel says, how it writes its log.</summary>
public sealed class StewardProfile
{
    public string Id = "", Name = "", Model = "", Doctrine = "", Origin = "", Refusal = "", Voice = "", GaugeLine = "", Bio = "";
    public Dict Readouts = new(), Logs = new(), Talk = new(), States = new();
    public List<ZoneAct> ZoneActs = new();

    static string Turn(Dict from, StewardStage stage, int day)
    {
        var pool = DataFile.Strings(from, stage.ToString().ToLowerInvariant());
        return pool.Length == 0 ? "" : pool[day % pool.Length];
    }
    public string Readout(StewardStage stage, int day) => Turn(Readouts, stage, day);
    /// <summary>What the unit's portrait says it is doing (UnitState, lower case), and the line under it in its file.</summary>
    public (string label, string note) State(string state) => DataFile.Strings(States, state) is { Length: 2 } s ? (s[0], s[1]) : ("", "");
    public string LogLine(StewardStage stage, int day) => Turn(Logs, stage, day);
    public IEnumerable<ZoneAct> Acts(Zone zone, StewardStage stage) => ZoneActs.Where(a => a.Zone == zone && a.Stage == stage);

    public static StewardProfile From(string file, Dict d) => new()
    {
        Id = Sv.S(d, "id"), Name = Sv.S(d, "name"), Model = Sv.S(d, "model"), Doctrine = Sv.S(d, "doctrine"), Origin = Sv.S(d, "origin"),
        Refusal = Sv.S(d, "refusal"), Voice = Sv.S(d, "voice"), GaugeLine = Sv.S(d, "gauge_line"), Readouts = Sv.D(d, "readouts"), Logs = Sv.D(d, "logs"), States = Sv.D(d, "states"), Bio = Sv.S(d, "bio"), Talk = Sv.D(d, "talk"),
        ZoneActs = DataFile.Objects(d, "zone_acts").Select(a => ZoneAct.From(file, a)).ToList(),
    };
}

/// <summary>Everything written for CANTOR and WARDEN as individuals, loaded once from res://data/stewards/.</summary>
public static class StewardData
{
    public const string Dir = "res://data/stewards/";
    public static readonly string[] Stages = { "offline", "docile", "logging", "interfering", "lockdown" };
    public static readonly List<string> Errors = new();
    static List<StewardProfile> _all;
    static List<CrossTalk> _talk;

    public static List<StewardProfile> All => _all ??= DataFile.Files(Dir, Errors).Where(f => f.root.ContainsKey("doctrine")).Select(f => StewardProfile.From(f.file, f.root)).ToList();
    public static List<CrossTalk> Crosstalk => _talk ??= DataFile.List(Dir, "crosstalk", Errors).Select(e => CrossTalk.From(e.file, e.entry)).ToList();
    public static StewardProfile Of(string id) => All.FirstOrDefault(p => p.Id == id);
}
