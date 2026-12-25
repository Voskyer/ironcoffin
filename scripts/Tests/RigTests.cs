using System.Collections.Generic;
using System.Linq;
using IronCoffin.Core;
using IronCoffin.Phase2;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>Smoke part `rig` (v0.32): the SECOND SPRING on the dry shelf of the Salt Cistern. Every way aboard her and every way off, with Dr. Rook free,
/// locked away, dead or never taken along; what the loaf does for the plates; and Rook's bench afterwards.</summary>
public static class RigTests
{
    static GameEvent Sight(TankSim s) => s.EncounterCard(RouteData.Encounters.First(e => e.Id == "rig_sighting"));

    /// <summary>Every path of open options through a card and whatever it leads to. Calls back at the end of each with the simulation that walked it.</summary>
    internal static int Walk(System.Func<TankSim> fresh, System.Func<TankSim, GameEvent> first, System.Action<TankSim, string, List<string>> end, int cap = 4000)
    {
        int ends = 0;
        var todo = new Stack<int[]>();
        todo.Push(System.Array.Empty<int>());
        while (todo.Count > 0 && ends < cap)
        {
            var path = todo.Pop();
            var s = fresh();
            var card = first(s);
            var said = new List<string>();
            foreach (int pick in path) { said.Add(card.Title + "\n" + card.Body); said.Add(card.Options[pick].Apply()); card = card.Then; }
            if (card == null) { ends++; end(s, string.Join("", path), said); continue; }
            for (int i = 0; i < card.Options.Count; i++) if (card.Options[i].Enabled) todo.Push(path.Append(i).ToArray());
        }
        return ends;
    }

    public static void Run()
    {
        Tight();
        Aboard();
        Loaf();
        Rook();
    }

    static void Tight()
    {
        var s = DescentTests.At("wire_choir");
        var m = RouteData.Mission("salt_cistern");
        float cistern = Sv.F(m.D("accept"), "rations"), before = Sv.F(RouteData.Mission("bone_yard").D("accept"), "rations");
        Check("rig: the drop for the Salt Cistern is short of food, about a third of the one before it", cistern <= before * 0.4f && cistern > 0f, $"{cistern} / {before}");
        bool early = true, met = true;
        foreach (int seed in new[] { 5, 81, 4242 })
        {
            var t = DescentTests.At("salt_cistern");
            met &= RouteData.Mission("salt_cistern").First.FirstOrDefault() == "rig_sighting";
            early &= RouteData.Missions.Where(x => x.Id != "salt_cistern").All(x => !x.First.Contains("rig_sighting"));
        }
        Check("rig: she is always the first thing met there, and nowhere else (Days 1 to 10 are as they were)", met && early);
        Check("rig: nobody goes down to her before the cargo lift runs (lock 35)", !Broken().Options[0].Enabled && Broken().Options[^1].Enabled);
        GameEvent Broken() { bool keep = CargoLift.StartsMended; CargoLift.StartsMended = false; var r = new StoryRig(8100); _ = r.Sim.Lift; CargoLift.StartsMended = keep; return Sight(r.Sim); }
    }

    static void Aboard()
    {
        var bad = new List<string>();
        int boarded = 0, refused = 0, left = 0, ends = 0;
        foreach (string rook in new[] { "free", "confined", "dead" })
        {
            TankSim Fresh()
            {
                var s = DescentTests.At("salt_cistern");
                if (rook == "confined") s.Story.Flags.Add("rook_confined");
                if (rook == "dead") s.Humans.First(h => h.Id == "rook").Health = 0f;
                return s;
            }
            ends += Walk(Fresh, Sight, (s, path, said) =>
            {
                string all = string.Join("\n", said);
                if (all.Contains('{') || all.Contains("|")) bad.Add($"{rook}/{path}: a brace is left in the text");
                bool eats = all.Contains("Dr. Rook breaks off a piece");
                if (rook == "dead" && (eats || all.Contains("he says, through the door"))) bad.Add($"{rook}/{path}: a dead man speaks");
                if (rook == "confined" && eats) bad.Add($"{rook}/{path}: he is locked in, and eats in the hall");
                if (s.Story.Has("rig_boarded"))
                {
                    boarded++;
                    if (!s.Story.Has("rig_spawn") || !s.Story.Has("proof_hunger") || !s.Story.Has("proof_hazards") || !s.Story.Has("rook_turned")) bad.Add($"{rook}/{path}: aboard, and no proof or no loaf");
                    if (s.Story.Due.All(d => d.id != "aegis_vote") || s.Story.Due.All(d => d.id != "rig_sterile")) bad.Add($"{rook}/{path}: no vote follows");
                    if (s.Story.Due.Any(d => d.id == "rig_again")) bad.Add($"{rook}/{path}: she comes twice");
                }
                else if (s.Story.Has("rig_refused")) refused++;
                else if (s.Story.Due.Any(d => d.id == "rig_again")) left++;
                else bad.Add($"{rook}/{path}: she is simply forgotten");
            });
        }
        Check("rig: aboard by any road there is the loaf, the circular, the list of hazards and a vote to come", bad.Count == 0 && boarded > 30, $"{ends} ways: {boarded} aboard, {refused} ordered off, {left} walked round. " + string.Join("; ", bad.Take(4)));
        Check("rig: she can be refused, and she can be walked round, and comes back once if she is", refused > 0 && left > 0);
        // the sabotage: a false warning, bolts, a borrowed voice, the heating
        string text = string.Join("\n", new[] { "rig_warning", "rig_lock", "rig_sterile" }.Select(id => StoryData.Event(id).Text));
        Check("rig: A.E.G.I.S. warns of spores that are not there, bolts the door, speaks in Hale's voice and turns off the heating", new[] { "SPORES", "bolts", "It is your voice exactly", "heating" }.All(text.Contains));
    }

    static void Loaf()
    {
        var s = DescentTests.At("salt_cistern");
        float before = s.Lab.Crop;
        s.Story.Flags.Add("rig_spawn");
        float with = s.Lab.Crop, eaters = s.Living.Count() + s.GuestPlates;
        Check("rig: the trays give a good half of what everybody aboard eats, every night, and nothing before", before == 0f && with >= eaters * 0.45f && with <= eaters * 0.7f, $"{with} for {eaters}");
        s.Story.Flags.Remove("rig_spawn");
        Check("rig: burned trays give nothing", s.Lab.Crop == 0f);
        var kind = LabData.AllSpecies.First(k => k.Id == "loaf_cap");
        Check("rig: Strain 12 is clean, and better food than anything else on the bench", kind.Taint == 0f && LabData.AllSpecies.All(k => k == kind || k.Yield < kind.Yield));
    }

    static void Rook()
    {
        var s = DescentTests.At("salt_cistern");
        s.StaffCount = id => id == IronCoffin.Phase2.Lab.Bench ? 1 : 0;
        s.Lab.Store("slag_crab"); s.Story.Flags.Add("rook_turned"); s.Lab.Start(0, true);
        for (int i = 0; i < 4 && s.Lab.OnHold == null; i++) s.Lab.Watch();
        Check("rig: once he has turned, nothing is kept back from a batch", s.Lab.OnHold is { Missing: 0f });
        int days = 0;
        for (; days < 40 && s.Lab.OnHold != null; days++) s.Lab.Night();
        Check("rig: and he signs for nothing alone, however long it is left", days == 40 && !s.Story.Has("lab_signed_alone"));
    }
}
