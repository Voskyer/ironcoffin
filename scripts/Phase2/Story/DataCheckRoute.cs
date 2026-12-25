using System;
using System.Collections.Generic;
using System.Linq;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>The part of the proof-read that covers the road (v0.15): missions, ground, stopping places, encounters, opinions, and the intercom.</summary>
public static partial class DataCheck
{
    static readonly Kind[] RoadKinds =
    {
        new(RouteData.Dir, "missions", new[] { "id", "code", "title", "columns", "test", "target", "target_text", "dispatch", "accept", "arrival", "late" },
            new[] { "steel_days", "stations", "boost", "boost_text", "options", "miss", "miss_both", "success", "faked", "refused", "repeat", "peaceful", "least", "first", "then", "risk", "blind", "pressure", "upkeep", "lure", "threats", "wear", "brisk", "halts", "report", "layer", "layer_name", "circle", "delay", "grounds", "own", "after", "dispatch_dark" }),
        new(RouteData.Dir, "terrain", new[] { "id", "name", "weight", "pace", "risk", "wear", "heat", "noise", "stress", "rad", "look", "hazard" }, new[] { "deep" }),
        new(RouteData.Dir, "halts", new[] { "id", "name", "weight", "text", "services", "places" }, new[] { "deep" }),
        new(RouteData.Dir, "services", new[] { "id", "label", "hint", "text", "effects", "advocate", "say", "when" }, new[] { "outside" }),
        new(RouteData.Dir, "encounters", new[] { "id", "kind", "title", "text", "voices", "options" }, new[] { "stance", "ground", "missions", "vista", "foe", "picture" }),
        new(RouteData.Dir, "halt_events", new[] { "id", "kind", "title", "text", "voices", "options" }, new[] { "missions", "places" }),
        new(RouteData.Dir, "guide", new[] { "id", "when", "title", "text" }, new[] { "ends" }),
        new(RouteData.Dir, "opinions", new[] { "who", "about", "stance", "text" }, Array.Empty<string>()),
        new(Intercom.Dir, "calls", new[] { "id", "deck", "kind", "text" }, new[] { "who", "reply" }),
    };

    static IEnumerable<Kind> AllKinds => Kinds.Concat(RoadKinds).Concat(DoorKinds).Concat(LabKinds);

    static void Road(List<(string file, Godot.Collections.Dictionary root)> roots)
    {
        // out on the road and down the pipe nobody mentions what is in the bays until somebody has found it
        static bool Tells(string text) => new[] { "Steward", "STEWARD", "CANTOR", "WARDEN", "golem", "tin-head", "the unit", " units" }.Any(text.Contains);
        foreach (var (file, root) in roots.Where(r => r.file.StartsWith(RouteData.Dir)))
            Walk(root, (key, v) => { if (v.VariantType == Godot.Variant.Type.String && Tells(v.AsString())) Bad(file, $"\"{key}\" gives the Stewards away"); });
        foreach (var c in Intercom.All.Where(c => Tells(c.Text + c.Reply) && !c.Requires.Any(r => r is "stewards_known" or "stewards_awake"))) _bad.Add($"intercom {c.Id}: gives the Stewards away");
        void Has(string file, string id, string what, bool ok) { if (!ok) Bad(file, $"{id}: {what}"); }
        var ids = Lists["terrain"].Select(t => Sv.S(t.entry, "id")).ToHashSet();
        foreach (var (file, t) in Lists["terrain"])
        {
            string id = Sv.S(t, "id");
            Has(file, id, "unknown look", RouteData.Looks.Contains(Sv.S(t, "look")));
            Has(file, id, "pace must be 8 or more and risk between 0 and 0.6", Sv.F(t, "pace") >= 8f && Sv.F(t, "risk") is >= 0f and <= 0.6f);
        }
        var services = Lists["services"].Select(t => Sv.S(t.entry, "id")).ToHashSet();
        foreach (var (file, h) in Lists["halts"])
        {
            Has(file, Sv.S(h, "id"), "names a service that does not exist", DataFile.Strings(h, "services").All(services.Contains));
            Has(file, Sv.S(h, "id"), "needs at least 3 place names", DataFile.Strings(h, "places").Length >= 3);
        }
        Has("terrain.json", "halts", "one place has to mend the hull and one has to trade", RouteData.Halts.Any(h => h.Services.Contains("patch")) && RouteData.Halts.Any(h => h.Services.Any(s => s.StartsWith("trade"))));
        foreach (var (file, s) in Lists["services"]) Has(file, Sv.S(s, "id"), "unknown advocate", Crew.Contains(Sv.S(s, "advocate")));
        foreach (var (file, o) in Lists["opinions"]) Has(file, Sv.S(o, "who"), $"bad opinion about '{Sv.S(o, "about")}'", Crew.Contains(Sv.S(o, "who")) && RouteData.Abouts.Contains(Sv.S(o, "about")) && Sv.S(o, "stance") is "for" or "against");
        foreach (var e in RouteData.Encounters)
        {
            Has(e.File, e.Id, "unknown kind", RouteData.Kinds.Contains(e.Kind));
            Has(e.File, e.Id, "a hail needs a stance: friendly, neutral or hostile", e.Kind != "hail" || e.Stance is "friendly" or "neutral" or "hostile");
            Has(e.File, e.Id, "unknown ground", e.Ground.All(ids.Contains));
            Has(e.File, e.Id, "an ambush with guns, and nothing else, needs a foe with a known kind and a range of 5 to 100", e.Options.Any(o => o.Gun != "") ? e.Kind == "enemy" && Threat.Kinds.Concat(GunTable.Classes).Contains(e.Foe) && e.FoeRange is >= 5f and <= 100f : e.Foe == "");
            Has(e.File, e.Id, "no picture for its vista", e.Vista == "" || IronCoffin.Phase2.Outside.Exists(e.Vista));
            Has(e.File, e.Id, "needs two options and the last must always be open", e.Options.Count >= 2 && e.Options[^1].Requires.Length == 0);
            Has(e.File, e.Id, "needs two voices, each for an option that exists", e.Voices.Count >= 2 && e.Voices.All(v => Crew.Contains(v.Who) && v.Favours >= 0 && v.Favours < e.Options.Count));
        }
        foreach (string kind in RouteData.Kinds) if (RouteData.Encounters.Count(e => e.Kind == kind) < 3) _bad.Add($"encounters: fewer than 3 of kind '{kind}'");
        foreach (string stance in new[] { "friendly", "neutral", "hostile" }) if (RouteData.Encounters.All(e => e.Stance != stance)) _bad.Add($"encounters: no {stance} hail");
        foreach (var m in RouteData.Missions)
        {
            Has("missions.json", m.Id, "needs 1 to 4 columns", m.Columns is >= 1 and <= 4);
            Has("missions.json", m.Id, "a test needs success, faked, refused, both misses, a report, and an arrival with a target and a range", !m.Test || new[] { "success", "faked", "refused" }.All(k => Sv.S(m.D(k), "text") != "") && m.S("miss") != "" && m.S("miss_both") != "" && m.S("report") != "" && Sv.S(m.D("arrival"), "target") != "" && Sv.F(m.D("arrival"), "range") is >= 20f and <= 100f);
            Has("missions.json", m.Id, "needs two options, the last always open", m.Test || m.Options.Count >= 2 && m.Options[^1].Requires.Length == 0);
            Has("missions.json", m.Id, "names a kind of halt that does not exist, or fewer than two", m.Stops.Length == 0 || m.Stops.Length > 1 && m.Stops.All(h => RouteData.Place(h) != null));
            Has("missions.json", m.Id, "a line for somebody who is not aboard", m.Stations.All(l => l.Who == "" || Crew.Contains(l.Who)));
        }
        if (RouteData.Missions.Count == 0 || !RouteData.Missions[0].Test) _bad.Add("missions: the first one has to be the weapons test");
        if (!RouteData.Missions.Any(m => m.Repeat)) _bad.Add("missions: at least one has to repeat, or the road runs out");
        foreach (string k in RouteData.Seats) if (RouteData.Line(k) == "") _bad.Add($"missions: seat.{k} is missing");
        if (RouteData.Pool("sulk").Length == 0 || RouteData.Pool("shaken").Length == 0) _bad.Add("missions: seat.sulk and seat.shaken need lines");
        foreach (var m in Lists["missions"]) foreach (string key in new[] { "accept", "boost" }) Effect(m.file, Sv.D(m.entry, key), new HashSet<string>());
        _bad.AddRange(RouteData.Errors);
        Calls();
        Campaign(roots);
    }

    /// <summary>Every deck can answer a call at any time, and every warning exists.</summary>
    static void Calls()
    {
        foreach (var c in Intercom.All)
        {
            if (c.Deck is < 0 or > 3) _bad.Add($"intercom {c.Id}: deck must be 1, 2, 3 or 0 (any)");
            if (!Intercom.Kinds.Contains(c.Kind)) _bad.Add($"intercom {c.Id}: unknown kind '{c.Kind}'");
            if (c.Who != "" && !Crew.Contains(c.Who)) _bad.Add($"intercom {c.Id}: '{c.Who}' is not in the crew");
        }
        for (int d = 1; d <= 3; d++)
            if (Intercom.All.Count(c => c.Kind == "checkin" && c.Who == "" && c.Requires.Length == 0 && (c.Deck == d || c.Deck == 0)) < 2) _bad.Add($"intercom: deck {d} needs two plain check-ins that anybody can say");
        foreach (string w in Intercom.Warnings) if (Intercom.All.All(c => c.Kind != w)) _bad.Add($"intercom: nobody ever calls about '{w}'");
    }
}
