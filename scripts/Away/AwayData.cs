using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Away;

public sealed record CoverTier(string Id, string Name, int Mitigation, string Text);
public sealed record SuitDef(string Id, string Name, string Look, int Seal, int Armour, int Move, int Breach, int Patches, string Text);
public sealed record TankDef(string Id, string Name, int O2, int Move, string Text);
/// <summary>A gun, the heavy tool, or something to hit with. Range 1 = at arm's length: cover does not count.</summary>
public sealed record WeaponDef(string Id, string Name, string Kind, int Aim, int Min, int Max, int Range, int Near, int Falloff, float Ammo, float Fuel, string Store, float Pierce, string Breaks, int Door, int Salvage, string Text)
{
    public bool Reach => Range <= 1;
    public static WeaponDef From(Dict d, string kind = null)
    {
        var dmg = d.ContainsKey("damage") ? d["damage"].AsGodotArray() : new Godot.Collections.Array { 0, 0 };
        return new(Sv.S(d, "id"), Sv.S(d, "name"), kind ?? Sv.S(d, "kind", "gun"), Sv.I(d, "aim"), dmg[0].AsInt32(), dmg[1].AsInt32(), Sv.I(d, "range", 1), Sv.I(d, "near", 1), Sv.I(d, "falloff"),
            Sv.F(d, "ammo"), Sv.F(d, "fuel"), Sv.S(d, "store"), Sv.F(d, "pierce"), Sv.S(d, "breaks"), Sv.I(d, "door"), Sv.I(d, "salvage"), Sv.S(d, "text"));
    }
}
public sealed record RobotDef(string Id, string Name, string Given, string Look, int Hp, int Armour, int Move, int Carry, float Battery, string Role, WeaponDef Melee, int Salvage, string[] Requires, string Text);
public sealed record FoeDef(string Id, string Name, string Look, int Hp, int Armour, int Move, WeaponDef Gun, WeaponDef Melee, string Mind, float Nerve);

/// <summary>One thing that can be chosen at a door, a valve, a terminal, a sample, a locker or a body.</summary>
public sealed class NodeOption
{
    public string Label = "", Hint = "", Text = "", Needs = "", Fight = "", Goto = "", Mark = "", Spool = "";
    public int Beats = 1, Seal;
    public bool Hazard, Leave, Sacrifice;
    public string[] Requires = System.Array.Empty<string>(), Loot = System.Array.Empty<string>();
    public Dict Effects = new();
    public static NodeOption From(Dict d) => new()
    {
        Label = Sv.S(d, "label"), Hint = Sv.S(d, "hint"), Text = Sv.S(d, "text"), Needs = Sv.S(d, "needs"), Fight = Sv.S(d, "fight"), Goto = Sv.S(d, "goto"), Mark = Sv.S(d, "mark"), Spool = Sv.S(d, "spool"),
        Beats = Sv.I(d, "beats", 1), Seal = Sv.I(d, "seal"), Hazard = Sv.B(d, "hazard"), Leave = Sv.B(d, "leave"), Sacrifice = Sv.B(d, "sacrifice"),
        Requires = DataFile.Strings(d, "requires"), Loot = DataFile.Strings(d, "loot"), Effects = Sv.D(d, "effects"),
    };
}

/// <summary>A place in a room where the party stops: something of its own to decide, or one of the story's own cards (`card`).</summary>
public sealed class NodeDef
{
    public string Id = "", Kind = "", Title = "", Text = "", Card = "", Picture = "";
    public Vector2I At, Stand;
    public bool Auto;
    public string[] Requires = System.Array.Empty<string>();
    public List<NodeOption> Options = new();
    public static NodeDef From(Dict d) => new()
    {
        Id = Sv.S(d, "id"), Kind = Sv.S(d, "kind", "look"), Title = Sv.S(d, "title"), Text = Sv.S(d, "text"), Card = Sv.S(d, "card"), Picture = Sv.S(d, "picture"), Auto = Sv.B(d, "auto"),
        At = AwayData.Cell(d, "at"), Stand = AwayData.Cell(d, d.ContainsKey("stand") ? "stand" : "at"),
        Requires = DataFile.Strings(d, "requires"), Options = DataFile.Objects(d, "options").Select(NodeOption.From).ToList(),
    };
}

public sealed class RoomDef
{
    public string Id = "", Name = "", Air = "good", Floor = "", Light = "";
    public string[] Rows = System.Array.Empty<string>(), Floors = System.Array.Empty<string>(), Walls = System.Array.Empty<string>();
    public Dictionary<char, string> Props = new(), Cover = new();
    public Vector2I Entry, Exit;
    public List<NodeDef> Nodes = new();
    public bool Foul => Air != "good";
    public Color Tint => Light == "" ? Colors.White : new Color(Light);
    public DeckGrid Grid() => new(Name, Rows);

    public static RoomDef From(Dict d)
    {
        var r = new RoomDef
        {
            Id = Sv.S(d, "id"), Name = Sv.S(d, "name"), Air = Sv.S(d, "air", "good"), Light = Sv.S(d, "light"), Rows = DataFile.Strings(d, "rows"), Floors = DataFile.Strings(d, "floors"), Walls = DataFile.Strings(d, "walls"),
            Entry = AwayData.Cell(d, "entry"), Exit = AwayData.Cell(d, d.ContainsKey("exit") ? "exit" : "entry"), Nodes = DataFile.Objects(d, "nodes").Select(NodeDef.From).ToList(),
        };
        foreach (var (k, v) in Sv.D(d, "props")) r.Props[k.AsString()[0]] = v.AsString();
        foreach (var (k, v) in Sv.D(d, "cover")) r.Cover[k.AsString()[0]] = v.AsString();
        return r;
    }
}

/// <summary>Something that can be searched or stripped while a fight is going on.</summary>
public sealed record Cache(Vector2I At, string Kind, string Name, string[] Loot, string Text);

public sealed class FightDef
{
    public string Id = "", Room = "", Title = "", Intro = "", Goal = "clear", Scouted = "";
    public int Rounds;
    public List<(string kind, Vector2I at)> Foes = new();
    public List<Vector2I> Ours = new(), Exits = new();
    public List<Cache> Caches = new();
    public Dictionary<string, (string text, Dict effects)> Ends = new();
    public static FightDef From(Dict d)
    {
        var f = new FightDef { Id = Sv.S(d, "id"), Room = Sv.S(d, "room"), Title = Sv.S(d, "title"), Intro = Sv.S(d, "intro"), Goal = Sv.S(d, "goal", "clear"), Rounds = Sv.I(d, "rounds"), Scouted = Sv.S(d, "scouted") };
        foreach (var x in DataFile.Objects(d, "foes")) f.Foes.Add((Sv.S(x, "kind"), AwayData.Cell(x, "at")));
        f.Ours = AwayData.Cells(d, "ours"); f.Exits = AwayData.Cells(d, "exits");
        foreach (var x in DataFile.Objects(d, "caches")) f.Caches.Add(new Cache(AwayData.Cell(x, "at"), Sv.S(x, "kind", "search"), Sv.S(x, "name"), DataFile.Strings(x, "loot"), Sv.S(x, "text")));
        foreach (string end in new[] { "won", "held", "driven" }) f.Ends[end] = (Sv.S(Sv.D(d, end), "text"), Sv.D(Sv.D(d, end), "effects"));
        return f;
    }
}

/// <summary>A place off the hull: rooms in the order they are walked, the fights that can break out there, and what a party brings back when nobody watches them do it.</summary>
public sealed class SiteDef
{
    public string Id = "", Name = "", File = "", Kind = "", Brief = "", AutoText = "";
    public List<RoomDef> Rooms = new();
    public List<FightDef> Fights = new();
    public Dict Auto = new();
    /// <summary>"card:option" of one of the story's own cards -> the fight that follows it.</summary>
    public Dictionary<string, string> After = new();
    public IEnumerable<NodeDef> Nodes => Rooms.SelectMany(r => r.Nodes);
    /// <summary>The story's own cards are met here, in the room: the Commander has to be one of the party.</summary>
    public bool Story => Nodes.Any(n => n.Card != "");
    public RoomDef Room(string id) => Rooms.FirstOrDefault(r => r.Id == id);
    public FightDef Fight(string id) => Fights.FirstOrDefault(f => f.Id == id);
    public RoomDef RoomOf(string card) => Rooms.FirstOrDefault(r => r.Nodes.Any(n => n.Card == card));

    public static SiteDef From(string file, Dict d)
    {
        var s = new SiteDef
        {
            Id = Sv.S(d, "id"), Name = Sv.S(d, "name"), File = file, Kind = Sv.S(d, "kind"), Brief = Sv.S(d, "brief"), AutoText = Sv.S(d, "auto_text"), Auto = Sv.D(d, "auto"),
            Rooms = DataFile.Objects(d, "rooms").Select(RoomDef.From).ToList(), Fights = DataFile.Objects(d, "fights").Select(FightDef.From).ToList(),
        };
        foreach (var (k, v) in Sv.D(d, "after")) s.After[k.AsString()] = v.AsString();
        return s;
    }
}

/// <summary>Everything written for going off the hull, loaded once from res://data/away/. kit.json is the gear and the rules; every other file is one site.</summary>
public static class AwayData
{
    public const string Dir = "res://data/away/";
    public static readonly List<string> Errors = new();
    static Dict _kit;
    static List<SiteDef> _sites;
    static List<CoverTier> _cover; static List<SuitDef> _suits; static List<TankDef> _tanks; static List<WeaponDef> _guns, _melee; static List<RobotDef> _robots; static List<FoeDef> _foes;

    public static Dict Kit => _kit ??= DataFile.Read(Dir + "kit.json", Errors);
    public static List<SiteDef> Sites => _sites ??= DataFile.Files(Dir, Errors).Where(f => !f.file.EndsWith("/kit.json")).Select(f => SiteDef.From(f.file, f.root)).ToList();
    public static SiteDef Site(string id) => Sites.FirstOrDefault(s => s.Id == id);
    /// <summary>The site in whose rooms this card of the story is met, if any.</summary>
    public static SiteDef SiteOfCard(string card) => string.IsNullOrEmpty(card) ? null : Sites.FirstOrDefault(s => s.Nodes.Any(n => n.Card == card));

    public static float Rule(string key) => Sv.F(Sv.D(Kit, "rules"), key);
    public static string Line(string key) => Sv.S(Sv.D(Kit, "lines"), key);
    public static string Line(string key, string who, string more = "", string value = "") => Line(key).Replace("{who}", who).Replace("{" + more + "}", value);

    public static List<CoverTier> Cover => _cover ??= DataFile.Objects(Kit, "cover").Select(d => new CoverTier(Sv.S(d, "id"), Sv.S(d, "name"), Sv.I(d, "mitigation"), Sv.S(d, "text"))).ToList();
    public static CoverTier Tier(string id) => Cover.FirstOrDefault(c => c.Id == id) ?? Cover[0];
    public static List<SuitDef> Suits => _suits ??= DataFile.Objects(Kit, "suits").Select(d => new SuitDef(Sv.S(d, "id"), Sv.S(d, "name"), Sv.S(d, "look"), Sv.I(d, "seal"), Sv.I(d, "armour"), Sv.I(d, "move"), Sv.I(d, "breach"), Sv.I(d, "patches"), Sv.S(d, "text"))).ToList();
    public static List<TankDef> Tanks => _tanks ??= DataFile.Objects(Kit, "tanks").Select(d => new TankDef(Sv.S(d, "id"), Sv.S(d, "name"), Sv.I(d, "o2"), Sv.I(d, "move"), Sv.S(d, "text"))).ToList();
    public static List<WeaponDef> Guns => _guns ??= DataFile.Objects(Kit, "weapons").Select(d => WeaponDef.From(d)).ToList();
    public static List<WeaponDef> Melee => _melee ??= DataFile.Objects(Kit, "melee").Select(d => WeaponDef.From(d, "melee")).ToList();
    public static List<RobotDef> Robots => _robots ??= DataFile.Objects(Kit, "robots").Select(d => new RobotDef(Sv.S(d, "id"), Sv.S(d, "name"), Sv.S(d, "given"), Sv.S(d, "look"), Sv.I(d, "hp"), Sv.I(d, "armour"), Sv.I(d, "move"), Sv.I(d, "carry"),
        Sv.F(d, "battery"), Sv.S(d, "role"), Hit("ARM", d, 85), Sv.I(d, "salvage"), DataFile.Strings(d, "requires"), Sv.S(d, "text"))).ToList();
    public static List<FoeDef> Foes => _foes ??= DataFile.Objects(Kit, "foes").Select(d => new FoeDef(Sv.S(d, "id"), Sv.S(d, "name"), Sv.S(d, "look"), Sv.I(d, "hp"), Sv.I(d, "armour"), Sv.I(d, "move"),
        Sv.I(d, "range") > 0 ? WeaponDef.From(d, "gun") with { Id = "gun", Name = "GUN" } : null, Hit("HANDS", d, 75), Sv.S(d, "mind"), Sv.F(d, "nerve"))).ToList();

    public static SuitDef Suit(string id) => Suits.FirstOrDefault(s => s.Id == id) ?? Suits[0];
    public static TankDef Tank(string id) => Tanks.FirstOrDefault(s => s.Id == id) ?? Tanks[0];
    public static WeaponDef Gun(string id) => Guns.FirstOrDefault(s => s.Id == id);
    public static WeaponDef Hand(string id) => Melee.FirstOrDefault(s => s.Id == id) ?? Melee[0];
    public static RobotDef Robot(string id) => Robots.FirstOrDefault(s => s.Id == id);
    public static FoeDef Foe(string id) => Foes.FirstOrDefault(s => s.Id == id);
    /// <summary>What somebody of that trade takes when nobody says otherwise: suit, bottles, gun, hand.</summary>
    public static string[] Default(string who) => DataFile.Strings(Sv.D(Kit, "defaults"), Sv.D(Kit, "defaults").ContainsKey(who) ? who : "");
    public static string[] Order => DataFile.Strings(Kit, "order");

    /// <summary>What a machine or a stranger hits with at arm's length, when it has anything.</summary>
    static WeaponDef Hit(string name, Dict d, int aim)
    {
        if (!d.ContainsKey("melee")) return null;
        var m = d["melee"].AsGodotArray();
        return m[1].AsInt32() <= 0 ? null : new WeaponDef("hit", name, "melee", aim, m[0].AsInt32(), m[1].AsInt32(), 1, 1, 0, 0f, 0f, "", 0f, "", 0, 0, "");
    }

    public static Vector2I Cell(Dict d, string key)
    {
        if (!d.ContainsKey(key)) return new Vector2I(-1, -1);
        var a = d[key].AsGodotArray();
        return new Vector2I(a[0].AsInt32(), a[1].AsInt32());
    }
    public static List<Vector2I> Cells(Dict d, string key) => !d.ContainsKey(key) ? new() : d[key].AsGodotArray().Select(v => v.AsGodotArray()).Select(a => new Vector2I(a[0].AsInt32(), a[1].AsInt32())).ToList();

    /// <summary>For the checks that spoil the data on purpose.</summary>
    public static void Forget() { _kit = null; _sites = null; _cover = null; _suits = null; _tanks = null; _guns = _melee = null; _robots = null; _foes = null; Errors.Clear(); }
}
