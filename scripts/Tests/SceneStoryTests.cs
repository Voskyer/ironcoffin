using System.Linq;
using Godot;
using IronCoffin.Phase2;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>The periscope and the forbidden hatch, driven through the real tank scene during planning (the same calls the keys and clicks make).</summary>
public static class SceneStoryTests
{
    public static void Run(TankScene t)
    {
        var sim = t.Sim;
        var story = sim.Story;
        float compliance = sim.Compliance, alignment = story.Alignment, pressure = story.Pressure, cold = sim.Cold, spike = sim.NoiseSpike;
        sim.Hull = 100f;

        Periscope(t);
        Hatch(t);

        // Leave the tank as the later checks expect to find it. Flags and dossier pages stay: they are the point.
        sim.Compliance = compliance;
        story.Alignment = alignment;
        story.Pressure = pressure;
        story.Due.Clear();
        sim.Cold = cold;
        sim.Hull = 100f;
        sim.NoiseSpike = spike;
    }

    static void Periscope(TankScene t)
    {
        var sim = t.Sim;
        var scope = t.Scope;
        float charge = scope.Charge, spike = sim.NoiseSpike;
        int pages = sim.Story.Dossier.Count;

        t.ToggleScope();
        Check("periscope: [V] raises the viewport, and raising costs battery and noise",
            t.ScopeOpen && scope.Raised && Mathf.IsEqualApprox(scope.Charge, charge - Phase2.Periscope.RaiseCharge) && sim.NoiseSpike > spike && !t.RadioOpen && !t.CareOpen,
            $"charge {charge} -> {scope.Charge}");
        Check("periscope: the day has shapes on the horizon, spaced so only one fits the reticle",
            scope.Field.Count(f => !f.What.Contact && !f.What.Ghost) >= 2
            && scope.Field.Where(f => !f.What.Contact && !f.What.Ghost).All(a => scope.Field.Where(b => b != a && !b.What.Contact && !b.What.Ghost)
                .All(b => Mathf.Abs(Phase2.Periscope.Off(a.Bearing, b.Bearing)) >= 30f)));

        var fix = scope.Visible().First(f => !Phase2.Periscope.Seen(sim, f.What.Id));
        float empty = Enumerable.Range(0, 72).Select(i => i * 5f).First(b => scope.Visible().All(f => Mathf.Abs(Phase2.Periscope.Off(f.Bearing, b)) > 12f));
        scope.Point(empty);
        for (int i = 0; i < 60; i++) scope.Tick(1f / 30f);
        Check("periscope: looking at empty ground files nothing", sim.Story.Dossier.Count == pages && scope.InReticle == null);

        scope.Point(fix.Bearing);
        float before = scope.Charge;
        Record page = null;
        int frames = 0;
        for (; frames < 120 && page == null; frames++) page = scope.Tick(1f / 30f);
        Check("periscope: holding a shape in the reticle resolves it into a dossier page",
            page != null && page.Kind == "SCOPE" && page.Id == fix.What.Id && page.Text != "" && page.Source.Contains("BEARING") && sim.Story.Dossier.Contains(page),
            $"{frames} frames");
        Check("periscope: every sighting sets A.E.G.I.S.'s claim beside what was seen", page != null && page.Claim != "" && page.Claim != page.Text);
        Check("periscope: the sighting is remembered (flag, breakfast topic) and costs battery and noise",
            sim.Story.Has("saw_" + fix.What.Id) && sim.Story.Has("used_scope") && sim.Overnight.Contains("scope")
            && Mathf.IsEqualApprox(scope.Charge, before - Phase2.Periscope.FixCharge) && scope.NoiseToday >= Phase2.Periscope.RaiseNoise + Phase2.Periscope.FixNoise, $"{fix.What.Id} {sim.Story.Has("saw_" + fix.What.Id)} {sim.Overnight.Contains("scope")} {before} -> {scope.Charge} noise {scope.NoiseToday}");
        int after = sim.Story.Dossier.Count;
        for (int i = 0; i < 60; i++) scope.Tick(1f / 30f);
        Check("periscope: the same shape is not filed twice", sim.Story.Dossier.Count == after);

        if (scope.Field.FirstOrDefault(f => f.What.Contact) is { } contact)
        {
            sim.Threat.Active = true; sim.Threat.Kind = Phase2.Threat.Kinds[0]; sim.Threat.Scene = "";
            Check("periscope: the radar contact can be seen with your own eyes, on the radar's bearing",
                scope.Visible().Any(f => f.What == contact.What && Mathf.IsEqualApprox(f.Bearing, sim.Threat.Bearing)));
            sim.Threat.Active = false;
            Check("periscope: no contact on the radar, nothing extra in the glass", scope.Visible().All(f => !f.What.Contact));
        }

        t.ToggleScope();
        Check("periscope: [V] again lowers it", !t.ScopeOpen && !scope.Raised);
        int raises = 0;
        while (raises < 40 && scope.Raise()) { scope.Lower(); raises++; }
        t.ToggleScope();
        Check("periscope: a flat battery refuses to raise and says why", raises > 0 && raises < 40 && !t.ScopeOpen && t.Hint.Contains("BATTERY FLAT"), $"{raises} raises, hint '{t.Hint}'");
    }

    static void Hatch(TankScene t)
    {
        var sim = t.Sim;
        var hatch = t.Hatch;
        var door = t.StationById("hullhatch");
        float hull = sim.Hull, cold = sim.Cold, compliance = sim.Compliance, pressure = sim.Story.Pressure;
        int pages = sim.Story.Dossier.Count(r => r.Kind == "HATCH");
        t.Select(null);

        t.Use(door);
        var card = t.Cycle.Current;
        Check("hatch: clicking it with nobody selected opens a card that says it is forbidden",
            t.Cycle.Phase == DayPhase.Event && card.Kind == "hatch" && card.Options.Count == 3 && card.Options[1].Hint.Contains("FORBIDDEN") && card.Options.All(o => o.Enabled));
        TankSmokeTests.Answer(t, 0);
        Check("hatch: listening costs nothing and returns to planning", t.Cycle.Phase == DayPhase.Planning && sim.Hull == hull && sim.Compliance == compliance && hatch.OpenedDay != sim.Day);

        t.Use(door);
        t.Cycle.Choose(1);
        var confirm = t.Cycle.Current;
        Check("hatch: cracking it asks for a clear confirmation that lists the price",
            t.Cycle.Phase == DayPhase.Event && confirm.Title.Contains("CERTAIN") && confirm.Body.Contains("compliance -") && confirm.Body.Contains("hull -") && confirm.Options.Count == 2);
        TankSmokeTests.Answer(t, 1);
        Check("hatch: backing out at the confirmation loses nothing",
            t.Cycle.Phase == DayPhase.Planning && sim.Hull == hull && sim.Cold == cold && sim.Compliance == compliance && hatch.OpenedDay != sim.Day);

        t.Use(door);
        t.Cycle.Choose(1);
        t.Cycle.Choose(0);
        var outside = t.Cycle.Current;
        var shown = new System.Collections.Generic.List<string> { "approach", "confirm", outside.Title };
        t.Cycle.Choose(outside.Options.FindLastIndex(o => o.Enabled)); // the cautious answer: these checks must not change who is aboard
        shown.AddRange(TankSmokeTests.Answer(t));
        Check("hatch: turning the wheel pays the real price (compliance, hull, cold, Steward pressure)",
            sim.Compliance < compliance && sim.Hull < hull && sim.Cold > cold && sim.Story.Pressure > pressure && hatch.OpenedDay == sim.Day,
            $"compliance {compliance}->{sim.Compliance} hull {hull}->{sim.Hull} cold {cold}->{sim.Cold} pressure {pressure}->{sim.Story.Pressure}");
        Check("hatch: what is outside is filed in the dossier with A.E.G.I.S.'s version beside it",
            sim.Story.Has("hatch_opened") && sim.Story.Dossier.Count(r => r.Kind == "HATCH") == pages + 1 && sim.Story.Dossier.Last(r => r.Kind == "HATCH").Claim != "" && shown.Count >= 3,
            string.Join(" > ", shown));
        Check("hatch: opening it never traps the day (back in planning, END DAY still offered) and A.E.G.I.S. answers tomorrow",
            t.Cycle.Phase == DayPhase.Planning && t.Planning && sim.Story.Due.Any(d => d.id == "44-BREACH" && d.day == sim.Day + 1) && sim.Overnight.Contains("hatch"));

        t.Use(door);
        Check("hatch: once a day; the wheel refuses a second turn but listening and leaving still work",
            t.Cycle.Phase == DayPhase.Event && !t.Cycle.Current.Options[1].Enabled && t.Cycle.Current.Options[0].Enabled && t.Cycle.Current.Options[2].Enabled && hatch.Refusal != "");
        TankSmokeTests.Answer(t, 2);
        Check("hatch: stepping away closes the card", t.Cycle.Phase == DayPhase.Planning);
    }
}
