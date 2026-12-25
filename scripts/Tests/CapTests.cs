using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;
using IronCoffin.UI;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>Smoke part `cap20` (v0.32): twenty people aboard through the real scene, both Stewards on their feet as well. The nine who do not exist yet are
/// borrowed bodies with no lines of their own. A place each to arrive, eat, sleep and stand; every sheet still on the screen; a day played, saved and loaded.</summary>
public static class CapTests
{
    /// <summary>Nine strangers in somebody else's clothes, enough to make twenty with the ten who are written and the Commander.</summary>
    public static IEnumerable<CrewMember> Strangers()
    {
        string[] bodies = { "novak", "reyes", "tanaka", "volkova", "kessler", "okafor", "pereira", "brandt", "novak" };
        var zones = new[] { Zone.Command, Zone.Habitat, Zone.Engineering };
        for (int i = 0; i < CrewRoster.MaxAboard - 11; i++)
            yield return new CrewMember
            {
                Id = "extra" + (i + 1), Name = "Stranger " + (char)('A' + i), Role = "Unlisted", Gender = "-", Body = bodies[i], Trait = "New", Flaw = "Unknown", Belief = "Every life counts",
                Color = Colors.Gray, Idle = "waiting", Status = CrewStatus.Lax, Zone = zones[i % 3], Shift = i % 2 == 0 ? ShiftKind.Day : ShiftKind.Night,
            };
    }

    static TankScene _t;
    static void Go(float seconds) { for (float f = 0; f < seconds; f += 1f / 30f) _t._Process(1.0 / 30.0); }
    static List<CrewMember> People => _t.Crew.Where(c => c.IsHuman && !c.IsDead).ToList();
    static int Cells() => People.Select(c => c.GridPos).Distinct().Count();

    public static void Run(Main main)
    {
        CrewRoster.More = Strangers;
        try { Day(main); }
        finally { CrewRoster.More = null; }
    }

    static void Day(Main main)
    {
        main.StartScramble();
        var ship = main.Ship;
        foreach (var c in main.State.Crew) ship.Wake(c);
        for (float f = 0; f < 40f && main.State.Crew.Any(c => c.Status != CrewStatus.Boarded); f += 1f / 30f) ship._Process(1.0 / 30.0);
        Check("cap 20: nineteen people reach the drop hatch by themselves", main.State.Crew.Count == CrewRoster.MaxAboard - 1 && main.State.Crew.All(c => c.Status == CrewStatus.Boarded), string.Join(" ", main.State.Crew.Where(c => c.Status != CrewStatus.Boarded).Select(c => c.Id)));
        foreach (var c in main.State.Crew) c.Status = CrewStatus.Boarded;
        main.StartTank();
        _t = main.Tank;
        var s = _t.Sim;
        (_t.Cycle.StoryChance, _t.Cycle.BroadcastChance, s.ContactChance, _t.Cycle.WatchDelay) = (0f, 0f, 0f, 0.05f);
        s.Rations = s.Water = 200f; s.Pucks = 60f;
        Check("cap 20: twenty come aboard, each on a cell of their own", s.Living.Count() == CrewRoster.MaxAboard && Cells() == CrewRoster.MaxAboard, $"{s.Living.Count()} on {Cells()} cells");
        s.DiscoverStewards(); s.ActivateStewards();

        ToPlanning("the first");
        Panels();
        Whole();
        Night();
        Check("cap 20: at dawn everybody has a place to sleep, a bunk or a bedroll", s.Day == 2 && Cells() == CrewRoster.MaxAboard && People.All(c => c.Deck == 1), $"{Cells()} cells");
        ToPlanning("the second");
        Check("cap 20: rations, water and the audit are counted for twenty", s.FoodIssue >= 20f, $"{s.FoodIssue}");
        s.Story.Flags.Add("rig_spawn");
        Check("cap 20: the loaf grows for twenty", s.Lab.Crop >= 9f, $"{s.Lab.Crop}");
        var (outs, stays) = Ballot.Count(s);
        Check("cap 20: nineteen can vote", outs.Count + stays.Count == 19 && !Ballot.Tally(s).Contains('%'), Ballot.Tally(s));

        Check("cap 20: saved", SaveGame.Write(_t), SaveGame.LastError);
        string names = string.Join(",", People.Select(c => $"{c.Id}:{c.Zone}:{c.Health:0}").OrderBy(x => x));
        Check("cap 20: loaded with all twenty as they were", main.ContinueRun() && (_t = main.Tank) != null && string.Join(",", People.Select(c => $"{c.Id}:{c.Zone}:{c.Health:0}").OrderBy(x => x)) == names, SaveGame.LastError);
        SaveGame.Delete();
    }

    static void ToPlanning(string which)
    {
        if (_t.Aegis.AwaitingReply) _t.Aegis.Answer(OrderReply.Obey);
        _t.Cycle.CloseTerminal();
        Go(100f); // four to a car: twenty people need about a minute and a half to come up from Deck 3
        var strip = _t.GetChildren().OfType<BriefingPanel>().First();
        if (_t.Cycle.Phase == DayPhase.Briefing)
        {
            Check($"cap 20: {which} breakfast has a stool or a place to stand for everybody", Cells() == CrewRoster.MaxAboard, string.Join(" ", People.GroupBy(c => c.GridPos).Where(g => g.Count() > 1).Select(g => $"{g.Key}: {string.Join("+", g.Select(c => c.Id + (c.IsMoving ? "*" : "")))}")));
            Check($"cap 20: {which} breakfast fits beside the crew strip", Fits(strip), Where(strip));
        }
        while (_t.Cycle.Briefing.Current is { } line) _t.Cycle.Briefing.Answer(line, 0);
        _t.Cycle.EndBriefing();
        for (int i = 0; i < 20 && _t.Cycle.Phase == DayPhase.Event; i++) _t.Cycle.Choose(_t.Cycle.Current.Options.FindLastIndex(o => o.Enabled));
        Go(1f);
    }

    static IEnumerable<Control> Shown(Node n) => n.GetChildren().OfType<Control>().Where(c => c.IsVisibleInTree()).SelectMany(c => Shown(c).Prepend(c));
    /// <summary>Every key and line of an open panel lies on the screen.</summary>
    internal static bool Fits(CanvasLayer layer) => Off(layer) == null;
    static Control Off(CanvasLayer layer)
    {
        foreach (var root in layer.GetChildren().OfType<UiRoot>())
            foreach (var c in Shown(root).Where(c => c is Button or Label && !InScroll(c)))
            {
                var r = c.GetGlobalRect();
                if (r.Size.X > 1f && r.Size.Y > 1f && !new Rect2(Vector2.Zero, root.Size).Grow(2f).Encloses(r)) return c;
            }
        return null;
    }
    static bool InScroll(Control c) { for (Node p = c.GetParent(); p != null; p = p.GetParent()) if (p is ScrollContainer) return true; return false; }
    internal static string Where(CanvasLayer layer) => Off(layer) is { } c ? $"{c.GetType().Name} \"{(c as Button)?.Text ?? (c as Label)?.Text}\" at {c.GetGlobalRect()}" : "";

    static void Panels()
    {
        var hud = _t.GetChildren().OfType<TankHud>().First();
        var bar = hud.FindChildren("*", "PanelContainer", true, false).OfType<CrewBar>().Last(b => !b.IsQueuedForDeletion());
        Check("cap 20: the strip shows all twenty-two, inside the screen, every portrait big enough to hit", bar.Cards.Count() == 22 && bar.Pictures.Count == 22 && bar.GetGlobalRect().End.X <= bar.GetViewportRect().Size.X + 1f && bar.Scale.X * 48f >= 24f, $"{bar.Cards.Count()} cards, scale {bar.Scale.X:0.00}, {bar.GetGlobalRect()}");
        _t.CareOpen = true; Go(0.2f);
        var care = _t.GetChildren().OfType<CarePanel>().First();
        Check("cap 20: the care sheet has a row for everybody, on the screen", Fits(care), Where(care));
        _t.CareOpen = false; _t.ToggleDuty(); Go(0.2f);
        var duty = _t.GetChildren().OfType<DutyPanel>().First();
        Check("cap 20: so does the Duty Board", Fits(duty), Where(duty));
        _t.ToggleDuty(); Go(0.1f);
    }

    /// <summary>Everybody has something to do, and nobody is sent to the same seat.</summary>
    static void Whole()
    {
        var s = _t.Sim;
        var posts = s.Living.Where(c => c.Post != null).Select(c => c.Post.Value).ToList();
        Check("cap 20: nobody is given a seat that somebody else has", posts.Distinct().Count() == posts.Count, $"{posts.Count} posts, {posts.Distinct().Count()} seats");
    }

    static void Night()
    {
        int day = _t.Sim.Day; bool stuck = false; int most = 0;
        _t.EndDay();
        for (int i = 0; i < 60 * 30 * 10 && _t.Sim.Day == day; i++)
        {
            _t._Process(1.0 / 30.0);
            most = Mathf.Max(most, People.Concat(_t.Crew.Where(c => c.IsSteward)).Count(c => CrewLift.Caged(c)));
            if (_t.Cycle.Phase == DayPhase.Event) _t.Cycle.Choose(_t.Cycle.Current.Options.FindLastIndex(o => o.Enabled));
            else if (_t.Cycle.Phase == DayPhase.Action) _t.Cycle.CarryOn();
            else if (_t.Cycle.Phase == DayPhase.GameOver) { stuck = true; break; }
        }
        Check("cap 20: a whole day runs to the next morning, never more than four in the lift", !stuck && _t.Sim.Day == day + 1 && most <= 4, $"day {_t.Sim.Day}, {most} in the car, {_t.Cycle.Phase}");
    }
}
