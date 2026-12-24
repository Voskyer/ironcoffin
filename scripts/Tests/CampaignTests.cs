using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;
using IronCoffin.UI;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>The campaign (v0.17): Mission 1 through the real scene with nobody near the galley until the next course is set, the first meal, then
/// ordinary days; ambush shots, blind sectors, escalation, halt events, the Small Mercy's fates, codex pages and the field manual.</summary>
public static class CampaignTests
{
    const double Dt = 1.0 / 30.0;

    public static void Pure() { Shots(); Blind(); Climbing(); Cards(); Mercy(); Pages(); Proof(); }

    static StoryRig Rig(int seed, string mission = "relay_mast")
    {
        var r = new StoryRig(seed);
        r.Sim.ContactChance = 0f; r.Cycle.StoryChance = 0f;
        r.Sim.March.RunSeed = seed;
        r.Sim.GiveMission(mission);
        r.Sim.StaffCount = _ => 1;
        return r;
    }

    /// <summary>Every weapon fires from some ambush, pays its own price, is written in the log, and both ways it can go say something.</summary>
    static void Shots()
    {
        var bad = new List<string>();
        var guns = new HashSet<string>();
        int hits = 0, misses = 0;
        foreach (var e in RouteData.Encounters)
            for (int i = 0; i < e.Options.Count; i++)
            {
                var o = e.Options[i];
                if (o.Gun == "") continue;
                guns.Add(o.Gun);
                bool hit = false, miss = false;
                for (int seed = 0; seed < 40 && !(hit && miss); seed++)
                {
                    var s = Rig(seed).Sim;
                    s.Shells = 6f; s.Ammo = 9f;
                    if (seed % 2 == 0) s.StaffCount = _ => 0; // the crew have to run for it
                    // the same steps as in the game: the card says TO THE GUNS, the station does the rest
                    s.SpawnContact(e.Foe, e.FoeRange, e.Id);
                    s.Threat.Bearing = o.Gun == "mgbelly" ? 200f : 90f;
                    if (o.Gun is "cannon2" or "mgbelly") s.StaffCount = id => id == o.Gun ? 1 : 0;
                    string key = o.Gun switch { "cannon2" => "cannon", "mgbelly" => "bolters", _ => o.Gun };
                    if (s.WhyNot(key) is { Length: > 0 } why) { bad.Add($"{e.Id}/{o.Gun}: {why}"); break; }
                    float shells = s.Shells, ammo = s.Ammo;
                    s.Trigger(key);
                    var shot = s.Gunlog.Shots.LastOrDefault();
                    if (shot == null || shot.Weapon != o.Gun || !s.Sights.Report.StartsWith(s.Fill(shot.Hit ? o.Text : o.MissText))) { bad.Add($"{e.Id}/{o.Gun}: not logged or wrong words"); break; }
                    if (GunTable.N(o.Gun, "shells") + GunTable.N(o.Gun, "ammo") <= 0f || shot.Shells != GunTable.N(o.Gun, "shells") || shot.Ammo != GunTable.N(o.Gun, "ammo")) bad.Add($"{e.Id}/{o.Gun}: wrong price");
                    if (shot.AfterAction == "") bad.Add($"{e.Id}: no after-action line");
                    if (shot.Hit) hit = true; else miss = true;
                }
                if (hit) hits++; else bad.Add($"{e.Id}/{o.Gun}: never hits");
                if (miss) misses++;
            }
        string[] all = { "cannon", "cannon2", "salvo", "mortar", "mines", "bolters", "mgbelly", "torpedo" };
        Check("ambush: all eight ways of shooting are used, at their own price, and every shot is in the gunnery log", bad.Count == 0 && all.All(guns.Contains) && hits > 0 && misses >= hits / 2, $"{hits} shots, {misses} seen to miss. {string.Join("; ", bad.Take(4))}");
        var dry = Rig(3).Sim;
        dry.Shells = 0f; dry.Ammo = 0f;
        Check("ambush: with empty racks every gun is shut and there is still a way out", RouteData.Encounters.Where(e => e.Foe != "").All(e => { bool out_ = dry.EncounterCard(e).Options[^1].Enabled; dry.SpawnContact(e.Foe, e.FoeRange, e.Id); return TankSim.FireKeys.All(k => dry.WhyNot(k) != "") && out_; }));
        Check("ambush: no card offers a weapon; one option goes to the guns, the rest are ways round", RouteData.Encounters.Where(e => e.Foe != "").All(e => { var c = Rig(4).Sim.EncounterCard(e); return c.Options.Count(o => o.Label == RouteData.Line("fight")) == 1 && c.Options.All(o => !o.Label.Contains("FIRE") && !o.Label.Contains("SHELL")); }));
        Check("ambush: eight or more new ones, fifteen or more new strange things, ten or more halts", RouteData.Encounters.Count(e => e.Kind == "enemy" && e.Options.Any(o => o.Gun != "")) >= 8 && RouteData.Encounters.Count(e => e.File.Contains("intrigue") && e.Kind == "anomaly") >= 15 && RouteData.HaltEvents.Count >= 10,
            $"{RouteData.Encounters.Count} on the road, {RouteData.HaltEvents.Count} at halts");
        var big = Rig(5).Sim;
        big.Threat.Active = true; big.Threat.Kind = "HUNTER-KILLER"; big.Sights.Ping(); float plain = big.HitChance;
        big.Threat.Kind = "SIEGE WALKER"; float tall = big.HitChance;
        big.Threat.Kind = "BOARDING SWARM"; float small = big.HitChance;
        Check("ambush: a siege walker is easier to hit than a hunter, a swarm harder", tall >= plain && plain > small, $"{tall:0.00} {plain:0.00} {small:0.00}");
    }

    static void Blind()
    {
        var s = Rig(11, "blind_zone").Sim;
        s.March.Used.Add("tar_maw"); // under the tar (v0.30): until then she is still on the shelf
        int dark = 0, changes = 0;
        bool last = false;
        for (int d = 1; d <= 50; d++) for (int w = 0; w < 4; w++) { s.Day = d; s.Watch = w; if (s.RadarJammed) dark++; if (s.RadarJammed != last) changes++; last = s.RadarJammed; if (s.RadarJammed && s.RadarOnline) dark = -999; }
        var clear = Rig(11).Sim;
        Check("blind zone: the radar comes and goes there, manned or not, and nowhere else", dark is > 50 and < 130 && changes > 40 && !clear.RadarJammed && clear.RadarOnline, $"{dark} of 200 watches dark, {changes} changes");
        float before = s.Story.Pressure;
        s.March.Take(s.March.Map.Shortest); s.Commit(); s.MissionMorning();
        Check("blind zone: the Stewards push harder on that road, and signals contradict the order", s.Story.Pressure > before && RadioData.All.Count(t => t.Requires.Contains("mission:blind_zone")) >= 1 && StoryData.Events.Count(e => e.Requires.Contains("mission:blind_zone") && e.Requires.Contains("stewards_awake")) >= 2);
    }

    static void Climbing()
    {
        var r = Rig(4, "long_patrol");
        var m = r.Sim.March;
        var order = new List<string>();
        float risk = m.RiskFactor, wear = m.WearFactor;
        foreach (var done in RouteData.Missions.Where(x => !x.Repeat)) m.Done.Add(done.Id); // the whole descent is behind her
        for (int i = 0; i < 9; i++) { order.Add(m.Following); m.Done.Add(m.Following); }
        r.Sim.GiveMission(m.Following);
        Check("sector operations: patrol, salvage and interception take turns, and every one done makes the next harder, up to a limit", order.Distinct().Count() == 3 && order[0] == order[3] && m.RiskFactor > risk && m.WearFactor > wear && m.ExtraStress > 0f && m.Escalated == RouteData.Escalation("cap"),
            $"{string.Join(" ", order.Take(3))}; risk x{m.RiskFactor:0.00} wear x{m.WearFactor:0.00}");
    }

    /// <summary>Every option of every campaign card can be pressed once its own tests hold, and says something.</summary>
    static void Cards()
    {
        var bad = new List<string>();
        int n = 0;
        foreach (var e in RouteData.HaltEvents)
            for (int i = 0; i < e.Options.Count; i++, n++)
            {
                var s = Stocked(20 + i);
                var card = s.EncounterCard(e);
                if (card.Voices.Count < 1) bad.Add($"{e.Id}: nobody speaks");
                if (!card.Options[i].Enabled || card.Options[i].Apply() == "") bad.Add($"{e.Id}: option {i + 1}");
            }
        foreach (var e in StoryData.Events.Where(e => e.File.Contains("ally") || e.File.Contains("campaign")))
            for (int i = 0; i < e.Options.Count; i++, n++)
            {
                var s = Stocked(20 + i);
                var card = StoryData.Card(s, e);
                if (!card.Options[i].Enabled || card.Options[i].Apply() == "") bad.Add($"{e.Id}: option {i + 1}");
                if (e.Options[i].Next != "" && card.Then == null) bad.Add($"{e.Id}: leads nowhere");
            }
        Check("campaign: every option at a halt, with the Small Mercy and in the Blind Zone works", bad.Count == 0, $"{n} options. {string.Join("; ", bad.Take(4))}");
    }

    static TankSim Stocked(int seed)
    {
        var s = Rig(seed).Sim;
        s.Ammo = 9f; s.Shells = 6f; s.SpareParts = 3f; s.Medkits = 3f; s.Rations = 30f; s.Water = 30f; s.Coolant = 50f; s.Tapes = 3f;
        return s;
    }

    /// <summary>From the first ping to each of the four fates, day by day, only by what the Commander chooses.</summary>
    static void Mercy()
    {
        string Fate(int seed, OrderReply order, params string[] wants)
        {
            var r = new StoryRig(seed);
            var s = r.Sim;
            s.ContactChance = 0f; r.Cycle.StoryChance = 0f; r.Cycle.BroadcastChance = 0f;
            int Pick(GameEvent c) { int i = c.Options.FindIndex(o => o.Enabled && wants.Any(o.Label.StartsWith)); return i >= 0 ? i : c.Options.FindIndex(o => o.Enabled); }
            r.Morning(_ => OrderReply.Defer);
            s.GiveMission("live_fire");
            s.Raise("ping_unknown");
            for (int d = 0; d < 34 && !r.Over; d++)
            {
                s.Hull = 95f; s.Heat = 30f; s.Shells = 6f; s.Rations = 40f; s.Water = 40f; s.Medkits = 3f; s.SpareParts = 3f; s.March.Underway = false;
                foreach (var c in s.Living) { c.Health = 100f; c.Stress = 20f; }
                r.Night(c => Pick(c));
                if (!r.Over) r.Morning(o => o.Id == "41-MERCY" ? order : OrderReply.Defy);
            }
            return string.Join(" ", new[] { "ally_met", "ally_free", "ally_convoy", "ally_turned", "ally_lost", "ally_killed", "mercy_down", "mercy_kept" }.Where(s.Story.Has));
        }
        const string Shell = "SHELL THE GROUND";
        string free = Fate(61, OrderReply.Defy, Shell, "TELL THEM TO GO"), with = Fate(62, OrderReply.Defy, Shell, "ASK THEM TO WALK"), back = Fate(63, OrderReply.Defy, Shell, "TELL THEM TO OBEY"),
            left = Fate(64, OrderReply.Defy, "STAY ON THE ROAD"), shot = Fate(65, OrderReply.Obey, Shell, "FIRE");
        Check("the Small Mercy: met after the test, and saved, taken along, handed back, left or shot, as the Commander decides", free == "ally_met ally_free" && with == "ally_met ally_convoy" && back == "ally_met ally_turned" && left == "ally_met ally_lost" && shot == "ally_met ally_lost ally_killed",
            string.Join(" | ", free, with, back, left, shot));
        string kept = Fate(66, OrderReply.Defy, "TURN ROUND"), west = Fate(67, OrderReply.Defy, "TURN ROUND", "OPEN THE HATCH", "GIVE THEM WHAT"), shut = Fate(68, OrderReply.Defy, "TURN ROUND", "NOBODY LEAVES");
        Check("the Small Mercy: or the Commander goes to her, and what is left of her crew is kept aboard, sent west, or never fetched",
            kept == "ally_met mercy_down mercy_kept" && west == "ally_met ally_free mercy_down" && shut == "ally_met ally_lost mercy_down", string.Join(" | ", kept, west, shut));
    }

    static void Pages()
    {
        var s = Rig(70).Sim;
        int first = Lore.Open(s).Count;
        Lore.Unlock(s);
        bool none = Lore.Open(s).Count == first && Lore.Pages.Count(Lore.Earned) >= 10;
        s.Story.Flags.Add("ally_met"); s.Story.Flags.Add("proof_dump");
        Lore.Unlock(s);
        bool two = Lore.Open(s).Count == first + 2;
        s.Story.Flags.Remove("proof_dump");
        Lore.Unlock(s);
        Check("codex: pages open as things are found out, and stay open", none && two && Lore.Open(s).Count == first + 2, $"{first} at the start, {Lore.Pages.Count(Lore.Earned)} to earn");
        var g = new Guide();
        var fresh = new StoryRig(71).Sim;
        fresh.GiveMission("live_fire"); fresh.HoldStations(); fresh.March.Take(fresh.March.Map.Shortest);
        void Wait(float t, bool covered = false) { for (int i = 0; i < t * 10; i++) g.Tick(fresh, DayPhase.Planning, covered, 0.1f); }
        Wait(3f, true);
        bool polite = g.Now == null;
        Wait(3f);
        string one = g.Now?.Id;
        g.Close(fresh); Wait(3f);
        string then = g.Now?.Id ?? "";
        g.Shut(fresh); Wait(5f);
        Check("field manual: one page at a time, never over a sheet, each once, and NO MORE OF THESE means it", polite && one == "posts" && then == "walk" && g.Now == null && fresh.Story.Has("guide_off") && fresh.Story.Has("guide_posts"), $"{one}, {then}");
    }

    /// <summary>The proof-reader itself notices the mistakes it is there for.</summary>
    static void Proof()
    {
        Check("data: a choice that asks for two things at once is caught", DataCheck.Clash(new[] { "a", "!a" }) != null && DataCheck.Clash(new[] { "shells>=3", "shells<2" }) != null && DataCheck.Clash(new[] { "mission:live_fire", "mission:blind_zone" }) != null
            && DataCheck.Clash(new[] { "shells>=1", "shells<2", "a", "!b", "alive:okafor" }) == null);
    }

    // ---------- Mission 1 through the real scene ----------
    static readonly Activity[] AtHome = { Activity.Eating, Activity.Sleeping, Activity.Showering, Activity.Downtime };

    static bool AtHomeNow(TankScene t) => t.Crew.Any(c => c.IsHuman && !c.IsDead && (AtHome.Contains(c.Activity) || new string[] { c.AssignedStation, c.Forced }.Any((string id) => id != null && (id == "replicator" || t.StationById(id)?.Living == true))));

    public static void Run(Main main)
    {
        bool rested = false, attacked = false, held = true, saved = false;
        int runs = 0, days = 0, ranges = 0;
        bool crowd = false;
        var halts = new List<int>();
        for (int go = 0; go < 3; go++)
        {
            App.FemaleHale = go == 0; // the first road is walked by the other Hale
            var t = MissionTests.Board(main);
            var s = t.Sim;
            t.Cycle.WatchDelay = 0.4f; // long enough to walk somewhere they should not
            t.Opening.Skip();
            t.TakeRoad(go != 1);
            t.CommitRoad();
            int stops = 0;
            bool range = false;
            for (int i = 0; i < 60000 && !s.MustPlot; i++)
            {
                if (t.Planning) { held &= s.AtStations; t.ToggleCare(); held &= !t.CareOpen; t.EndDay(); }
                t.Tick(Dt);
                rested |= AtHomeNow(t);
                attacked |= s.Threat.Active;
                held &= t.Planning || Gunner.Running(t.Cycle);
                if (t.Cycle.Phase == DayPhase.Action)
                {
                    crowd |= !s.Alone && s.March.Done.Count == 0;
                    foreach (var tx in t.Radio.OnAir) if (!tx.Alone) crowd = true;
                    foreach (var f in t.Scope.Visible()) if (!f.Target && !f.What.Alone) crowd = true;
                    if (s.OnRange) { range = true; Gunner.Fight(s, t.Cycle, t.Scope); } else stops++;
                    t.CarryOn();
                }
                if (t.Cycle.Phase != DayPhase.Event) continue;
                attacked |= t.Cycle.Current.Kind == "ambush";
                var card = t.Cycle.Current;
                t.Cycle.Choose(card.Kind == "target" ? card.Options.FindIndex(o => o.Enabled) : card.Options.FindLastIndex(o => o.Enabled));
            }
            for (int i = 0; i < 400 && !t.Planning; i++) { t.Tick(Dt); t.CarryOn(); if (t.Cycle.Phase == DayPhase.Event) t.Cycle.Choose(t.Cycle.Current.Options.FindIndex(o => o.Enabled)); }
            rested |= AtHomeNow(t);
            days = Math.Max(days, s.Day);
            halts.Add(stops); // the halts and the range itself
            if (range) ranges++;
            if (s.MustPlot && s.March.MissionId == "relay_mast" && s.Story.Has("ally_met")) runs++;
            if (go > 0) continue;
            Check("mission 1: straight after the shot comes the unknown ping, then the Small Mercy, then split orders, then the map", t.Planning && s.MustPlot && t.RouteOpen && s.Story.Has("ally_met") && s.Story.Has("clue_far_ortho") && s.Story.Dossier.Any(d => d.Id == "mission_relay_mast"));
            t.ToggleRoute();
            t.EndDay();
            bool refused = t.Planning && t.RouteOpen && !t.Cycle.ExecuteShift();
            bool wrote = SaveGame.Write(t) && main.ContinueRun();
            var back = main.Tank;
            saved = wrote && back != t && back.Sim.MustPlot && back.RouteOpen && back.Planning;
            Check("mission 1: the day cannot go on, and nobody eats, until that course is set; a save there comes back the same", refused && saved);
            Supper(main);
        }
        Check("mission 1: from the dispatch to the new course nobody eats, sleeps, washes or rests, on any road", !rested && held && runs == 3, $"{runs} of 3 runs, up to day {days}");
        Check("mission 1: one day, from the dispatch to the shot, with three or four stops, on any road", days == 1 && ranges == 3 && halts.All(h => h + 1 is 3 or 4), $"day {days}, stops {string.Join(" ", halts.Select(h => h + 1))}, range reached {ranges} times");
        Check("mission 1: nobody else is out there: no voice on the radio, no living soul in the scope, until the unknown ping", !crowd);
        Check("mission 1: no ambush and no contact on the way or at the range", !attacked);
        Haul(main);
        SaveGame.Delete();
    }

    /// <summary>A sensible Commander plays on through the real scene from the first supper: fair plates, three showers, two rests, cards answered with
    /// an eye on the hull. The crew find their own posts. Missions 1 to 3 have to be survivable.</summary>
    static void Haul(Main main)
    {
        const int Runs = 3;
        var told = new List<string>();
        int through = 0;
        int? dice = TankSim.FixedSeed;
        for (int go = 0; go < Runs; go++)
        {
            TankSim.FixedSeed = 900 + go;
            var t = MissionTests.Board(main);
            var s = t.Sim;
            t.Cycle.WatchDelay = 0f;
            t.SkipMercy = run => { var r = new IronCoffin.Mercy.MercyResult { With = run.Result.With }; r.Saved.UnionWith(new[] { "hask", "renn", "goat" }); return r; }; // a middling ninety seconds, not played here
            s.Shells += 2f; s.Ammo += 6f; s.Rations += 6f; s.Water += 8f; s.Coolant += 10f; s.SpareParts += 1f; // two armfuls from the ship
            t.Opening.Skip();
            for (int i = 0; i < 90000 && s.March.Done.Count < 3 && s.Day < 26 && t.Cycle.Phase != DayPhase.GameOver; i++)
            {
                switch (t.Cycle.Phase)
                {
                    case DayPhase.Morning: if (t.Aegis.AwaitingReply) t.Aegis.Answer(s.Day % 2 == 0 ? OrderReply.Obey : OrderReply.Defy); t.Cycle.CloseTerminal(); break;
                    case DayPhase.Briefing: while (t.Cycle.Briefing.Current is { } line) t.Cycle.Briefing.Answer(line, 0); t.Cycle.EndBriefing(); break;
                    case DayPhase.Event: t.Cycle.Choose(Careful(s, t.Cycle.Current)); break;
                    case DayPhase.Action:
                        Gunner.Fight(s, t.Cycle, t.Scope, s.OnRange ? 0f : 1f);
                        if (t.Cycle.Phase == DayPhase.Action && !t.Cycle.CarryOn()) t.Tick(0.1); break;
                    case DayPhase.Planning or DayPhase.Opening when s.March.HasMission && !s.March.Underway && !s.March.OnTarget:
                        if (!t.RouteOpen) t.ToggleRoute();
                        t.TakeRoad(true); t.CommitRoad(); break;
                    case DayPhase.Planning:
                        if (s.SilentRunning) s.SetSilentRunning(false); // a new day: lights back on, and walk
                        if (!s.AtStations)
                        {
                            var tired = s.Living.OrderByDescending(c => c.Stress + c.Fatigue).ToList();
                            foreach (var c in tired.Take(2)) s.SetCare(CareKind.Rest, c, false);
                            foreach (var c in tired.Skip(2).OrderBy(c => c.Hygiene).Take(3)) s.SetCare(CareKind.Shower, c, false);
                            if (s.Hull < 60f) t.Assign(t.Crew.First(c => c.Id == "novak"), t.StationById("hullhatch"));
                            if (s.Living.OrderBy(c => c.Health).First() is { Health: < 80f } hurt) s.SetCare(CareKind.Med, hurt, false);
                        }
                        t.EndDay(); break;
                    default: t.Tick(0.1); break;
                }
            }
            if (s.March.Done.Count >= 3 && s.Living.Count() >= 8) through++; // v0.30: below Mission 3 the road is meant to wear her down (the soak measures that)
            told.Add($"day {s.Day}, {s.March.Done.Count} missions, crew {s.Living.Count()}, hull {s.Hull:0}, shells {s.Shells:0}, coolant {s.Coolant:0}, food {s.Rations:0}+{s.Pucks:0}, water {s.Water:0}, stress {s.Living.Select(c => c.Stress).DefaultIfEmpty(0f).Average():0}, health {s.Living.Select(c => c.Health).DefaultIfEmpty(0f).Min():0}");
        }
        TankSim.FixedSeed = dice;
        Check("campaign: a sensible Commander brings the crew through missions 1 to 3, the tar included, and on to the way down", through >= 2, $"{through} of {Runs}. {string.Join(" / ", told)}");
    }

    static int Careful(TankSim s, GameEvent c)
    {
        if (c.Options[^1].Label != "PUSH ON") return c.Options.FindIndex(o => o.Enabled);
        string[] want = { s.Hull < 60f ? "PATCH" : "-", s.Water < 30f ? "FILL" : "-", s.Heat > 75f ? "LET THE CORE" : "-", "PUSH ON" };
        return want.Select(w => c.Options.FindIndex(o => o.Enabled && o.Label.StartsWith(w))).First(i => i >= 0);
    }

    static void Supper(Main main)
    {
        var t = main.Tank;
        var s = t.Sim;
        t.TakeRoad(true);
        bool set = t.CommitRoad();
        for (int i = 0; i < 900; i++) t.Tick(Dt);
        var people = t.Crew.Where(c => c.IsHuman && !c.IsDead).ToList();
        var topics = t.Cycle.Briefing.Lines.Select(l => l.Topic).ToList();
        Check("stand-down: with the course set everybody comes to the table for the first meal and talks about the day", set && !s.AtStations && s.StandingDown && t.Cycle.Phase == DayPhase.Briefing && people.All(c => c.Deck == 1 && c.Activity == Activity.Eating)
            && topics.Count > 0 && topics.All(x => x is "first_meal" or "mission_over" or "ally" or "graveyard") && topics.Distinct().Count() >= 2, string.Join(" ", topics));
        while (t.Cycle.Briefing.Current is { } line) t.Cycle.Briefing.Answer(line, 0);
        int km = s.March.Km, day = s.Day;
        t.Cycle.EndBriefing();
        bool slept = false, worked = false, dressed = people.Any(c => c.Uniform);
        for (int i = 0; i < 20000 && Gunner.Running(t.Cycle); i++)
        {
            t.Tick(Dt);
            t.CarryOn();
            dressed |= s.Day == day && people.Any(c => c.Uniform);
            slept |= people.Count(c => c.Activity == Activity.Sleeping) == people.Count;
            worked |= people.Any(c => c.Activity == Activity.Duty);
            if (t.Cycle.Phase == DayPhase.Event) t.Cycle.Choose(t.Cycle.Current.Options.FindLastIndex(o => o.Enabled));
        }
        Check("stand-down: they rest, everybody sleeps, the hull stands still, and the night ends at a morning terminal", slept && !worked && s.March.Km == km && !s.StandingDown && t.Cycle.Phase == DayPhase.Morning && s.Day == day + 1);
        LookTests.FirstMorning(main, dressed);
        if (t.Aegis.AwaitingReply) t.Aegis.Answer(OrderReply.Obey);
        t.Cycle.CloseTerminal();
        bool breakfast = t.Cycle.Phase == DayPhase.Briefing;
        while (t.Cycle.Briefing.Current is { } line) t.Cycle.Briefing.Answer(line, 0);
        t.Cycle.EndBriefing();
        Check("ordinary days: from then on terminal, breakfast, care sheet and planning, with the hull on its way", breakfast && t.Planning && t.CareOpen && !s.AtStations && s.March.Underway);
    }
}
