using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Away;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>The part of the proof-read that covers going off the hull on foot (v0.34): the gear, every site in res://data/away/, and the cards that send a party there.
/// A room has to be a room, every stop has to leave something harmless to press, every fight has a way past it with no gun, and no machine is called by a name in the writing.</summary>
public static partial class DataCheck
{
    static readonly string[] AwayLines =
    {
        "kit_title", "kit_text", "kit_story", "kit_wire", "low_air", "no_air", "choking", "breach", "patched", "toxic", "down", "robot_down", "robot_lost", "spool", "carried", "stays", "back",
        "nothing", "full", "air_text", "turn_back", "turn_back_hint", "auto", "needs_robot", "needs_person", "needs_tool",
    };
    static readonly string[] NodeKinds = { "look", "search", "door", "valve", "terminal", "sample", "body", "ambush", "card", "forced" };
    static List<(string file, Dict root)> _awayRoots;

    /// <summary>Flags the sites set count like any other card's, so that a card may ask for them.</summary>
    static void AwayFlags()
    {
        AwayData.Forget();
        _awayRoots = DataFile.Files(AwayData.Dir, _bad).ToList();
        Flags.Add(Expeditions.OpenFlag);
        foreach (var site in AwayData.Sites) { Flags.Add("away_been_" + site.Id); Flags.Add(RobotMemory.SpoolFlag(site.Id)); }
        foreach (var r in AwayData.Robots) { Flags.Add(RobotMemory.NamedFlag(r.Id)); Flags.Add(RobotMemory.LostFlag(r.Id)); Flags.Add(RobotMemory.MateFlag(r.Id)); }
        foreach (var (_, root) in _awayRoots)
            Walk(root, (key, v) => { if (key == "effects" && v.VariantType == Variant.Type.Dictionary) Flags.UnionWith(Sv.Strings(v.AsGodotDictionary(), "flags")); });
    }

    static void Away(HashSet<string> sendable)
    {
        _bad.AddRange(AwayData.Errors.Select(e => "away: " + e));
        const string kit = "res://data/away/kit.json";
        foreach (string l in AwayLines.Where(l => AwayData.Line(l) == "")) Bad(kit, $"the line \"{l}\" is missing");
        foreach (string tier in new[] { "exposed", "light", "heavy", "flanked" }) if (AwayData.Cover.All(c => c.Id != tier)) Bad(kit, $"cover: no tier '{tier}'");
        if (AwayData.Tier("light").Mitigation <= 0 || AwayData.Tier("heavy").Mitigation <= AwayData.Tier("light").Mitigation) Bad(kit, "cover: heavy has to stop more than light, and light more than nothing");
        if (AwayData.Tier("exposed").Mitigation != 0 || AwayData.Tier("flanked").Mitigation >= 0) Bad(kit, "cover: in the open is 0, and flanked makes it worse");
        if (AwayData.Suits.Count < 2 || AwayData.Tanks.Count < 2) Bad(kit, "two suits and two sizes of bottle at least");
        foreach (string kind in new[] { "sidearm", "rifle", "breacher", "torch" }) if (AwayData.Gun(kind) == null) Bad(kit, $"weapons: no '{kind}'");
        if (AwayData.Melee.Count < 2) Bad(kit, "two things to hit with at least");
        foreach (var w in AwayData.Guns.Concat(AwayData.Melee)) if (w.Min <= 0 || w.Max < w.Min || w.Aim is < 5 or > 95) Bad(kit, $"{w.Id}: aim 5 to 95, and damage that goes up");
        foreach (string role in new[] { "recon", "salvage" }) if (AwayData.Robots.All(r => r.Role != role)) Bad(kit, $"robots: nothing for '{role}'");
        foreach (var r in AwayData.Robots) foreach (string c in r.Requires) if (Conditions.Problem(c, Flags) is { } why) Bad(kit, $"{r.Id} requires \"{c}\": {why}");
        foreach (string who in Crew.Append("")) if (AwayData.Default(who) is not { Length: 4 } d || AwayData.Suits.All(s => s.Id != d[0]) || AwayData.Tanks.All(t => t.Id != d[1])) { Bad(kit, $"defaults: '{who}' needs suit, bottles, gun, hand"); break; }
        Unique("away sites", AwayData.Sites.Select(s => s.Id));

        // ---- everything the main pass does for a story file: effects, requires, tokens ----
        foreach (var (file, root) in _awayRoots)
            Walk(root, (key, v) =>
            {
                if (key is "effects" or "auto" && v.VariantType == Variant.Type.Dictionary) Effect(file, v.AsGodotDictionary(), sendable);
                else if (key == "requires" && v.VariantType == Variant.Type.Array) foreach (var c in v.AsGodotArray().Select(c => c.AsString()).Where(c => !c.StartsWith("mark:"))) if (Conditions.Problem(c, Flags) is { } why) Bad(file, $"requires \"{c}\": {why}");
                if (v.VariantType != Variant.Type.String) return;
                foreach (string c in Inline.Asked(v.AsString())) if (Conditions.Problem(c, Flags) is { } why) Bad(file, $"{{if {c}}}: {why}");
                foreach (System.Text.RegularExpressions.Match m in Token.Matches(Inline.Open(v.AsString())))
                    if (m.Groups[1].Value is not ("who" or "o2" or "what" or "used" or "loot") && !TankSim.Tokens.Contains(m.Groups[1].Value)) Bad(file, $"unknown token {m.Value} in \"{key}\"");
            });

        foreach (var site in AwayData.Sites) Site(site, sendable);

        // ---- the cards that send a party: the trip is a trip, and the place is there ----
        foreach (string list in new[] { "encounters", "halt_events", "events", "orders" })
            foreach (var (file, e) in Lists[list])
                foreach (var o in DataFile.Objects(e, "options").Where(o => o.ContainsKey("away")))
                {
                    if (AwayData.Site(Sv.S(o, "away")) is not { } site) { Bad(file, $"{Sv.S(e, "id")}: no place '{Sv.S(o, "away")}' in data/away/"); continue; }
                    if (site.Story) Bad(file, $"{Sv.S(e, "id")}: '{site.Id}' is walked by its own cards and cannot be sent to");
                    if (!Sv.B(o, "outside")) Bad(file, $"{Sv.S(e, "id")}: an option that sends a party needs \"outside\": true (lock 35)");
                }

        // ---- the robot memory boundary: a machine's given name is printed by the code, when a flag allows it, and written nowhere ----
        var given = AwayData.Robots.Where(r => r.Role != "heavy" && r.Given != "").Select(r => r.Given).ToList();
        void Names(string file, Dict root) => Walk(root, (key, v) =>
        {
            if (v.VariantType != Variant.Type.String || key is "given") return;
            foreach (string name in given.Where(n => System.Text.RegularExpressions.Regex.IsMatch(v.AsString(), $@"\b{n}\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase))) Bad(file, $"\"{key}\" calls a machine {name}: write {{crawler}} or {{hauler}}, which know whether it has a name");
        });
        foreach (var k in AllKinds.Select(k => k.Dir).Distinct()) foreach (var (file, root) in DataFile.Files(k, new List<string>())) Names(file, root);
        foreach (var (file, root) in _awayRoots) Names(file, root);
        foreach (var (file, e) in Lists["events"].Concat(Lists["orders"]))
            foreach (string f in Flags.Where(f => f.StartsWith("robot_shipmate_")).Where(f => DataFile.Objects(e, "options").Any(o => Sv.Strings(Sv.D(o, "effects"), "flags").Contains(f))))
                if (!DataFile.Strings(e, "requires").Contains(RobotMemory.NamedFlag(f["robot_shipmate_".Length..]))) Bad(file, $"{Sv.S(e, "id")}: nothing can be a shipmate that has not been given a name first");
    }

    static void Site(SiteDef site, HashSet<string> sendable)
    {
        string file = site.File;
        if (site.Name == "" || site.Brief == "" || site.Rooms.Count == 0) Bad(file, "a site needs a name, a brief and a room");
        if (!site.Story && (site.AutoText.Length < 40 || site.Auto.Count == 0)) Bad(file, "a place a party can be sent to needs \"auto\" and \"auto_text\", for when nobody watches");
        Unique($"{site.Id} rooms", site.Rooms.Select(r => r.Id));
        Unique($"{site.Id} stops", site.Nodes.Select(n => n.Id));
        foreach (var room in site.Rooms)
        {
            bool Floor(Vector2I c) => AwayGrid.Floor(room, c);
            if (room.Rows.Length < 4 || room.Rows.Any(r => r.Length != room.Rows[0].Length)) { Bad(file, $"{room.Id}: every row the same length, four rows at least"); continue; }
            if (!Floor(room.Entry) || !Floor(room.Exit)) Bad(file, $"{room.Id}: the way in and the way on have to be floor");
            if (room.Floors.Length == 0 || room.Walls.Length == 0) Bad(file, $"{room.Id}: no floor or wall tiles");
            foreach (string art in room.Floors.Concat(room.Walls).Concat(room.Props.Values).Where(a => a != "" && !FileAccess.FileExists($"res://assets/art/{a}.png"))) Bad(file, $"{room.Id}: no picture '{art}'");
            foreach (var (ch, tier) in room.Cover) if (AwayData.Cover.All(c => c.Id != tier) || !room.Props.ContainsKey(ch)) Bad(file, $"{room.Id}: cover '{ch}' is no prop, or '{tier}' no tier");
            foreach (char ch in string.Concat(room.Rows).Distinct().Where(c => c != '#' && c != '.' && !room.Props.ContainsKey(c))) Bad(file, $"{room.Id}: '{ch}' on the plan is nothing");
            if (room.Air is not ("good" or "bad" or "toxic")) Bad(file, $"{room.Id}: air is good, bad or toxic");
            foreach (var n in room.Nodes)
            {
                string id = $"{room.Id}/{n.Id}";
                if (!NodeKinds.Contains(n.Kind)) Bad(file, $"{id}: no kind '{n.Kind}'");
                if (!Floor(n.Stand) || AwayGrid.Path(room, room.Entry, n.Stand).Count == 0 && n.Stand != room.Entry) Bad(file, $"{id}: nobody can stand there");
                if (n.Kind == "card") { if (!sendable.Contains(n.Card)) Bad(file, $"{id}: no card '{n.Card}'"); continue; }
                if (n.Title == "" || !n.Auto && n.Text.Length < 30 || n.Options.Count < (n.Kind == "look" ? 1 : 2)) Bad(file, $"{id}: a title, a text and two things to choose at least");
                if (n.Options.Count == 0) continue;
                var last = n.Options[^1];
                if (last.Needs != "" || last.Requires.Length > 0 || last.Fight != "" || last.Hazard || last.Seal > 0 || last.Sacrifice || last.Loot.Length > 0) Bad(file, $"{id}: the last option is the harmless one: no need, no price, no fight");
                foreach (var o in n.Options)
                {
                    if (o.Label == "" || o.Text == "" && o.Fight == "") Bad(file, $"{id}: an option without words");
                    foreach (string item in o.Loot.Where(i => !Items.All.ContainsKey(i))) Bad(file, $"{id}: no item '{item}'");
                    if (o.Fight != "" && site.Fight(o.Fight) == null) Bad(file, $"{id}: no fight '{o.Fight}'");
                    if (o.Goto != "" && site.Room(o.Goto) == null) Bad(file, $"{id}: no room '{o.Goto}'");
                    if (o.Needs != "" && !o.Needs.StartsWith("mark:") && !o.Needs.StartsWith("door:") && o.Needs is not ("person" or "robot" or "recon" or "salvage" or "heavy" or "gun" or "patch") && AwayData.Gun(o.Needs) == null && AwayData.Melee.All(m => m.Id != o.Needs)) Bad(file, $"{id}: nothing is called '{o.Needs}'");
                    if (o.Spool != "" && o.Needs is not ("recon" or "robot" or "salvage")) Bad(file, $"{id}: only a machine has a spool");
                    if (o.Sacrifice && o.Needs is not ("recon" or "robot" or "salvage")) Bad(file, $"{id}: only a machine of ours is spent, never a person and never a unit");
                }
                // lock 46 holds on foot too: whoever may fight here may also not
                if (n.Options.Any(o => o.Fight != "") && !n.Options.Any(o => o.Fight == "" && !o.Leave && o.Needs is "" or "person" && o.Requires.Length == 0)) Bad(file, $"{id}: a fight needs a way past it that asks for no gun, no machine and no stores");
            }
        }
        foreach (var f in site.Fights)
        {
            if (site.Room(f.Room) is not { } room) { Bad(file, $"fight {f.Id}: no room '{f.Room}'"); continue; }
            if (f.Goal is not ("clear" or "hold") || f.Goal == "hold" && f.Rounds < 2) Bad(file, $"fight {f.Id}: clear the room, or hold it for two rounds or more");
            if (f.Foes.Count == 0 || f.Foes.Any(x => AwayData.Foe(x.kind) == null)) Bad(file, $"fight {f.Id}: somebody to fight, of a kind that exists");
            if (f.Ours.Count < (int)AwayData.Rule("party") + (int)AwayData.Rule("robots")) Bad(file, $"fight {f.Id}: a place to stand for everybody who can come");
            var cells = f.Foes.Select(x => x.at).Concat(f.Ours).ToList();
            if (cells.Any(c => !AwayGrid.Floor(room, c)) || cells.Distinct().Count() != cells.Count) Bad(file, $"fight {f.Id}: everybody starts on a floor cell of their own");
            foreach (var c in f.Caches) { if (c.Loot.Any(i => !Items.All.ContainsKey(i)) || c.Name == "") Bad(file, $"fight {f.Id}: a cache with no name, or an item that is none"); if (AwayGrid.Spots(room, c.At, 1).Count == 0) Bad(file, $"fight {f.Id}: nobody can reach '{c.Name}'"); }
            foreach (string end in new[] { "won", "held", "driven" }) if (f.Ends[end].text.Length < 20) Bad(file, $"fight {f.Id}: nothing written for '{end}'");
            if (!site.Nodes.Any(n => n.Options.Any(o => o.Fight == f.Id))) Bad(file, $"fight {f.Id}: nothing leads to it");
        }
        foreach (var (key, then) in site.After)
        {
            string[] at = key.Split(':');
            if (at.Length != 2 || !sendable.Contains(at[0]) || !int.TryParse(at[1], out _)) Bad(file, $"after \"{key}\": a card and the number of one of its options");
            if (site.Fight(then) == null && site.Nodes.All(n => n.Id != then || n.Kind != "forced")) Bad(file, $"after \"{key}\": '{then}' is neither a fight nor a forced stop here");
        }
    }
}
