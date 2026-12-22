using System.Collections.Generic;
using System.Linq;
using IronCoffin.Core;
using IronCoffin.Phase2;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>CANTOR and WARDEN are two different problems: one obeys to the letter, the other decides what you meant and edits the evidence.</summary>
public static class StewardMindTests
{
    static TankSim Awake(int seed, StewardStage stage = StewardStage.Docile)
    {
        var s = new StoryRig(seed).Sim;
        s.ActivateStewards();
        s.Story.Stage = stage;
        s.Heat = 30f; s.Threat.Active = false; s.Rations = s.Water = 60f;
        return s;
    }

    public static void Run()
    {
        var (c, w) = (StewardData.Of(TankSim.CantorId), StewardData.Of(TankSim.WardenId));
        Check("minds: both units have a written file, and nothing in it is missing", StewardData.All.Count == 2 && StewardData.Errors.Count == 0 && new[] { c, w }.All(p => p != null
            && new[] { p.Name, p.Model, p.Doctrine, p.Origin, p.Refusal, p.Voice, p.GaugeLine }.All(x => x.Length > 3)));
        Check("minds: they are different models with different backstories and refusals", c.Model != w.Model && c.Doctrine != w.Doctrine && c.Origin != w.Origin && c.Refusal != w.Refusal && c.Refusal.Contains("I EXECUTE DIRECTIVES"));
        var stages = System.Enum.GetValues<StewardStage>();
        Check("minds: every stage has its own readout and log line, and the two never read alike", stages.All(x => c.Readout(x, 3) != "" && w.Readout(x, 3) != "" && c.Readout(x, 3) != w.Readout(x, 3))
            && stages.Skip(1).All(x => c.LogLine(x, 5) != "" && w.LogLine(x, 5) != ""));
        bool Caps(string x) => System.Text.RegularExpressions.Regex.Replace(x, @"\{.*?\}", "") is var said && said == said.ToUpperInvariant();
        Check("minds: CANTOR prints in capitals, WARDEN speaks softly", stages.Skip(1).All(x => Caps(c.LogLine(x, 1)) && !Caps(w.LogLine(x, 1))));
        Check("minds: an act is written for each unit in each zone at each bad stage", new[] { c, w }.All(p => AutoDuty.WorkZones.All(z => stages.Skip(2).All(x => p.Acts(z, x).Any()))));

        // ---- CANTOR: the list, in order, whatever is happening ----
        var s = Awake(601);
        s.Cantor.Zone = s.Warden.Zone = Zone.Command;
        s.Threat.Active = true; s.Threat.Distance = 40f;
        var list = Enumerable.Range(0, 4).Select(i => s.StewardJob(s.Cantor, i, _ => true)).ToList();
        Check("cantor: works down its checklist even with a contact at the door", list.SequenceEqual(AutoDuty.Jobs[Zone.Command].Take(4)), string.Join(",", list));
        Check("warden: goes where it is needed while it is content", s.StewardJob(s.Warden, 0, _ => true) == "scope", s.StewardJob(s.Warden, 0, _ => true));
        s.Story.Stage = StewardStage.Interfering;
        Check("warden: later it picks the least useful post in the zone, and CANTOR has not changed", AutoDuty.Need(s, s.StewardJob(s.Warden, 0, _ => true)) == AutoDuty.Jobs[Zone.Command].Min(id => AutoDuty.Need(s, id))
            && s.StewardJob(s.Cantor, 0, _ => true) == list[0]);

        // ---- WARDEN drifts ahead of the stage everybody was told about ----
        s = Awake(602, StewardStage.Interfering);
        s.Story.WardenDrift = 1;
        Check("escalation: WARDEN can be a stage further on than CANTOR", s.StageOf(s.Cantor) == StewardStage.Interfering && s.StageOf(s.Warden) == StewardStage.Lockdown && s.ObeysCommander(s.Cantor) && !s.ObeysCommander(s.Warden));
        s.CutStewardLink();
        Check("escalation: with the cable cut neither of them drifts", s.StageOf(s.Warden) == StewardStage.Docile && s.ObeysCommander(s.Warden));

        // ---- the gauge ----
        s = Awake(603, StewardStage.Logging);
        s.Heat = 88f; s.Warden.Zone = Zone.Engineering; s.Cantor.Zone = Zone.Habitat;
        Check("warden: alone in Engineering it keeps the gauge calm", s.GaugeFalse && s.GaugeHeat < s.Heat && !AutoDuty.ReactorCrisis(s), $"gauge {s.GaugeHeat:0}, core {s.Heat:0}");
        s.Cantor.Zone = Zone.Engineering;
        Check("cantor: posted beside it, the true number stands", !s.GaugeFalse && s.GaugeHeat == s.Heat && AutoDuty.ReactorCrisis(s));
        s.Cantor.Zone = s.Warden.Zone = Zone.OffDuty;
        Check("minds: a docked WARDEN touches nothing", !s.GaugeFalse);

        // ---- what people near them make of it ----
        s = Awake(604);
        var (reyes, novak) = (s.Humans.First(h => h.Id == "reyes"), s.Humans.First(h => h.Id == "novak"));
        novak.Shift = ShiftKind.Day; reyes.Stress = novak.Stress = 30f;
        s.Cantor.Zone = Zone.Engineering;
        s.BeginWatch(); s.ResolveWatch();
        Check("minds: Novak is far more frightened of a Steward beside him than Reyes is", novak.Stress > reyes.Stress + 1f, $"novak {novak.Stress:0.0}, reyes {reyes.Stress:0.0}");

        // ---- mornings ----
        s = Awake(605, StewardStage.Interfering);
        s.Cantor.Zone = Zone.Habitat; s.Warden.Zone = Zone.Command;
        var said = new List<string>();
        for (int i = 0; i < 8; i++) { s.Day++; s.Compliance = 25f; s.Story.Pressure = 0f; s.Cantor.Zone = Zone.Habitat; s.Warden.Zone = Zone.Command; said.AddRange(s.StewardMorning()); }
        Check("minds: both leave their mark on the morning terminal, by name", said.Any(l => l.StartsWith("CANTOR: ORDER")) && said.Any(l => l.StartsWith("WARDEN: ") && l.Any(char.IsLower)));
        Check("minds: overnight talk is overheard, each conversation once", StewardData.Crosstalk.Count(x => s.Story.Has("talk_" + x.Id)) >= 3 && said.Any(l => l.StartsWith("CANTOR:")) && said.All(l => !l.Contains('{')), $"{StewardData.Crosstalk.Count(x => s.Story.Has("talk_" + x.Id))}");
        Check("minds: A.E.G.I.S. contradicts itself in the trial papers", StoryData.Orders.Any(o => o.Id == "T-1") && StewardData.Crosstalk.Any(x => x.Lines.Any(l => l.StartsWith("A.E.G.I.S.: THERE IS NO TRIAL"))));

        // ---- breakfast ----
        foreach (var (unit, topic) in new[] { (TankSim.CantorId, "cantor"), (TankSim.WardenId, "warden") })
        {
            var r = new StoryRig(610);
            r.Sim.ActivateStewards();
            r.Sim.Story.Flags.Remove("steward_reaction_due");
            foreach (var h in r.Sim.Humans) { h.Zone = Zone.Engineering; h.Hunger = h.Thirst = h.Fatigue = 10f; h.Hygiene = 90f; }
            r.Sim.Heat = 30f;
            r.Sim.Stewards.First(x => x.Id == unit).Zone = Zone.Engineering;
            r.Cycle.Briefing.Build();
            Check($"breakfast: the people who work beside {unit} talk about that one", r.Cycle.Briefing.Lines.Any(l => l.Topic == topic) && r.Cycle.Briefing.Lines.All(l => l.Topic != (topic == "cantor" ? "warden" : "cantor")),
                string.Join(",", r.Cycle.Briefing.Lines.Select(l => l.Topic)));
        }
    }
}
