using System.Collections.Generic;
using System.Linq;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>Every number the guns use, read from res://data/balance/gunnery.json, so that tuning never means touching code.
/// `Reload` reads the file again while the game runs (the RELOAD NUMBERS key in the gunnery log).</summary>
public static class GunTable
{
    public const string Dir = "res://data/balance/";
    /// <summary>In the order the gunnery log lists them, with the numbers each one must have.</summary>
    public static readonly (string id, string[] need)[] Weapons =
    {
        ("cannon", new[] { "aim_blind", "aim_radar", "aim_marked", "bonus_scope_and_breech", "bonus_wartable", "bonus_magazine", "bonus_drilled", "bonus_annex", "bonus_stationary", "chance_cap", "shells", "noise", "miss_draws_in" }),
        ("cannon2", new[] { "same_as" }),
        ("salvo", new[] { "chance_cap", "shells", "noise", "miss_draws_in" }),
        ("mortar", new[] { "aim_blind", "aim_radar", "aim_marked", "shells", "noise", "range_min", "miss_drives_off" }),
        ("mines", new[] { "ammo", "noise", "range_min", "range_max", "drives_off" }),
        ("bolters", new[] { "chance", "ammo", "noise", "watch_noise", "range_max", "watch_drives_off", "miss_leaves_at" }),
        ("mgbelly", new[] { "chance", "ammo", "noise", "miss_leaves_at" }),
        ("torpedo", new[] { "chance", "shells", "noise", "hull_cost", "range_sure", "miss_leaves_at" }),
    };
    public static readonly List<string> Errors = new();
    static Dict _root;
    static Dictionary<string, Dict> _guns;

    static Dict Root => _root ??= DataFile.Files(Dir, Errors).Select(f => f.root).FirstOrDefault(r => r.ContainsKey("weapons")) ?? new Dict();
    static Dictionary<string, Dict> Guns => _guns ??= DataFile.Objects(Root, "weapons").GroupBy(w => Sv.S(w, "id")).ToDictionary(g => g.Key, g => g.First());

    public static string Name(string id) => Guns.TryGetValue(id, out var g) ? Sv.S(g, "name", id) : id;
    public static bool Has(string id, string key) => Guns.TryGetValue(id, out var g) && g.ContainsKey(key);
    /// <summary>One number of one weapon (0 if it has none). A weapon may borrow another's: "same_as".</summary>
    public static float N(string id, string key) => !Guns.TryGetValue(id, out var g) ? 0f : g.ContainsKey(key) ? Sv.F(g, key) : g.ContainsKey("same_as") ? N(Sv.S(g, "same_as"), key) : 0f;
    public static float Hull(string key) => Sv.F(Sv.D(Root, "hull"), key);
    /// <summary>A shot fired from an ambush card, by whoever reaches the gun first.</summary>
    public static float Ambush(string key) => Sv.F(Sv.D(Root, "ambush"), key);
    static Dict Class(string kind) => DataFile.Objects(Root, "classes").FirstOrDefault(c => Sv.S(c, "kind") == kind) ?? new Dict();
    /// <summary>What makes one kind of contact different: how easy it is to hit, how hard it hits, and a line for the card.</summary>
    public static float ClassHit(string kind) => Sv.F(Class(kind), "hit");
    public static float ClassDamage(string kind) => Sv.F(Class(kind), "damage", 1f);
    public static string ClassNote(string kind) => Sv.S(Class(kind), "note");
    public static IEnumerable<string> Classes => DataFile.Objects(Root, "classes").Select(c => Sv.S(c, "kind"));
    public static float Stores(string key) => Sv.F(Sv.D(Root, "stores"), key);

    /// <summary>Read the file again. A file that does not pass is refused and the old numbers stay; the problem comes back as text.</summary>
    public static string Reload()
    {
        var (root, guns) = (_root, _guns);
        Errors.Clear();
        _root = null; _guns = null;
        var bad = Check();
        if (bad.Count == 0) return "";
        (_root, _guns) = (root, guns);
        return bad[0];
    }

    /// <summary>What is wrong with the numbers, one line each.</summary>
    public static List<string> Check()
    {
        var bad = new List<string>();
        foreach (var (id, need) in Weapons)
        {
            if (!Guns.TryGetValue(id, out var g)) { bad.Add($"gunnery: no weapon called '{id}'"); continue; }
            foreach (string key in need.Where(k => !g.ContainsKey(k))) bad.Add($"gunnery: {id} needs \"{key}\"");
            foreach (var (k, v) in g)
            {
                string key = k.AsString();
                if (key is "id" or "name" or "same_as") continue;
                if (!need.Contains(key)) bad.Add($"gunnery: {id} has an unknown number \"{key}\"");
                else if (v.VariantType is not (Godot.Variant.Type.Float or Godot.Variant.Type.Int)) bad.Add($"gunnery: {id}.{key} must be a number");
                else if (v.AsSingle() < 0f || (key.StartsWith("chance") || key.StartsWith("bonus") || key.StartsWith("aim_")) && v.AsSingle() > 1f) bad.Add($"gunnery: {id}.{key} is out of range (chances run from 0 to 1)");
            }
            if (Sv.S(g, "same_as") is { Length: > 0 } other && (other == id || !Guns.ContainsKey(other))) bad.Add($"gunnery: {id} borrows from '{other}', which is not another weapon");
        }
        foreach (string key in new[] { "impact_damage", "impact_damage_defended" }) if (Hull(key) <= 0f) bad.Add($"gunnery: hull.{key} must be above 0");
        foreach (string key in new[] { "ammo_per_packed_shell", "ammo_deep", "packed_when_deep", "filter_days" }) if (Stores(key) < 1f) bad.Add($"gunnery: stores.{key} must be 1 or more");
        foreach (string key in new[] { "mines_chance", "scramble_penalty" }) if (Ambush(key) is <= 0f or > 1f) bad.Add($"gunnery: ambush.{key} must be between 0 and 1");
        foreach (string id in new[] { "cannon", "mortar" })
            if (!(N(id, "aim_blind") < N(id, "aim_radar") && N(id, "aim_radar") < N(id, "aim_marked"))) bad.Add($"gunnery: {id} must shoot worst blind, better on one instrument and best on both (aim_blind < aim_radar < aim_marked)");
        foreach (var c in DataFile.Objects(Root, "classes"))
            if (Sv.S(c, "kind") == "" || Sv.S(c, "note") == "" || Sv.F(c, "damage", 1f) is < 0.25f or > 3f || System.Math.Abs(Sv.F(c, "hit")) > 0.5f) bad.Add($"gunnery: class '{Sv.S(c, "kind")}' needs kind, note, hit (-0.5 to 0.5) and damage (0.25 to 3)");
        bad.AddRange(Errors);
        return bad;
    }
}
