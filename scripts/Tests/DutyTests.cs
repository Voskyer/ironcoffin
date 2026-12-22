using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>Zone work and the camera, checked through the real scene during planning, plus the parts of AutoDuty that need no scene.</summary>
public static class DutyTests
{
    /// <summary>Everybody off duty and the Stewards docked, for checks that post people one by one.</summary>
    public static void StandDown(TankScene t)
    {
        foreach (var c in t.Crew) { c.Zone = Zone.OffDuty; c.Forced = null; c.AssignedStation = null; c.Post = null; c.OnStation = false; }
        t.Replan();
    }

    static TankSim Quiet(int seed)
    {
        var s = new StoryRig(seed).Sim;
        s.Heat = 30f; s.Hull = 100f; s.Pucks = 10f; s.Rations = 60f; s.Water = 60f; s.Threat.Active = false;
        s.Promises.Clear();
        return s;
    }
    static CrewMember Who(TankSim s, string id) => s.Humans.First(c => c.Id == id);
    static string Post(CrewMember c) => c.AssignedStation ?? "";

    /// <summary>What AutoDuty decides, without a scene.</summary>
    public static void Pure()
    {
        var s = Quiet(501);
        Check("crew: nine people aboard, each with a zone, and the three new ones among them", s.Humans.Count == 9 && s.Humans.Select(c => c.Id).Distinct().Count() == 9
            && new[] { "pereira", "novak", "kessler" }.All(id => s.Humans.Any(c => c.Id == id)) && AutoDuty.WorkZones.All(z => s.Humans.Any(c => c.Zone == z)));
        Check("crew: nobody has an empty name, trait, flaw or belief, and no two beliefs are the same",
            s.Humans.All(c => new[] { c.Name, c.Role, c.Trait, c.Flaw, c.Belief, c.Idle }.All(x => x != null) && c.Belief.Length > 5) && s.Humans.Select(c => c.Belief).Distinct().Count() == 9);
        Check("duty: every zone post and rounds stop is a real place on that zone's deck", AutoDuty.WorkZones.All(z =>
            AutoDuty.Jobs[z].All(id => TankLayout.BuildStations().Any(st => st.Id == id && st.Deck == z.Deck())) && AutoDuty.Stops[z].All(p => TankLayout.BuildDecks()[z.Deck()].Walkable(p))));

        AutoDuty.Plan(s, 0);
        var reyes = Who(s, "reyes"); var novak = Who(s, "novak");
        Check("duty: with a cool core the engineer does her rounds instead of standing at it", Post(reyes) == "" && s.OnRounds(reyes, 0) && s.ActivityFor(reyes, 0) == Activity.Rounds);
        Check("duty: people take the post that is their trade", Post(Who(s, "okafor")) == "radar" && Post(Who(s, "brandt")) == "scope", $"okafor {Post(Who(s, "okafor"))}, brandt {Post(Who(s, "brandt"))}");
        s.Heat = 60f; AutoDuty.Plan(s, 0);
        Check("duty: a warm core gets its engineer; the off-shift stoker sleeps on", Post(reyes) == "reactor" && Post(novak) == "" && !novak.CalledOut);
        s.Heat = 84f; AutoDuty.Plan(s, 0);
        Check("duty: reactor crisis pulls the off-shift stoker out of bed, to core and coolant both", novak.CalledOut && new[] { Post(reyes), Post(novak) }.OrderBy(x => x).SequenceEqual(new[] { "coolant", "reactor" })
            && s.OnShift(novak, 0), $"reyes {Post(reyes)}, novak {Post(novak)}");
        s.Heat = 30f; AutoDuty.Plan(s, 0);
        Check("duty: crisis over, back to rounds and bed", Post(reyes) == "" && Post(novak) == "" && !novak.CalledOut);

        s.Promises.Add(new Promise { To = novak, Text = "the coolant loop manned", Rule = "station:coolant" });
        AutoDuty.Plan(s, 0);
        Check("duty: a promise to man a post is kept by the people in that zone", Post(reyes) == "coolant");
        s.Promises.Clear();

        s.Hull = 20f;
        for (int w = 0; w < 4; w++) { AutoDuty.Plan(s, w); if (s.Humans.Any(c => c.AssignedStation == "hullhatch")) s.Hull = -1f; }
        Check("duty: nobody ever goes near the forbidden hatch by themselves, however bad the hull is", s.Hull == 20f && AutoDuty.Jobs.Values.All(j => !j.Contains("hullhatch")));
        s.Hull = 100f;

        s.Rations = 10f; Who(s, "tanaka").Health = 40f; AutoDuty.Plan(s, 0);
        Check("duty: short stores man the kitchen, a hurt crewmate mans the medbay", s.Humans.Any(c => Post(c) == "replicator") && Post(Who(s, "tanaka")) == "medbay");
        s.Story.Locked.Add("medbay"); AutoDuty.Plan(s, 0);
        Check("duty: nobody is sent to a station a Steward has sealed", s.Humans.All(c => Post(c) != "medbay"));
        s.Story.Locked.Clear();
        Who(s, "okafor").Resentment = 90f; AutoDuty.Plan(s, 0);
        Check("duty: someone who hates you leaves the post to the next best", Post(Who(s, "okafor")) == "" && s.Humans.Any(c => Post(c) == "radar"));
        Who(s, "okafor").Resentment = 0f;
        s.SetSilentRunning(true); AutoDuty.Plan(s, 0);
        Check("duty: silent running empties the radar, the gun and the galley", s.Humans.All(c => Post(c) is not ("radar" or "scope" or "radio" or "replicator")));
        s.SetSilentRunning(false);

        var off = Who(s, "volkova"); off.Zone = Zone.OffDuty; off.Hygiene = 20f; off.Fatigue = 80f;
        AutoDuty.Plan(s, 0);
        var day = Enumerable.Range(0, 4).Select(w => { var a = s.ActivityFor(off, w); if (a == Activity.Showering) off.ShoweredToday = true; return a; }).ToList();
        Check("duty: an OFF-DUTY day is spent washing, sleeping and eating without being told", day.Contains(Activity.Showering) && day.Contains(Activity.Sleeping) && !day.Contains(Activity.Duty) && !day.Contains(Activity.Rounds), string.Join(",", day));
    }

    /// <summary>A week on the starting zones with nobody told anything: the tank should run itself, if not comfortably.</summary>
    public static void Week()
    {
        var r = new StoryRig(777);
        var s = r.Sim;
        s.StaffCount = id => s.Story.Locked.Contains(id) ? 0 : s.Living.Count(c => c.AssignedStation == id && s.OnShift(c, s.Watch));
        s.Rations = 24f; s.Pucks = 40f; s.Water = 80f; s.ContactChance = 0f; s.Heat = 35f;
        float hottest = 0f;
        for (int d = 0; d < 7 && !r.Over; d++) { r.Day(_ => OrderReply.Defy); hottest = Mathf.Max(hottest, s.Heat); s.Compliance = 60f; }
        Check("duty: seven days without a single station order keep the core below the red line and everyone alive", !r.Over && s.Living.Count() == 9 && hottest < 85f && s.Hull > 50f,
            $"alive {s.Living.Count()} hottest {hottest:0} rations {s.Rations:0.#} hull {s.Hull:0} stress {s.Living.Average(h => h.Stress):0} tired {s.Living.Average(h => h.Fatigue):0}");
    }

    /// <summary>Called during planning, with the Stewards awake or not. Leaves the zones as it found them.</summary>
    public static void InTank(TankScene t)
    {
        var was = t.Crew.Select(c => (c, c.Zone, c.Shift, c.Resentment)).ToList();
        foreach (var c in t.Crew) { c.Forced = null; c.Resentment = 0f; }
        float heat = t.Sim.Heat; t.Sim.Heat = 30f;
        var mates = t.Crew.Where(c => c.IsHuman && !c.IsCommander && !c.IsDead).ToList();
        var (a, b) = (mates[0], mates[1]);

        Check("zones: one call posts somebody, with no station named", t.SetZone(a, Zone.Engineering) && a.Zone == Zone.Engineering && a.Forced == null);
        t.SetZone(b, Zone.Command);
        Check("zones: SWAP trades two people at once", t.SwapZones(a, b) && a.Zone == Zone.Command && b.Zone == Zone.Engineering);
        t.SetDeck(1); t.Select(a);
        t.Click(Iso.ToScreen(new Vector2(6, 7)));
        Check("zones: pick a person, click a deck: posted to that deck's zone", a.Zone == Zone.Habitat, a.Zone.ToString());
        t.Click(Iso.ToScreen(new Vector2(t.StationById("dining").Access[0].X, t.StationById("dining").Access[0].Y)));
        Check("zones: clicking a living space means OFF DUTY", a.Zone == Zone.OffDuty, a.Zone.ToString());
        t.Select(null);

        foreach (var c in t.Crew) c.Zone = Zone.Engineering;
        t.Replan();
        t.SetZone(a, Zone.Engineering);
        for (int i = 0; i < 30 * 25; i++) t.Tick(1.0 / 30.0);
        Check("zones: people on rounds keep moving about their own deck", t.Crew.Where(c => c.IsHuman && !c.IsDead && t.Sim.OnRounds(c, 0)) is var walkers && walkers.Any() && walkers.All(c => c.Deck == 2));

        Check("orders: an emergency order can send someone to the hatch", t.Assign(a, t.StationById("hullhatch")) && a.Forced == "hullhatch" && a.AssignedStation == "hullhatch" && a.Zone == Zone.Engineering);
        t.Replan();
        Check("orders: auto-duty does not overrule it", a.AssignedStation == "hullhatch");
        t.StandDown(a);
        Check("orders: and it can be cancelled", a.Forced == null && a.AssignedStation != "hullhatch");
        t.DutyOpen = false; t.ToggleDuty();
        Check("zones: Z opens the Duty Board and closes the care sheet", t.DutyOpen && !t.CareOpen);
        t.ToggleDuty();

        t.Sim.Heat = heat;
        foreach (var (c, zone, shift, grudge) in was) { c.Zone = zone; c.Shift = shift; c.Resentment = grudge; c.Forced = null; }
        t.Replan();
    }

    public static void Camera(TankScene t)
    {
        int deck = t.CurrentDeck;
        Check("camera: starts closer than the old 1.12", DeckCamera.DefaultZoom >= 1.4f && Mathf.IsEqualApprox(t.View.Zoom, DeckCamera.DefaultZoom), $"{t.View.Zoom:0.00}");
        for (int i = 0; i < 60; i++) t.View.Step(-1);
        Check("camera: zooming out stops at the cap", t.View.Zoom == DeckCamera.MinZoom && DeckCamera.MinZoom >= 1.2f, $"{t.View.Zoom:0.00}");
        for (int i = 0; i < 90; i++) t.View.Step(1);
        Check("camera: zooming in stops at the cap", t.View.Zoom == DeckCamera.MaxZoom, $"{t.View.Zoom:0.00}");
        t.View.Zoom = 1.8372f;
        float set = t.View.Zoom;
        bool same = true;
        foreach (int d in new[] { 0, 1, 2, 1, 0, 2 }) { t.SetDeck(d); same &= t.View.Zoom == set; }
        foreach (bool back in new[] { false, true, false })
        {
            t._UnhandledInput(new InputEventKey { Pressed = true, PhysicalKeycode = Key.Tab, ShiftPressed = back });
            same &= t.View.Zoom == set;
        }
        foreach (var key in new[] { Key.Key1, Key.Key2, Key.Key3 })
        {
            t._UnhandledInput(new InputEventKey { Pressed = true, PhysicalKeycode = key });
            same &= t.View.Zoom == set;
        }
        Check("camera: 1/2/3, Tab and Shift+Tab keep the exact zoom on every deck", same, $"{t.View.Zoom} vs {set}");
        for (int i = 0; i < 400; i++) t.View.Pan(Vector2.Right, 0.1f);
        float far = t.View.Node.Position.X;
        for (int i = 0; i < 400; i++) t.View.Pan(Vector2.Right, 0.1f);
        Check("camera: panning stops at the edge of the deck", t.View.Node.Position.X == far && far < 1200f, $"{far:0}");
        t.View.Zoom = DeckCamera.DefaultZoom;
        t.View.Frame(t.Decks[deck], talk: false, recentre: true);
        t.SetDeck(deck);
    }
}
