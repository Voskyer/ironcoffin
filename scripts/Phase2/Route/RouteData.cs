using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>A kind of ground: how fast the hull crosses it and what a watch of walking there costs.</summary>
public sealed record Terrain(string Id, string Name, float Weight, float Pace, float Risk, float Wear, float Heat, float Noise, float Stress, bool Rad, string Look, string Hazard)
{
    /// <summary>Ground of the descent (v0.29): only on the map of a mission that names it.</summary>
    public bool Deep { get; init; }
    public static Terrain From(Dict d) => new(Sv.S(d, "id"), Sv.S(d, "name"), Sv.F(d, "weight", 1f), Sv.F(d, "pace", 12f), Sv.F(d, "risk"), Sv.F(d, "wear"), Sv.F(d, "heat"), Sv.F(d, "noise"),
        Sv.F(d, "stress"), Sv.B(d, "rad"), Sv.S(d, "look"), Sv.S(d, "hazard")) { Deep = Sv.B(d, "deep") };

    /// <summary>How hard the ground is on hull and crew, 1 (easy) to 5: wear, heat, radiation, slow going and nerves together.</summary>
    public int Difficulty => Mathf.Clamp(Mathf.RoundToInt(0.6f + Wear * 0.9f + Mathf.Max(0f, Heat) * 0.22f + (Rad ? 1.2f : 0f) + Stress * 0.4f + (16f - Pace) * 0.1f), 1, 5);
    /// <summary>How likely it is that something happens there.</summary>
    public string RiskWord => Risk < 0.14f ? "LOW" : Risk < 0.26f ? "MEDIUM" : Risk < 0.38f ? "HIGH" : "SEVERE";
}

/// <summary>A kind of stopping place, and what can be done there.</summary>
public sealed record Halt(string Id, string Name, float Weight, string Text, string[] Services, string[] Places)
{
    /// <summary>A stopping place of the descent: only on the map of a mission that names it.</summary>
    public bool Deep { get; init; }
}

/// <summary>One thing the crew can spend a watch on at a halt. `Advocate` asks for it (with `Say`) while the `When` tests hold.</summary>
public sealed record Service(string Id, StoryOption Option, string Advocate, string Say, string[] When);

/// <summary>Somebody's view of a card: which option they are for (counted from 0).</summary>
public sealed record RoadVoice(string Who, string Text, int Favours, string[] Requires)
{
    public static List<RoadVoice> List(Dict d) => DataFile.Objects(d, "voices").Select(v => new RoadVoice(Sv.S(v, "who"), Sv.S(v, "text"), Sv.I(v, "favours"), DataFile.Strings(v, "requires"))).ToList();
}

/// <summary>Something that can happen on the road.</summary>
public sealed class Encounter : StoryEntry
{
    public string Kind = "", Stance = "";
    /// <summary>What the scope shows while the hull stands here ("" = the ground it is walking on), and for a fight: who it is and how far off.</summary>
    public string Vista = "", Foe = "", Picture = "";
    public float FoeRange;
    /// <summary>Kinds of ground it can happen on / missions it belongs to / stopping places it can happen at. Empty = any.</summary>
    public string[] Ground = System.Array.Empty<string>(), Missions = System.Array.Empty<string>(), Places = System.Array.Empty<string>();
    public List<RoadVoice> Voices = new();
    public List<StoryOption> Options = new();
    public static Encounter From(string file, Dict d) => new Encounter
    {
        Kind = Sv.S(d, "kind"), Stance = Sv.S(d, "stance"), Vista = Sv.S(d, "vista"), Foe = Sv.S(Sv.D(d, "foe"), "kind"), FoeRange = Sv.F(Sv.D(d, "foe"), "range"),
        Ground = DataFile.Strings(d, "ground"), Missions = DataFile.Strings(d, "missions"), Places = DataFile.Strings(d, "places"), Options = DataFile.Objects(d, "options").Select(StoryOption.From).ToList(),
        Voices = RoadVoice.List(d), Picture = Sv.S(d, "picture"),
    }.Read<Encounter>(file, d);
    protected override IEnumerable<StoryOption> Ways => Options;
}

/// <summary>What somebody says about a road with a certain quality.</summary>
public sealed record Opinion(string Who, string About, bool For, string Text);

/// <summary>A line of the battle-stations beat. Nobody named = a caption.</summary>
public sealed record StationLine(string Who, string Text);

/// <summary>One mission: the order, where it leads, and what waits there.</summary>
public sealed class Mission
{
    public Dict Data;
    public string Id => Sv.S(Data, "id");
    public string Code => Sv.S(Data, "code");
    public string Title => Sv.S(Data, "title");
    public string Target => Sv.S(Data, "target");
    public int Columns => Sv.I(Data, "columns", 2);
    /// <summary>The target has to be shot at: the arrival card is built from the guns.</summary>
    public bool Test => Sv.B(Data, "test");
    public bool Repeat => Sv.B(Data, "repeat");
    /// <summary>Nothing hostile happens on this one, and only what was written for it does.</summary>
    public bool Peaceful => Sv.B(Data, "peaceful");
    /// <summary>A one-day march: every leg is one watch, the hull stops at every place on the way, and a halt costs no time. `Stops` = the only
    /// kinds of stopping place on its map (empty = all).</summary>
    public bool Brisk => Sv.B(Data, "brisk");
    public string[] Stops => DataFile.Strings(Data, "halts");
    /// <summary>The fewest things met on the way, and the ones that always come first, in order.</summary>
    public int Least => Sv.I(Data, "least", 1);
    public string[] First => DataFile.Strings(Data, "first");
    /// <summary>The scene that opens the moment the mission is closed.</summary>
    public string Then => Sv.S(Data, "then");
    /// <summary>The descent (v0.29). `Layer` = the number of the circle, 1 to 9 (v0.31), with its name, and how many minutes ORTHO takes to answer there. `Grounds` = the only kinds of
    /// ground on its map (empty = the ordinary ones). `Own` = only what was written for it is met on the way. `After` = scenes that open once
    /// the target is dealt with, each only if its own tests hold: this is where old choices are paid for.</summary>
    public int Layer => Sv.I(Data, "layer");
    public string LayerName => Sv.S(Data, "layer_name");
    /// <summary>What the circle is about, in a word (v0.31): LIMBO, ATTACHMENT, GLUTTONY and so on. For the map and the account.</summary>
    public string Circle => Sv.S(Data, "circle");
    public int Delay => Sv.I(Data, "delay", -1);
    public string[] Grounds => DataFile.Strings(Data, "grounds");
    public bool Own => Sv.B(Data, "own");
    public string[] After => DataFile.Strings(Data, "after");
    /// <summary>How much likelier trouble is than the ground alone would have it / the share of watches with no radar, in percent /
    /// what the Stewards gain each morning on this road.</summary>
    public float Risk => Sv.F(Data, "risk", 1f);
    public int Blind => Sv.I(Data, "blind");
    public float Pressure => Sv.F(Data, "pressure");
    /// <summary>v0.30. `Lure` = the encounter that takes her down into this layer: it is always the first thing met, and until it is met the hull
    /// still counts as being in the layer above. `Threats` = what hunts here in place of the surface's four kinds (empty = those).
    /// `Wear` = how much harder this layer's ground is on the hull than the same ground would be above.</summary>
    public string Lure => Sv.S(Data, "lure");
    public string[] Threats => DataFile.Strings(Data, "threats");
    public float Wear => Sv.F(Data, "wear", 1f);
    /// <summary>What a watch of walking draws from the stores on top of the ground.</summary>
    public Dict Upkeep => Sv.D(Data, "upkeep");
    public string S(string key) => Sv.S(Data, key);
    public Dict D(string key) => Sv.D(Data, key);
    public string[] Dispatch => DataFile.Strings(Data, "dispatch");
    public List<StationLine> Stations => DataFile.Objects(Data, "stations").Select(l => new StationLine(Sv.S(l, "who"), Sv.S(l, "text"))).ToList();
    public List<StoryOption> Options => DataFile.Objects(Data, "options").Select(StoryOption.From).ToList();
}

/// <summary>Everything written for the road, loaded once from res://data/missions/. Format: data/README.md, "Missions and the route map".</summary>
public static class RouteData
{
    public const string Dir = "res://data/missions/";
    public static readonly string[] Abouts = { "short", "long", "risky", "quiet", "rad", "hot", "rough", "market", "stops", "nostops" };
    public static readonly string[] Looks = { "flat", "dots", "blocks", "ridges", "waves", "cracks", "cross", "masts" };
    public static readonly string[] Kinds = { "enemy", "hail", "anomaly", "breakdown" };
    public static readonly string[] Seats = { "map", "hear", "committed", "held", "live" };
    public static readonly List<string> Errors = new();
    static List<Terrain> _terrain;
    static List<Halt> _halts;
    static List<Service> _services;
    static List<Encounter> _encounters, _halting;
    static List<Opinion> _opinions;
    static List<Mission> _missions;
    static Dict _seat;

    static List<T> Load<T>(string key, System.Func<string, Dict, T> make) => DataFile.List(Dir, key, Errors).Select(e => make(e.file, e.entry)).ToList();
    public static List<Terrain> Terrains => _terrain ??= Load("terrain", (_, d) => Terrain.From(d));
    public static List<Halt> Halts => _halts ??= Load("halts", (_, d) => new Halt(Sv.S(d, "id"), Sv.S(d, "name"), Sv.F(d, "weight", 1f), Sv.S(d, "text"), DataFile.Strings(d, "services"), DataFile.Strings(d, "places")) { Deep = Sv.B(d, "deep") });
    public static List<Service> Services => _services ??= Load("services", (_, d) => new Service(Sv.S(d, "id"), StoryOption.From(d), Sv.S(d, "advocate"), Sv.S(d, "say"), DataFile.Strings(d, "when")));
    public static List<Encounter> Encounters => _encounters ??= Load("encounters", Encounter.From);
    /// <summary>What can come up while the hull stands at a stopping place.</summary>
    public static List<Encounter> HaltEvents => _halting ??= Load("halt_events", Encounter.From);
    public static List<Opinion> Opinions => _opinions ??= Load("opinions", (_, d) => new Opinion(Sv.S(d, "who"), Sv.S(d, "about"), Sv.S(d, "stance") == "for", Sv.S(d, "text")));
    public static List<Mission> Missions => _missions ??= Load("missions", (_, d) => new Mission { Data = d });

    public static Terrain Ground(string id) => Terrains.First(t => t.Id == id);
    public static Halt Place(string id) => Halts.FirstOrDefault(h => h.Id == id);
    public static Mission Mission(string id) => Missions.FirstOrDefault(m => m.Id == id);

    static List<GuidePage> _guide;
    /// <summary>The field manual, in the order it is read.</summary>
    public static List<GuidePage> Guide => _guide ??= Load("guide", GuidePage.From);

    static Dict _climb;
    /// <summary>How the standing orders get harder: added per order done (risk and wear as shares, stress in points), up to `cap` orders.</summary>
    static Dict Climbing => _climb ??= DataFile.Files(Dir, Errors).Select(f => f.root).FirstOrDefault(r => r.ContainsKey("escalation")) is { } root ? Sv.D(root, "escalation") : new Dict();
    public static float Climb(string key) => Sv.F(Climbing, key);
    public static int Escalation(string key) => Sv.I(Climbing, key);

    static Dict Seat => _seat ??= DataFile.Files(Dir, Errors).Select(f => f.root).FirstOrDefault(r => r.ContainsKey("seat")) is { } root ? Sv.D(root, "seat") : new Dict();
    /// <summary>A line printed on the route map itself.</summary>
    public static string Line(string key) => Sv.S(Seat, key);
    /// <summary>What people who will not (sulk) or cannot (shaken) give an opinion say instead.</summary>
    public static string[] Pool(string key) => DataFile.Strings(Seat, key);
}
