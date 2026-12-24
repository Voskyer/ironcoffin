using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>The part of the proof-read that covers the science section (v0.31): sums that can come out, dishes that somebody loves, people whose every truth has
/// a card, and tests that give signs and never certainty.</summary>
public static partial class DataCheck
{
    static readonly Kind[] LabKinds =
    {
        new(LabData.Dir, "species", new[] { "id", "name", "kind", "mass", "yield", "taint", "look", "clean", "bad" }, Array.Empty<string>()),
        new(LabData.Dir, "dishes", new[] { "id", "name", "drink", "pucks", "water", "stress", "favourite", "line", "drifted" }, Array.Empty<string>()),
        new(LabData.Dir, "recruits", new[] { "id", "name", "role", "mission", "at", "truths", "title", "meet", "waiting", "away", "ignored", "claims", "voices", "scan", "stress", "notes", "caged", "talk", "gift", "boon", "boon_line" }, Array.Empty<string>()),
    };

    /// <summary>Flags set by Lab, Galley and Vetting.</summary>
    static IEnumerable<string> LabFlags => new[] { "lab_sample", "lab_missing", "lab_signed_alone", "puck_foreign", "puck_drift", "puck_memory", "puck_craving", "puck_flushed", "recruit_seen" }
        .Concat(LabData.Recruits.SelectMany(r => new[] { $"recruit_{r.Id}_met", $"recruit_{r.Id}_aboard", $"recruit_{r.Id}_left", $"recruit_{r.Id}_betrayed", "vetted_" + r.Id, "cleared_" + r.Id, "doubted_" + r.Id, "turned_" + r.Id }));

    /// <summary>Cards that Vetting schedules by itself.</summary>
    static IEnumerable<string> LabSent => LabData.Recruits.SelectMany(r => r.Truths.Distinct().Select(t => $"rec_{r.Id}_{t}"));

    /// <summary>Every line that the sheet and the rules ask for by name.</summary>
    static readonly string[] LabLines = (
        "title close planning_only shut scraped full scrape_done busy held empty start_fast start_slow done rook_says untested released signed_alone tested no_tester burned freezer slow fast scrape on_bench who_works bench_free on_hold release test burn " +
        "caption_Science caption_Vetting caption_Galley drift_none drift_odd drift_memory drift_craving flush_clean flush_dry flushed memory craving not_served hopper drift dishes drinks loved_by menu_note flush " +
        "let_up let_up_hint feed_off feed_off_hint no_answer no_answer_hint nobody probed probing no_doctor probe_done probe_Scan probe_Stress probe_Notes run_Scan run_Stress run_Notes running_Scan running_Stress running_Notes sign_Green sign_Amber sign_Red " +
        "advice_none advice_one advice_good advice_bad advice_split clear doubt away file_source file_claim file_blind file_clear file_doubt file_away say_clear say_doubt say_away gave_up nobody_waiting aboard under_watch leave_them sit_down sit_hint").Split(' ');

    /// <summary>A sign may hint. It may not say what somebody is.</summary>
    static readonly string[] Certain = { "certain", "proves", "proof", "definitely", "no doubt", "saboteur", "spy", "traitor", "innocent", "liar", "insane" };

    static void Lab(HashSet<string> sendable)
    {
        const string home = LabData.Dir;
        foreach (string line in LabLines.Where(l => LabData.Line(l) == "")) Bad(home, $"lab: the line \"{line}\" is missing");
        foreach (var (file, s) in Lists["species"])
        {
            string id = Sv.S(s, "id");
            if (Sv.S(s, "kind") is not ("FLORA" or "FAUNA")) Bad(file, $"{id}: kind is FLORA or FAUNA");
            if (Sv.F(s, "mass") <= 0f || Sv.F(s, "yield") * Phase2.Lab.PuckMass is <= 0f or > 1f) Bad(file, $"{id}: more food would come off the scale than went on it");
            if (Sv.F(s, "taint") is < 0f or > 100f) Bad(file, $"{id}: taint is 0 to 100");
        }
        if (LabData.Of("plate_moss") == null) Bad(home, "plate_moss is what the drain traps give: it has to be there");
        foreach (var (file, d) in Lists["dishes"])
        {
            string id = Sv.S(d, "id");
            foreach (string who in DataFile.Strings(d, "favourite").Where(w => !Crew.Contains(w))) Bad(file, $"{id}: nobody aboard is called '{who}'");
            if (Sv.F(d, "stress") is < 0f or > 4f) Bad(file, $"{id}: a dish takes 0 to 4 stress");
            if (Sv.F(d, "stress") > 0f && Sv.F(d, "pucks") + Sv.F(d, "water") <= 0f) Bad(file, $"{id}: nothing good is free");
        }
        if (Phase2.Galley.Of(Phase2.Galley.Plain) is not { Drink: false, Stress: 0f } || Phase2.Galley.Of(Phase2.Galley.Water) is not { Drink: true, Stress: 0f }) Bad(home, "dishes: there must be a plain puck and plain water, worth nothing");
        foreach (string who in Crew.Where(c => LabData.Dishes.All(d => !d.Favourite.Contains(c)))) Bad(home, $"dishes: nothing on the menu is {who}'s favourite");

        var cells = new HashSet<Vector2I>();
        foreach (var (file, r) in Lists["recruits"])
        {
            string id = Sv.S(r, "id");
            if (RouteData.Mission(Sv.S(r, "mission")) == null) Bad(file, $"{id}: no mission '{Sv.S(r, "mission")}'");
            foreach (string t in DataFile.Strings(r, "truths"))
            {
                if (!Phase2.Vetting.Truths.Contains(t)) Bad(file, $"{id}: nobody can be '{t}'");
                if (!sendable.Contains($"rec_{id}_{t}")) Bad(file, $"{id}: no card rec_{id}_{t}");
            }
            if (DataFile.Strings(r, "truths").Distinct().Count() < 2) Bad(file, $"{id}: with one truth there is nothing to find out");
            foreach (string probe in new[] { "scan", "stress", "notes" })
            {
                Keys(file, $"{id}.{probe}", Sv.D(r, probe), new[] { "green", "amber", "red" }, Array.Empty<string>());
                foreach (var (sign, text) in Sv.D(r, probe))
                    foreach (string word in Certain.Where(w => text.AsString().Contains(w, StringComparison.OrdinalIgnoreCase))) Bad(file, $"{id}.{probe}.{sign}: says \"{word}\", and a sign is never certain");
            }
            foreach (string pool in new[] { "caged", "talk" }) if (DataFile.Strings(r, pool).Length < 3) Bad(file, $"{id}: 3+ lines needed for {pool}");
            Effect(file, Sv.D(r, "boon"), sendable);
            var at = LabData.Person(id)?.Cell ?? default;
            if (!cells.Add(at) || !TankLayout.BuildDecks()[Newcomers.Deck].Walkable(at)) Bad(file, $"{id}: nobody can stand at {at}");
        }
        foreach (var (file, e) in Lists["events"].Where(e => Sv.S(e.entry, "id").StartsWith("rec_") && !LabSent.Contains(Sv.S(e.entry, "id")))) Bad(file, $"{Sv.S(e, "id")}: nobody can turn out to be that");
    }

    /// <summary>Effects that name a sample or a person from below must name one that exists.</summary>
    static void LabEffect(string file, Dict e)
    {
        if (e.ContainsKey("specimen") && LabData.Of(Sv.S(e, "specimen")) == null) Bad(file, $"specimen: nothing called '{Sv.S(e, "specimen")}' grows anywhere");
        foreach (var (id, where) in Sv.D(e, "recruit"))
            if (LabData.Person(id.AsString()) == null || where.AsString() is not ("aboard" or "left" or "betrayed")) Bad(file, $"recruit: '{id}' cannot be '{where}'");
    }
}
