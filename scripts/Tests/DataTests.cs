using System.Linq;
using IronCoffin.Phase2;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>Everything under res://data/ must load and pass DataCheck (valid JSON, unique ids, no nulls, no dangling flags or ids).</summary>
public static class DataTests
{
    public static void Run()
    {
        var bad = DataCheck.Run();
        foreach (string b in bad.Take(40)) Godot.GD.Print("  data: " + b);
        Check("data: every file under res://data/ passes the validator", bad.Count == 0, $"{bad.Count} problems");
        var loaders = StoryData.Errors.Concat(RadioData.Errors).Concat(CrewVoices.Errors).Concat(Periscope.Errors).Concat(HullHatch.Errors).Concat(StewardData.Errors).ToList();
        int orders = StoryData.Orders.Count, events = StoryData.Events.Count, acts = StoryData.StewardActs.Count, ends = StoryData.Endings.Count;
        int radio = RadioData.Written.Count, sights = Periscope.All.Count, opens = HullHatch.Openings.Count, sounds = HullHatch.Sounds.Count;
        int voices = CrewVoices.Voices.Count, topics = CrewVoices.Topics.Count;
        Check("data: the game's own loaders read it without complaint", loaders.Count == 0, string.Join("; ", loaders.Take(5)));
        Check("data: 30+ A.E.G.I.S. orders across all seven categories", orders >= 30 && StoryData.Orders.Select(o => o.Category).Distinct().Count() == 7, $"{orders} orders");
        Check("data: 35+ radio transmissions between 88.0 and 148.0 MHz",
            radio >= 35 && RadioData.All.All(x => x.Freq >= RadioSet.Min && x.Freq <= RadioSet.Max), $"{radio} written, {RadioData.All.Count} on the band");
        Check("data: events, Steward acts, end states, sightings and hatch openings are all present",
            events >= 60 && acts >= 9 && ends >= 6 && sights >= 20 && opens >= 8 && sounds >= 6, $"{events} events, {acts} acts, {ends} endings, {sights} sightings, {opens} openings");
        Check("data: eleven voices and every breakfast topic", voices == 11 && Briefing.Raised.All(CrewVoices.Topics.ContainsKey), $"{voices} voices, {topics} topics");
        Check("data: no M.O.T.H.E.R. anywhere in the writing", !Text().Contains("M.O.T.H.E.R"));
    }

    static string Text() => string.Join(" ", StoryData.Orders.Select(o => o.Text).Concat(StoryData.Events.Select(e => e.Text)).Concat(RadioData.Written.Select(r => r.Text))
        .Concat(CrewVoices.Voices.Values.SelectMany(v => v.Lines.Values.SelectMany(l => l))));
}
