using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Godot;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>Reads every file under res://data/ the way a proof-reader would: valid JSON, no nulls, no missing or misspelt keys, unique ids,
/// every scheduled id exists, every flag that is tested is set somewhere, every {token} is known. Run by the smoke tests
/// (`-- --smoke`); `DataCheck.Run()` returns one line per problem, so an empty list means the writing is sound.</summary>
public static partial class DataCheck
{
    sealed record Kind(string Dir, string List, string[] Need, string[] May);

    static readonly string[] When = { "requires", "day_from", "day_to", "weight", "effects" };
    static readonly Kind[] Kinds =
    {
        new(StoryData.AegisDir, "orders", new[] { "id", "category", "title", "text", "obey", "defy", "defer" }, new[] { "fixed_day", "follow_up", "repeat", "waits" }),
        new(StoryData.AegisDir, "events", new[] { "id", "when", "title", "text" }, new[] { "ambient", "repeat", "options", "voices", "waits", "picture", "drawer" }),
        new(StoryData.AegisDir, "steward_acts", new[] { "id", "stage", "text", "effects" }, Array.Empty<string>()),
        new(StoryData.StoryDir, "endings", new[] { "id", "title", "requires", "text", "claim", "note", "epilogue" }, new[] { "final" }),
        new(Periscope.Dir, "sightings", new[] { "id", "shape", "title", "text", "claim", "note" }, new[] { "contact", "ghost", "alone", "grounds", "far" }),
        new(Periscope.Dir, "dread", new[] { "id", "file", "scale", "sunk" }, new[] { "grounds" }),
        new(Periscope.Dir, "targets", new[] { "id", "shape", "title", "text", "claim", "note" }, Array.Empty<string>()),
        new(HullHatch.Dir, "openings", new[] { "id", "priority", "title", "text", "claim", "note" }, new[] { "repeat", "options" }),
        new(HullHatch.Dir, "listen", new[] { "id", "text" }, Array.Empty<string>()),
        new(RadioData.Dir, "transmissions", new[] { "id", "source", "kind", "title", "text", "clue" }, new[] { "freq", "strength", "width", "claim", "stress", "compliance", "cast", "sound", "alone" }),
        new(StewardData.Dir, "zone_acts", new[] { "id", "zone", "stage", "text", "effects" }, Array.Empty<string>()),
        new(StewardData.Dir, "crosstalk", new[] { "id", "lines" }, Array.Empty<string>()),
        new(CrewVoices.Dir, "topics", new[] { "id", "tag", "replies" }, Array.Empty<string>()),
        new(CrewVoices.Dir, "subjects", new[] { "id", "for", "label", "hint", "variants" }, new[] { "group" }),
        new(Lore.Dir, "codex", new[] { "id", "title", "source", "text" }, new[] { "note" }),
        new(Lore.Dir, "doors", new[] { "id", "look", "tag", "name", "text", "inspect", "leave", "listen", "claim", "note" }, Array.Empty<string>()),
        new(Lore.Dir, "floorplan", new[] { "id", "deck", "filed", "filed_note", "label", "note", "reveal" }, new[] { "at", "doubt", "berths" }),
        new(Lore.Dir, "survivors", new[] { "id", "name", "circle", "who", "met", "aboard", "left", "lost", "says" }, Array.Empty<string>()),
        new(Lore.Dir, "rooms", new[] { "id", "label", "requires", "refuse", "reveal", "features" }, Array.Empty<string>()),
        new(Phase1.PrologueData.Dir, "beats", new[] { "id", "header", "focus", "cast", "lines" }, new[] { "asleep", "alarm", "sleepers", "portrait" }),
        new(CrewVoices.Dir, "moods", new[] { "id", "label", "calm" }, Array.Empty<string>()),
        new(CrewVoices.Dir, "causes", new[] { "id", "text" }, Array.Empty<string>()),
        new(CrewVoices.Dir, "requests", new[] { "id", "tag", "lines", "options" }, new[] { "repeat" }),
    };
    static readonly string[] OptionNeed = { "label", "hint", "text" }, OptionMay = { "requires", "effects", "next", "outside", "away" };
    static readonly string[] Categories = { "rationing", "moral", "war", "reactor", "loyalty", "steward", "hatch" };
    static string[] RadioKinds => Audio.RadioVoices.Kinds;
    /// <summary>Flags the code sets by itself (see data/README.md).</summary>
    static readonly string[] CodeFlags =
    {
        "hatch_opened", "stewards_discovered", "stewards_activated", "steward_reaction_due", "steward_link_cut", "stewards_remote_started",
        "door_open_1a", "door_open_1b", "door_open_1c", "door_open_2a", "door_open_2b", "door_open_3a", "door_open_3b", "door_open_3c", "door_open_3d",
        "listened_1a", "listened_1b", "listened_1c", "listened_2a", "listened_2b", "listened_3a", "listened_3b", "listened_3c", "listened_3d",
        "guide_care", "used_scope", "rescued_someone", "exiled_someone", "mercy_log", "mercy_dragged",
        "mercy_saved_hask", "mercy_saved_wick", "mercy_saved_renn", "mercy_saved_marrow", "mercy_saved_goat",
        "mercy_gone_hask", "mercy_gone_wick", "mercy_gone_renn", "mercy_gone_marrow", "mercy_gone_goat",
        "mercy_unseen_hask", "mercy_unseen_wick", "mercy_unseen_renn", "mercy_unseen_marrow", "mercy_unseen_goat",
        "mercy_ledger", "lift_running", "aegis_dark", "aegis_clean", "aegis_scarred", "aegis_torn",
    };
    /// <summary>Orders and events that the code sends by itself, so nothing in the data has to schedule them.</summary>
    static readonly string[] SentByCode = { "44-BREACH", "bay_discovery", "bay_inspect", "bulkhead_sealed", "hide_people", "hide_nest", "hide_hound", "vault_open", "mercy_after_all", "mercy_after_some", "mercy_after_none", "ledger_read", "uniform_issue", TankSim.UnitsBegin };
    static readonly Regex Token = new(@"\{([^{}]*)\}", RegexOptions.Compiled);

    static List<string> _bad;
    /// <summary>Tests only: spoil the data after it is read and before it is checked, to prove that the check notices. Null in the game.</summary>
    public static Action<List<(string file, Dict root)>> Tamper;
    static readonly Dictionary<string, List<(string file, Dict entry)>> Lists = new();
    static readonly HashSet<string> Flags = new(), Scheduled = new(), Crew = new(), Beliefs = new(), StationIds = new();

    public static List<string> Run()
    {
        _bad = new List<string>();
        Lists.Clear(); Flags.Clear(); Scheduled.Clear();
        var roster = CrewRoster.Crewmates().Append(CrewRoster.Commander()).ToList();
        Crew.UnionWith(roster.Select(c => c.Id)); Beliefs.UnionWith(roster.Select(c => c.Belief));
        StationIds.UnionWith(TankLayout.BuildStations().Select(s => s.Id));

        var roots = new List<(string file, Dict root)>();
        foreach (string dir in AllKinds.Select(k => k.Dir).Distinct()) roots.AddRange(DataFile.Files(dir, _bad));
        Tamper?.Invoke(roots);
        foreach (var k in AllKinds) Lists[k.List] = new();
        foreach (var (file, root) in roots)
        {
            Nulls(file, root, "");
            foreach (var k in AllKinds.Where(k => file.StartsWith(k.Dir) && root.ContainsKey(k.List)))
                foreach (var d in DataFile.Objects(root, k.List)) { Lists[k.List].Add((file, d)); Keys(file, k.List, d, k.Need, k.May.Concat(When)); }
        }

        foreach (var k in AllKinds.Where(k => k.List is not ("requests" or "opinions"))) Unique(k.List, Lists[k.List].Select(e => Sv.S(e.entry, "id")));
        var orders = Lists["orders"]; var events = Lists["events"];
        Unique("orders + events", orders.Concat(events).Select(e => Sv.S(e.entry, "id")));
        var sendable = orders.Concat(events).Select(e => Sv.S(e.entry, "id")).ToHashSet();

        // ---- every flag anything can set ----
        Flags.UnionWith(CodeFlags); Flags.UnionWith(LabFlags); AwayFlags();
        foreach (var (_, o) in orders)
            foreach (string verb in new[] { "obeyed_", "defied_", "deferred_" }) Flags.Add(verb + Sv.S(o, "id").ToLowerInvariant().Replace('-', '_'));
        Flags.UnionWith(Lists["transmissions"].Select(e => "heard_" + Sv.S(e.entry, "id")));
        Flags.UnionWith(Lists["sightings"].Select(e => "saw_" + Sv.S(e.entry, "id")));
        Flags.UnionWith(Lists["openings"].Select(e => "hatch_" + Sv.S(e.entry, "id")));
        Flags.UnionWith(Lists["endings"].Select(e => "end_" + Sv.S(e.entry, "id")));
        Flags.UnionWith(Lists["crosstalk"].Select(e => "talk_" + Sv.S(e.entry, "id")));
        Flags.UnionWith(HackLog.Reels.Select(HackLog.Flag));
        foreach (var (file, root) in roots)
        {
            foreach (var r in DataFile.Objects(root, "requests")) Flags.Add($"asked_{Sv.S(root, "id")}_{Sv.S(r, "id")}");
            Walk(root, (key, v) => { if (key is "effects" or "miss_effects" or "opening" && v.VariantType == Variant.Type.Dictionary) Flags.UnionWith(Sv.Strings(v.AsGodotDictionary(), "flags")); });
        }

        Scenes();
        // ---- every effects object, requires list and line of text ----
        foreach (var (file, root) in roots)
            Walk(root, (key, v) =>
            {
                if (key is "effects" or "miss_effects" or "opening" && v.VariantType == Variant.Type.Dictionary) Effect(file, v.AsGodotDictionary(), sendable);
                else if (key is "requires" or "needs" or "waits" or "reveal" or "doubt" && v.VariantType == Variant.Type.Array) foreach (var c in v.AsGodotArray()) if (Conditions.Problem(c.AsString(), Flags) is { } why) Bad(file, $"requires \"{c}\": {why}");
                if (key == "voices" && v.VariantType == Variant.Type.Array) // whoever speaks up on a card has to be somebody who can be aboard
                    foreach (string who in v.AsGodotArray().Where(x => x.VariantType == Variant.Type.Dictionary).Select(x => Sv.S(x.AsGodotDictionary(), "who")).Where(w => !Crew.Contains(w))) Bad(file, $"voices: no crewmate '{who}'");
                if (key == "picture" && !Core.Art.Exists(v.AsString())) Bad(file, $"no picture '{v}'");
                if (v.VariantType == Variant.Type.String)
                {
                    foreach (string c in Inline.Asked(v.AsString())) if (Conditions.Problem(c, Flags) is { } why) Bad(file, $"{{if {c}}}: {why}");
                    foreach (Match m in Token.Matches(Inline.Open(v.AsString())))
                        if (!TankSim.Tokens.Contains(m.Groups[1].Value)) Bad(file, $"unknown token {m.Value} in \"{key}\"");
                }
            });

        Orders(orders); Events(events, sendable); Stewards(); Units(roots); Outside(); Radio(); Voices(roots); Talk(roots); Titan(roots); Doors(roots, sendable); Lift(roots); Hel(roots); Floor(roots); Circles(roots); Lab(sendable); Dark(roots); Away(sendable); Moods(); Road(roots); Hints(roots); _bad.AddRange(GunTable.Check());
        return _bad;
    }

    // ---------- the parts ----------
    static void Orders(List<(string file, Dict entry)> orders)
    {
        if (orders.Count < 30) _bad.Add($"only {orders.Count} A.E.G.I.S. orders (30 needed)");
        foreach (string c in Categories.Where(c => orders.All(o => Sv.S(o.entry, "category") != c))) _bad.Add($"no order in category '{c}'");
        foreach (var (file, o) in orders)
        {
            string id = Sv.S(o, "id");
            if (!Categories.Contains(Sv.S(o, "category"))) Bad(file, $"{id}: unknown category '{Sv.S(o, "category")}'");
            foreach (string reply in new[] { "obey", "defy", "defer" })
                if (o.ContainsKey(reply)) Keys(file, $"{id}.{reply}", Sv.D(o, reply), new[] { "text", "effects" }, Array.Empty<string>());
            // an order must leave a mark whichever way it is answered
            foreach (string reply in new[] { "obey", "defy" })
            {
                var e = Sv.D(Sv.D(o, reply), "effects");
                if (!e.ContainsKey("compliance")) Bad(file, $"{id}.{reply}: must shift compliance");
            }
            if (Sv.B(o, "follow_up") && !Scheduled.Contains(id) && !SentByCode.Contains(id)) Bad(file, $"follow-up order {id} is never scheduled");
        }
    }

    static void Events(List<(string file, Dict entry)> events, HashSet<string> sendable)
    {
        foreach (var (file, e) in events)
        {
            string id = Sv.S(e, "id"), when = Sv.S(e, "when");
            var options = DataFile.Objects(e, "options");
            if (when is not ("morning" or "watch" or "broadcast" or "scene")) Bad(file, $"{id}: unknown \"when\" '{when}'");
            if (when == "morning" && options.Count > 0) Bad(file, $"{id}: a morning notice cannot have options");
            if (when != "morning" && options.Count < 2) Bad(file, $"{id}: a decision card needs at least 2 options");
            if (options.Count > 0 && options.All(o => o.ContainsKey("requires") || Sv.B(o, "outside"))) Bad(file, $"{id}: at least one option must always be available (soft-lock)");
            Options(file, id, options, sendable);
            bool sent = Scheduled.Contains(id) || SentByCode.Contains(id) || LabSent.Contains(id) || Sv.B(e, "ambient") || when == "broadcast";
            if (!sent) Bad(file, $"event {id} can never happen: nothing schedules it");
        }
        foreach (int day in new[] { 1, 5, 9 })
            if (!events.Any(e => Sv.S(e.entry, "when") == "broadcast" && Sv.I(e.entry, "day_from", 1) <= day && Sv.I(e.entry, "day_to", 9999) >= day))
                _bad.Add($"no abandoned-crew broadcast is written for day {day}");
    }

    static void Options(string file, string id, List<Dict> options, HashSet<string> sendable)
    {
        foreach (var o in options)
        {
            Keys(file, id + " option", o, OptionNeed, OptionMay);
            if (o.ContainsKey("next") && !sendable.Contains(Sv.S(o, "next"))) Bad(file, $"{id}: next '{Sv.S(o, "next")}' does not exist");
        }
    }

    static void Stewards()
    {
        foreach (var stage in new[] { StewardStage.Logging, StewardStage.Interfering, StewardStage.Lockdown })
        {
            var acts = Lists["steward_acts"].Where(a => string.Equals(Sv.S(a.entry, "stage"), stage.ToString(), StringComparison.OrdinalIgnoreCase)).ToList();
            if (acts.Count < 3) _bad.Add($"fewer than 3 steward_acts for stage {stage}");
            if (acts.All(a => a.entry.ContainsKey("requires"))) _bad.Add($"stage {stage} needs a steward_act with no \"requires\"");
        }
        foreach (var (file, a) in Lists["steward_acts"])
            if (!Enum.TryParse<StewardStage>(Sv.S(a, "stage"), true, out var s) || s < StewardStage.Logging) Bad(file, $"{Sv.S(a, "id")}: bad stage");
    }

    /// <summary>CANTOR and WARDEN each need a complete personality, and must not be the same one twice.</summary>
    static void Units(List<(string file, Dict root)> roots)
    {
        var units = roots.Where(r => r.root.ContainsKey("doctrine")).ToList();
        foreach (var s in CrewRoster.Stewards().Where(s => units.Count(u => Sv.S(u.root, "id") == s.Id) != 1)) _bad.Add($"data/stewards needs exactly one file for {s.Name}");
        foreach (var (file, d) in units)
        {
            Keys(file, "steward", d, new[] { "id", "name", "model", "doctrine", "origin", "refusal", "voice", "gauge_line", "readouts", "logs", "states", "zone_acts", "bio", "talk" }, new[] { "_readme" });
            foreach (string stage in StewardData.Stages)
                if (DataFile.Strings(Sv.D(d, "readouts"), stage).Length < (stage == "offline" ? 1 : 3)) Bad(file, $"readouts.{stage}: 3+ needed");
            foreach (string stage in StewardData.Stages.Skip(1))
                if (DataFile.Strings(Sv.D(d, "logs"), stage).Length < 3) Bad(file, $"logs.{stage}: 3+ needed");
            foreach (var zone in AutoDuty.WorkZones)
            foreach (string stage in StewardData.Stages.Skip(2))
                if (!DataFile.Objects(d, "zone_acts").Any(a => Sv.S(a, "zone") == zone.ToString() && Sv.S(a, "stage").ToLowerInvariant() == stage)) Bad(file, $"no zone_act for {zone} at {stage}");
        }
        string All(Dict d) => string.Join("|", StewardData.Stages.Skip(1).SelectMany(s => DataFile.Strings(Sv.D(d, "logs"), s).Concat(DataFile.Strings(Sv.D(d, "readouts"), s))));
        if (units.Count == 2 && All(units[0].root).Split('|').Intersect(All(units[1].root).Split('|')).Any()) _bad.Add("CANTOR and WARDEN share a line: they must never sound alike");
        foreach (var (file, t) in Lists["crosstalk"]) if (DataFile.Strings(t, "lines").Length < 2) Bad(file, $"{Sv.S(t, "id")}: a conversation needs 2+ lines");
    }

    static void Outside()
    {
        var sights = Lists["sightings"];
        foreach (var (file, s) in sights)
            if (!UI.ScopeArt.Shapes.ContainsKey(Sv.S(s, "shape"))) Bad(file, $"{Sv.S(s, "id")}: no periscope shape '{Sv.S(s, "shape")}'");
        foreach (var (file, s) in Lists["targets"])
            if (!UI.ScopeArt.Shapes.ContainsKey(Sv.S(s, "shape"))) Bad(file, $"{Sv.S(s, "id")}: no periscope shape '{Sv.S(s, "shape")}'");
        foreach (string kind in Threat.Kinds.Concat(GunTable.Classes)) if (Periscope.Targets.All(t => t.Id != kind)) _bad.Add($"nothing says what a {kind} looks like in the scope");
        foreach (string list in new[] { "sightings", "transmissions" }) if (Lists[list].Count(e => Sv.B(e.entry, "alone")) < 4) _bad.Add($"{list}: Mission 1 needs at least 4 marked alone");
        foreach (string kind in RouteData.Terrains.Select(t => t.Id).Append("graveyard")) if (!Phase2.Outside.Exists(kind)) _bad.Add($"scope: no picture and skyline for '{kind}'");
        foreach (var (file, s) in sights)
            foreach (string g in DataFile.Strings(s, "grounds")) if (!Phase2.Outside.Exists(g)) Bad(file, $"{Sv.S(s, "id")}: no country called '{g}'");
        foreach (var (file, d) in Lists["dread"])
        {
            if (!Core.Art.Exists("scope/" + Sv.S(d, "file"))) Bad(file, $"{Sv.S(d, "id")}: no picture '{Sv.S(d, "file")}'");
            if (UI.ScopeArt.Shapes.Values.Any(s => s.File == Sv.S(d, "file"))) Bad(file, $"{Sv.S(d, "id")}: that picture is something the radar knows");
            foreach (string g in DataFile.Strings(d, "grounds")) if (!Phase2.Outside.Exists(g)) Bad(file, $"{Sv.S(d, "id")}: no country called '{g}'");
        }
        foreach (var (g, kind) in UI.ScopeAir.Air) if (!Phase2.Outside.Exists(g) || !UI.ScopeAir.Kinds.Contains(kind)) _bad.Add($"scope: air '{kind}' in a country called '{g}'");
        foreach (string g in ScopeMood.Fog) if (!Phase2.Outside.Exists(g)) _bad.Add($"scope: fog in a country called '{g}'");
        foreach (string v in Phase2.Outside.All.Where(v => v != "graveyard")) if (ScopeMood.Shapes.Count(d => d.Belongs(v)) < 3) _bad.Add($"scope: bad air needs 3+ shapes that may stand in {v}");
        foreach (string v in Phase2.Outside.All)
            foreach (bool alone in new[] { true, false })
                if (Periscope.All.Count(s => s.Alone == alone && !s.Contact && !s.Ghost && s.Belongs(v)) < (Phase2.Outside.Deep(v) ? alone ? 0 : 6 : alone ? v == "tar_maw" ? 0 : 4 : 10)) _bad.Add($"scope: too few things may stand in {v} ({(alone ? "Mission 1" : "later")})");
        if (!sights.Any(s => Sv.B(s.entry, "contact"))) _bad.Add("no periscope sighting for the radar contact");
        if (!sights.Any(s => Sv.B(s.entry, "ghost"))) _bad.Add("no periscope sighting for a false radar return");
        if (sights.Count(s => !Sv.B(s.entry, "contact") && !Sv.B(s.entry, "ghost")) < 12) _bad.Add("fewer than 12 ordinary periscope sightings");
        var open = Lists["openings"];
        foreach (var (file, o) in open) Options(file, Sv.S(o, "id"), DataFile.Objects(o, "options"), new HashSet<string>());
        if (!open.Any(o => Sv.B(o.entry, "repeat") && !o.entry.ContainsKey("requires"))) _bad.Add("the hatch needs one repeatable opening with no \"requires\" (soft-lock)");
        if (!Lists["listen"].Any(l => !l.entry.ContainsKey("requires"))) _bad.Add("the hatch needs a listen line with no \"requires\"");
    }

    static void Radio()
    {
        var all = Lists["transmissions"];
        if (all.Count < 35) _bad.Add($"only {all.Count} radio transmissions (35 needed)");
        float lo = RadioData.SuitBand.Values.Min() - 0.6f, hi = RadioData.SuitBand.Values.Max() + 0.6f;
        foreach (var (file, t) in all)
        {
            string id = Sv.S(t, "id"), cast = Sv.S(t, "cast");
            float f = Sv.F(t, "freq");
            if (!RadioKinds.Contains(Sv.S(t, "kind"))) Bad(file, $"{id}: unknown kind '{Sv.S(t, "kind")}'");
            if (!Audio.RadioVoices.Names.Contains(Sv.S(t, "sound", Sv.S(t, "kind")))) Bad(file, $"{id}: nothing sounds like '{Sv.S(t, "sound")}'");
            if (cast is not ("" or "abandoned")) Bad(file, $"{id}: cast must be \"abandoned\"");
            if (cast == "" && f is < RadioSet.Min or > RadioSet.Max) Bad(file, $"{id}: freq must be 88.0 - 148.0");
            if (cast == "" && f > lo && f < hi) Bad(file, $"{id}: {f:0.0} MHz is inside the suit-radio band");
        }
        // two signals a dial's width apart must never be on the air together
        for (int i = 0; i < all.Count; i++)
        for (int j = i + 1; j < all.Count; j++)
        {
            Dict a = all[i].entry, b = all[j].entry;
            bool both = Sv.S(a, "cast") != "" && Sv.S(b, "cast") != "";
            if (Sv.B(a, "alone") != Sv.B(b, "alone")) continue; // the two bands are never on the air together
            if (!both && (Sv.S(a, "cast") != "" || Sv.S(b, "cast") != "" || Mathf.Abs(Sv.F(a, "freq") - Sv.F(b, "freq")) >= 1f)) continue;
            bool apart = Sv.I(a, "day_to", 9999) < Sv.I(b, "day_from", 1) || Sv.I(b, "day_to", 9999) < Sv.I(a, "day_from", 1);
            if (!apart && !Exclusive(DataFile.Strings(a, "requires"), DataFile.Strings(b, "requires")))
                Bad(all[j].file, $"'{Sv.S(a, "id")}' and '{Sv.S(b, "id")}' can be on the air on the same frequency at once");
        }
    }

    // ---------- one effects object ----------
    static void Effect(string file, Dict e, HashSet<string> sendable)
    {
        foreach (var (k, v) in e)
        {
            string key = k.AsString();
            if (Effects.Numbers.Contains(key)) { if (v.VariantType is not (Variant.Type.Float or Variant.Type.Int)) Bad(file, $"effect '{key}' must be a number"); }
            else if (Effects.Scopes.Contains(key)) Person(file, key, v);
            else if (!Effects.Other.Contains(key)) Bad(file, $"unknown effect '{key}'");
        }
        foreach (var (id, change) in Sv.D(e, "who")) { if (!Crew.Contains(id.AsString())) Bad(file, $"who: no crewmate '{id}'"); Person(file, "who", change); }
        foreach (var (creed, change) in Sv.D(e, "belief")) { if (!Beliefs.Contains(creed.AsString())) Bad(file, $"belief: nobody believes '{creed}'"); Person(file, "belief", change); }
        foreach (string f in Sv.Strings(e, "clear")) if (!Flags.Contains(f)) Bad(file, $"clear: flag '{f}' is never set");
        foreach (var s in DataFile.Objects(e, "schedule"))
        {
            string id = Sv.S(s, "id");
            Scheduled.Add(id);
            if (!sendable.Contains(id)) Bad(file, $"schedule: '{id}' does not exist");
            if (Sv.I(s, "days") < 1) Bad(file, $"schedule '{id}': days must be 1 or more");
        }
        foreach (string id in Sv.Strings(e, "cancel")) if (!sendable.Contains(id)) Bad(file, $"cancel: '{id}' does not exist");
        foreach (var (pair, _) in Sv.D(e, "friction"))
            if (pair.AsString().Split('|') is not { Length: 2 } two || two.Any(x => x != "speaker" && !Crew.Contains(x))) Bad(file, $"friction: bad pair '{pair}'");
        Detour(file, e, sendable); LabEffect(file, e);
        if (e.ContainsKey("finale") && !StoryData.Endings.Any(x => x.Final && x.Id == Sv.S(e, "finale"))) Bad(file, $"finale: no final ending '{Sv.S(e, "finale")}'");
        if (e.ContainsKey("shutdown") && !Shutdown.Steps.Contains(Sv.S(e, "shutdown"))) Bad(file, $"shutdown: unknown step '{Sv.S(e, "shutdown")}'");
        if (e.ContainsKey("stewards") && !Effects.StewardOrders.Contains(Sv.S(e, "stewards"))) Bad(file, $"stewards: unknown order '{Sv.S(e, "stewards")}'");
        if (e.ContainsKey("promise"))
        {
            string[] rule = Sv.S(e, "promise").Split(':');
            bool ok = rule[0] switch
            {
                "food" or "water" or "docked" or "lights" => rule.Length == 1,
                "care" => rule.Length == 2 && Enum.TryParse<CareKind>(rule[1], out _),
                "station" => rule.Length == 2 && StationIds.Contains(rule[1]),
                _ => false,
            };
            if (!ok) Bad(file, $"promise: unknown rule '{Sv.S(e, "promise")}'");
            if (Sv.S(e, "promise_text") == "") Bad(file, "promise needs promise_text");
        }
        if (e.ContainsKey("record")) Keys(file, "record", Sv.D(e, "record"), new[] { "kind", "id", "source", "title", "text", "claim", "note" }, Array.Empty<string>());
    }

    static void Person(string file, string scope, Variant v)
    {
        if (v.VariantType != Variant.Type.Dictionary) { Bad(file, $"effect '{scope}' must be an object"); return; }
        foreach (var (k, value) in v.AsGodotDictionary())
        {
            string key = k.AsString();
            if (!Effects.Person.Contains(key)) Bad(file, $"{scope}: unknown key '{key}'");
            else if (key is "food" or "water_share") { if (!Enum.TryParse<Share>(value.AsString(), out _)) Bad(file, $"{scope}.{key}: '{value}' is not a share"); }
            else if (value.VariantType is not (Variant.Type.Float or Variant.Type.Int)) Bad(file, $"{scope}.{key} must be a number");
        }
    }

    // ---------- helpers ----------
    static void Bad(string file, string what) => _bad.Add($"{file.Replace("res://data/", "")}: {what}");

    static void Keys(string file, string what, Dict d, IEnumerable<string> need, IEnumerable<string> may)
    {
        string name = d.ContainsKey("id") ? Sv.S(d, "id") : what;
        foreach (string k in need.Where(k => !d.ContainsKey(k) || (d[k].VariantType == Variant.Type.String && d[k].AsString() == ""))) Bad(file, $"{what} '{name}': missing \"{k}\"");
        var known = need.Concat(may).ToHashSet();
        foreach (var (k, _) in d) if (!known.Contains(k.AsString())) Bad(file, $"{what} '{name}': unknown key \"{k}\"");
    }

    static void Unique(string what, IEnumerable<string> ids)
    {
        foreach (var g in ids.GroupBy(i => i).Where(g => g.Count() > 1 || g.Key == "")) _bad.Add(g.Key == "" ? $"{what}: an entry has no id" : $"{what}: duplicate id '{g.Key}'");
    }

    static void Nulls(string file, Variant v, string path)
    {
        if (v.VariantType == Variant.Type.Nil) Bad(file, $"null at {path}");
        else if (v.VariantType == Variant.Type.Dictionary) foreach (var (k, x) in v.AsGodotDictionary()) Nulls(file, x, $"{path}/{k}");
        else if (v.VariantType == Variant.Type.Array) { int i = 0; foreach (var x in v.AsGodotArray()) Nulls(file, x, $"{path}[{i++}]"); }
    }

    /// <summary>Visit every key/value pair in the file, however deep.</summary>
    static void Walk(Variant v, Action<string, Variant> visit, string key = "")
    {
        if (v.VariantType == Variant.Type.Dictionary)
            foreach (var (k, x) in v.AsGodotDictionary()) { visit(k.AsString(), x); Walk(x, visit, k.AsString()); }
        else if (v.VariantType == Variant.Type.Array)
            foreach (var x in v.AsGodotArray()) { if (x.VariantType == Variant.Type.String) visit(key, x); Walk(x, visit, key); }
    }
}
