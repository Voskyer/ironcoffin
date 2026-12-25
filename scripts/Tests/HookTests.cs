using System.Collections.Generic;
using System.Linq;
using IronCoffin.Phase2;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>Smoke part `hooks` (v0.35): the science section in Circles III and VIII, and the two people who found nothing in their pockets at Nine Slips.</summary>
public static class HookTests
{
    static readonly (string mission, string[] cards)[] Below = { ("long_table", new[] { "samp_mother_vat", "lab_hundred" }), ("forgers_row", new[] { "samp_print_mould", "lab_spring_balance" }) };

    public static void Run()
    {
        var bad = new List<string>();
        foreach (var (mission, cards) in Below)
            foreach (string id in cards)
            {
                var e = StoryData.Event(id);
                foreach (bool dark in new[] { false, true })
                {
                    var here = dark ? DescentTests.At(mission, TankSim.DarkFlag) : DescentTests.At(mission);
                    here.Lift.Mend();
                    if (!e.Fits(here)) bad.Add($"{id}: does not come up in {mission}{(dark ? ", dark" : "")}");
                    if (dark && Silence.Mutes(here, e)) bad.Add($"{id}: speaks of the terminal in a dark hull");
                    for (int pick = 0; pick < e.Options.Count; pick++)
                    {
                        var s = dark ? DescentTests.At(mission, TankSim.DarkFlag) : DescentTests.At(mission);
                        s.Lift.Mend();
                        var o = StoryData.Card(s, e).Options[pick];
                        if (!o.Enabled || o.Apply() is not { Length: > 30 } said || said.Contains('{') || s.Living.Count() != s.Humans.Count) bad.Add($"{id}/{pick}");
                    }
                }
                var elsewhere = DescentTests.At("bone_yard"); elsewhere.Lift.Mend();
                if (e.Fits(elsewhere)) bad.Add($"{id}: comes up outside its circle");
                var gone = DescentTests.At(mission); gone.Lift.Mend();
                foreach (var h in gone.Humans.Where(h => h.Id is "ashdown" or "rook")) h.Health = 0f;
                if (e.Fits(gone)) bad.Add($"{id}: comes up with nobody at the bench");
            }
        Check("hooks: the Long Table and Forgers' Row each have a sample and a sum of their own, every way, terminal alive or dark, and only with somebody to do them", bad.Count == 0, string.Join("; ", bad));

        var shut = DescentTests.NoLift("long_table");
        var sample = StoryData.Event("samp_mother_vat");
        Check("hooks: nobody fetches a sample before the cargo lift runs (lock 35)", !shut.Lift.Fixed && !sample.Fits(shut) && sample.Options.Take(2).All(o => o.Outside) && !sample.Options[2].Outside);
        var vat = DescentTests.At("long_table"); vat.Lift.Mend();
        StoryData.Card(vat, sample).Options[0].Apply();
        Check("hooks: the sample is in the freezer", vat.Lab.Freezer.Any(f => f.id == "mother_vat"));

        Slips();
    }

    static void Slips()
    {
        var card = RouteData.Encounters.First(e => e.Id == "nine_slips");
        string title = StoryData.Event("slips_two").Title;
        var bad = new List<string>();
        for (int pick = 0; pick < card.Options.Count; pick++)
        {
            var s = DescentTests.At("zero_point");
            var c = s.EncounterCard(card);
            c.Options[pick].Apply();
            if (c.Then?.Title != title) { bad.Add($"{pick}: no scene for the two of them"); continue; }
            for (int way = 0; way < c.Then.Options.Count; way++) if (!c.Then.Options[way].Enabled || c.Then.Options[way].Apply().Length < 30) bad.Add($"{pick}/{way}");
            foreach (string lost in new[] { "ashdown", "rook" })
            {
                var one = DescentTests.At("zero_point");
                one.Humans.First(h => h.Id == lost).Health = 0f;
                var alone = one.EncounterCard(card);
                alone.Options[pick].Apply();
                if (alone.Then != null) bad.Add($"{pick}: the scene is played without {lost}");
            }
        }
        Check("hooks: after the nine slips the two who are on no list say that they were sent nothing, whatever was done with the slips, and only if both are there", bad.Count == 0, string.Join("; ", bad));
        Check("hooks: on paper the crew is still nine: eight slips on the table and one in the Commander's hand", card.Text.Contains("eight slips") && card.Options[0].Text.Contains("the ninth"));
    }
}
