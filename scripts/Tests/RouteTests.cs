using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Audio;
using IronCoffin.Core;
using IronCoffin.Phase2;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>Checks without a scene (v0.15): sector maps over many seeds, halts, Mission 1 from the order to the shot, encounters, the crew's
/// say, the walking clock, what each deck sounds like, and the intercom.</summary>
public static class RouteTests
{
    public static void Run() { Maps(); Halts(); March(); Range(); Encounters(); Say(); Walking(); Sound(); Pipe(); }

    static void Maps()
    {
        var bad = new List<string>();
        int maps = 0, choices = 0;
        foreach (var m in RouteData.Missions)
            for (int seed = 0; seed < 150; seed++)
            {
                maps++;
                var map = RouteMap.Build(seed, m.Columns, "A", "B");
                var roads = map.Roads(0);
                void Bad(string why) => bad.Add($"{m.Id}/{seed}: {why}");
                if (map.Nodes.Select(n => n.Name).Distinct().Count() != map.Nodes.Count) Bad("two places share a name");
                if (map.Nodes.Any(n => n != map.Target && !map.From(n.Id).Any())) Bad("a dead end");
                if (map.Nodes.Any(n => n != map.Start && map.Legs.All(l => l.To != n.Id))) Bad("a place nobody can reach");
                if (map.Legs.Any(l => l.Km is < 11 or > 30 || l.Watches is < 1 or > RouteMap.Stretch || map.Node(l.To).Column != map.Node(l.From).Column + 1)) Bad("a leg out of bounds");
                if (map.Legs.Select(l => (l.From, l.To)).Distinct().Count() != map.Legs.Count) Bad("the same road twice");
                if (map.Nodes.Any(n => map.From(n.Id).Select(l => l.Ground).Distinct().Count() != map.From(n.Id).Count())) Bad("two roads out of one place cross the same ground");
                if (map.Legs.Any(a => map.Legs.Any(b => map.Node(a.From).Column == map.Node(b.From).Column && map.Node(a.From).Lane < map.Node(b.From).Lane && map.Node(a.To).Lane > map.Node(b.To).Lane))) Bad("roads cross");
                if (roads.Any(r => !map.Complete(r)) || roads.Count < 3) Bad("fewer than three roads");
                if (map.Sum(map.Shortest(0)).Watches > roads.Min(r => map.Sum(r).Watches)) Bad("the shortest road is not the shortest");
                if (map.Sum(map.Safest(0)).Risk > roads.Min(r => map.Sum(r).Risk) + 0.0001f) Bad("the safest road is not the safest");
                choices += roads.Count;
            }
        Check("route: every sector map is sound: no dead ends, no crossings, at least three roads, honest SAFEST and SHORTEST", bad.Count == 0, $"{maps} maps, {choices / maps} roads each. {string.Join("; ", bad.Take(4))}");
        string Print(RouteMap m) => string.Join("|", m.Nodes.Select(n => n.Name + n.X)) + string.Join("|", m.Legs);
        Check("route: the same seed draws the same map, another seed another one", Print(RouteMap.Build(5, 3, "A", "B")) == Print(RouteMap.Build(5, 3, "A", "B")) && Print(RouteMap.Build(5, 3, "A", "B")) != Print(RouteMap.Build(6, 3, "A", "B")));
        Check("route: ground differs in pace, danger and difficulty", RouteData.Terrains.Select(t => t.RiskWord).Distinct().Count() >= 3 && RouteData.Terrains.Select(t => t.Difficulty).Distinct().Count() >= 3 && RouteData.Terrains.Any(t => t.Rad), string.Join(", ", RouteData.Terrains.Select(t => $"{t.Id} {t.Difficulty} {t.RiskWord}")));
    }

    static void Halts()
    {
        int longRoads = 0, shortRoads = 0;
        bool held = true;
        for (int seed = 0; seed < 150; seed++)
        {
            var map = RouteMap.Build(seed, 2 + seed % 2, "A", "B");
            foreach (var road in map.Roads(0))
            {
                var must = map.MustHalt(road);
                int since = 0;
                for (int i = 0; i + 1 < road.Count; i++) { if (must.Contains(road[i])) since = 0; since += map.Leg(road[i], road[i + 1]).Watches; if (since > RouteMap.Stretch) held = false; }
                if (map.Sum(road).Watches > RouteMap.Stretch) { longRoads++; if (must.Count == 0) held = false; } else { shortRoads++; if (must.Count > 0) held = false; }
            }
        }
        Check("halts: a road longer than one stretch always has the stops it needs, a short one none", held && longRoads > 0 && shortRoads > 0, $"{longRoads} long, {shortRoads} short");
        var rig = Rig(41);
        var m = rig.Sim.March;
        m.Take(m.Map.Safest);
        int need = m.Must.FirstOrDefault(-1), extra = m.Plan.Skip(1).FirstOrDefault(n => m.Map.Node(n).CanHalt && !m.Must.Contains(n), -1);
        bool kept = need < 0 || !m.ToggleHalt(need) && m.Halts.Contains(need);
        bool added = extra < 0 || m.ToggleHalt(extra) && m.Halts.Contains(extra) && m.ToggleHalt(extra) && !m.Halts.Contains(extra);
        Check("halts: a required stop cannot be struck off, an extra one can be added and dropped", kept && added && (need >= 0 || extra >= 0));
    }

    /// <summary>A scene-less run with Mission 1 given and nothing else going on.</summary>
    static StoryRig Rig(int seed, float contacts = 0f)
    {
        var r = new StoryRig(seed);
        r.Sim.ContactChance = contacts;
        r.Cycle.StoryChance = 0f;
        r.Sim.March.RunSeed = seed;
        r.Sim.GiveMission("live_fire");
        r.Sim.StaffCount = id => id is "reactor" or "radar" or "scope" or "replicator" or "cannon" or "cannon2" or "wartable" ? 1 : 0;
        return r;
    }

    static OrderReply Obey(Directive d) => OrderReply.Obey;

    /// <summary>Walk a mission to its end, pushing on at every halt. Returns the kinds of card met.</summary>
    static List<string> Walk(StoryRig r, Func<GameEvent, int> pick = null, int days = 9)
    {
        var kinds = new List<string>();
        int before = r.Sim.March.Done.Count;
        for (int d = 0; d < days && r.Sim.March.Done.Count == before && !r.Over; d++)
        {
            r.Sim.Hull = Mathf.Max(r.Sim.Hull, 80f);
            r.Morning(Obey);
            if (!r.Sim.March.Underway && r.Sim.March.Complete) r.Sim.Commit();
            r.Night(c => { kinds.Add(c.Kind); return pick?.Invoke(c) is int p and >= 0 ? p : c.Kind == "target" ? 0 : c.Options.FindLastIndex(o => o.Enabled); });
        }
        return kinds;
    }

    static void March()
    {
        var r = Rig(3);
        var s = r.Sim;
        var m = s.March;
        Check("mission 1: the order arrives with its proof shell, a map and no road", m.Mission.Id == "live_fire" && m.Map != null && !m.Complete && !m.Underway && s.Story.Dossier.Any(d => d.Id == "mission_live_fire") && !s.Commit());
        float stress = s.Living.Average(c => c.Stress), trust = r.Who("okafor").Trust;
        foreach (var c in s.Living) c.Stress = 40f;
        s.Steel();
        float after = s.Living.Average(c => c.Stress);
        s.Steel();
        Check("mission 1: Hale's words settle the crew once, a little, until tomorrow night", after == 32f && s.Living.Average(c => c.Stress) == 32f && r.Who("okafor").Trust == trust + 3f && m.SteelUntil == s.Day + 1);
        float Strain(bool steel) { var x = Rig(3); if (steel) x.Sim.Steel(); foreach (var c in x.Sim.Living) { c.Stress = 40f; c.Zone = Zone.Command; c.Shift = ShiftKind.Day; } x.Sim.BeginWatch(); x.Sim.ResolveWatch(); return x.Sim.Living.Average(c => c.Stress) - 40f; }
        float plain = Strain(false), steeled = Strain(true);
        Check("mission 1: while they last, strain bites a fifth less", plain > 0f && Mathf.IsEqualApprox(steeled, plain * 0.8f, 0.01f), $"{plain:0.00} against {steeled:0.00}");

        bool first = m.Pick(m.Next.First()), jump = m.Pick(m.Map.Target.Id) == (m.Map.Leg(m.Plan[^2], m.Map.Target.Id) != null || m.Plan[^1] == m.Map.Target.Id);
        while (!m.Complete) m.Pick(m.Next.First());
        int other = m.Map.From(0).Select(l => l.To).First(n => n != m.Plan[1]);
        bool bent = m.Pick(other) && m.Plan.Count == 2 && m.Plan[1] == other;
        while (!m.Complete) m.Pick(m.Next.First());
        Check("route: a road is drawn place by place, can be bent back, and only a whole one can be set", first && jump && bent && s.Commit() && m.Underway && !s.Commit());

        var quiet = Rig(3);
        float noise = 0f, hull = quiet.Sim.Hull;
        quiet.Sim.March.Take(quiet.Sim.March.Map.Shortest);
        quiet.Sim.Commit();
        quiet.Sim.SetSilentRunning(true);
        quiet.Sim.BeginWatch(); quiet.Sim.ResolveWatch();
        bool still = quiet.Sim.March.Walked == 0;
        quiet.Sim.SetSilentRunning(false);
        quiet.Sim.BeginWatch(); quiet.Sim.ResolveWatch();
        noise = quiet.Sim.Noise;
        Check("march: a watch of walking covers ground, wears the hull and is heard; Silent Running stands still", still && (quiet.Sim.March.Walked == 1 || quiet.Sim.March.At != 0) && quiet.Sim.Hull < hull && noise > 25f);
        quiet.Sim.March.Delay = 1;
        int at = quiet.Sim.March.At, walked = quiet.Sim.March.Walked;
        quiet.Sim.Events.Clear();
        quiet.Sim.BeginWatch(); quiet.Sim.ResolveWatch();
        Check("march: work at a halt costs the watch it says", quiet.Sim.March.Delay == 0 && quiet.Sim.March.At == at && quiet.Sim.March.Walked == walked);

        int done = 0, halts = 0, longOnes = 0, met = 0;
        for (int seed = 0; seed < 24; seed++)
        {
            var x = Rig(seed);
            x.Sim.March.Take(seed % 2 == 0 ? x.Sim.March.Map.Safest : x.Sim.March.Map.Shortest);
            bool needs = x.Sim.March.Must.Count > 0;
            var seen = Walk(x, c => c.Kind == "target" ? c.Options.FindIndex(o => o.Enabled) : -1);
            if (x.Sim.March.Done.Contains("live_fire")) done++;
            if (needs) { longOnes++; if (seen.Contains("halt")) halts++; }
            if (seen.Contains("anomaly") && !seen.Any(k => k is "ambush" or "contact" or "impact" or "hail") && x.Sim.Story.Has("proof_dump")) met++;
        }
        Check("mission 1: from the order to the shot, whatever the road, in every run", done == 24 && halts == longOnes && longOnes > 0, $"{done} of 24 finished, {halts} of {longOnes} long roads stopped");
        Check("mission 1: every run passes the dumping ground, and in none of them does anybody attack", met == 24, $"{met} of 24");
        var kinds = new HashSet<string>();
        int later = 0;
        for (int seed = 0; seed < 16; seed++)
        {
            var x = Rig(seed);
            x.Sim.GiveMission("relay_mast");
            x.Sim.March.Take(x.Sim.March.Map.Shortest);
            var seen = Walk(x);
            kinds.UnionWith(seen);
            if (seen.Any(k => k is "ambush" or "hail" or "anomaly" or "breakdown")) later++;
        }
        Check("march: every later journey meets something, and all four kinds turn up", later == 16 && new[] { "ambush", "hail", "anomaly", "breakdown" }.All(kinds.Contains), $"{later} of 16, {string.Join(" ", kinds)}");

        var next = Rig(8);
        next.Sim.March.Take(next.Sim.March.Map.Shortest);
        Walk(next);
        bool gone = next.Sim.March.Done.Contains("live_fire") && next.Sim.Story.Has("guns_proved");
        if (next.Cycle.Phase != DayPhase.Morning) next.Night();
        var got = next.Sim.March;
        bool second = got.Mission?.Id == "relay_mast" && next.Sim.Story.Has("ally_met") && next.Sim.Story.Dossier.Any(d => d.Id == "mission_relay_mast");
        got.Take(got.Map.Shortest); Walk(next);
        got.Take(got.HasMission ? got.Map.Shortest : _ => new List<int>());
        if (next.Cycle.Phase != DayPhase.Morning) next.Night();
        bool third = got.Mission?.Id == "blind_zone" && next.Aegis.Traffic.Any(t => t.Contains("MISSION 3"));
        if (got.HasMission) got.Take(got.Map.Shortest);
        Walk(next);
        Check("missions: the second is given on the spot after the test, the third with the morning traffic, and after the last the patrol goes on", gone && second && third && got.Done.Count >= 3 && (got.Mission?.Id ?? got.Following) == "long_patrol", string.Join(",", got.Done));
        var idle = new StoryRig(3);
        Check("march: a run without a mission rolls no extra dice and never walks", !idle.Sim.March.HasMission && idle.Sim.MissionMorning() == "" && idle.Sim.March.Status(idle.Sim) == "HALTED");
        var late = Rig(5);
        late.Sim.Day += 7;
        float comply = late.Sim.Compliance;
        Check("missions: putting it off costs compliance once, never the run", late.Sim.MissionMorning() != "" && late.Sim.Compliance == comply - 5f && late.Sim.MissionMorning() == "");
    }

    static void Range()
    {
        StoryRig There()
        {
            var r = Rig(12);
            r.Sim.March.Take(r.Sim.March.Map.Shortest);
            r.Sim.March.Plan.RemoveRange(0, r.Sim.March.Plan.Count - 1);
            r.Sim.March.OnTarget = true;
            r.Sim.Shells = 4f;
            r.Morning(Obey);
            r.Scope.NewGround();
            return r;
        }
        var a = There();
        var s = a.Sim;
        float dark = s.HitChance;
        s.Sights.Ping(); float pinged = s.HitChance;
        bool marked = Gunner.Lay(s, a.Scope); float laid = s.HitChance;
        Check("range: into the dark, then pinged, then pinged and marked: each step makes the shot surer, and a target that kneels is easier still", marked && dark < pinged && pinged < laid && laid - GunTable.N("cannon", "aim_marked") >= GunTable.N("cannon", "bonus_stationary") - 0.001f, $"{dark:0.00} -> {pinged:0.00} -> {laid:0.00}");
        Check("range: the main guns answer their keys, nothing else does, and no card is waiting", s.WhyNot("cannon") == "" && s.WhyNot("salvo") == "" && new[] { "mortar", "bolters", "torpedo", "mines" }.All(k => s.WhyNot(k) != "") && s.Events.Count == 0);
        Check("range: the gun crews are called up although no contact is on the radar", AutoDuty.Need(s, "cannon") > 60f && AutoDuty.Need(s, "cannon2") > 60f && !s.Threat.Active);
        bool looked = s.Story.Has("proof_range_weld");
        float shells = s.Shells;
        int guard = 0;
        while (s.March.HasMission && s.Shells > 0f && guard++ < 6) s.Trigger("cannon");
        var shot = s.Gunlog.Shots.LastOrDefault();
        Check("range: the scope shows what the order left out, and a hit closes the mission and is logged", looked && !s.March.HasMission && s.Story.Has("guns_proved") && s.Shells < shells && shot is { Hit: true, Result: "TARGET HIT" } && s.March.NextDay == s.Day + 1);
        int Find(GameEvent c, string label) => c.Options.FindIndex(o => o.Label.StartsWith(label));
        var b = There(); b.Sim.ReportCard().Options[Find(b.Sim.ReportCard(), "REPORT")].Apply();
        var c = There(); float before = c.Sim.Compliance; c.Sim.ReportCard().Options[Find(c.Sim.ReportCard(), "LEAVE")].Apply();
        Check("range: lying about it and refusing it both close the mission and both are remembered", b.Sim.Story.Has("faked_test") && b.Sim.Shells == 4f && c.Sim.Story.Has("refused_test") && c.Sim.Compliance < before && !b.Sim.March.HasMission && !c.Sim.March.HasMission);
        var d = There(); d.Sim.Shells = 0f; d.Sim.StaffCount = _ => 0;
        Check("range: with no shells and nobody at the guns there is still a way on", d.Sim.WhyNot("cannon") != "" && d.Sim.ReportCard().Options.All(o => o.Enabled));
    }

    static void Encounters()
    {
        var bad = new List<string>();
        foreach (var e in RouteData.Encounters)
            for (int i = 0; i < e.Options.Count; i++)
            {
                var s = Rig(20 + i).Sim;
                s.Ammo = 5f; s.SpareParts = 2f; s.Rations = 20f; s.Shells = 6f; s.Coolant = 40f;
                var card = s.EncounterCard(e);
                if (e.Options[i].Gun != "") continue; // fired from the station: CampaignTests.Shots
                int at = card.Options.FindIndex(o => o.Label == s.Fill(e.Options[i].Label));
                if (card.Voices.Count < 2 || card.Voices.Any(v => v.Who.IsCommander)) bad.Add($"{e.Id}: {card.Voices.Count} voices");
                if (at < 0 || !card.Options[at].Enabled) { bad.Add($"{e.Id}: option {i + 1} shut with full stores"); continue; }
                if (card.Options[at].Apply() == "") bad.Add($"{e.Id}: nothing said");
                if (e.Options[i].Effects.ContainsKey("contact") && e.Options[i].Gun == "" && !(s.Threat.Active && s.Sights.Take())) bad.Add($"{e.Id}: no contact");
            }
        Check("encounters: every option of every one works, with at least two of the crew speaking first", bad.Count == 0, $"{RouteData.Encounters.Count} written. {string.Join("; ", bad.Take(4))}");
        var quick = Rig(30).Sim;
        quick.March.Take(quick.March.Map.Safest);
        var stop = quick.HaltCard(quick.March.Map.Nodes.First(n => n.CanHalt), new());
        stop.Options[0].Apply();
        Check("mission 1: a stop has time for one job, which costs no watch", quick.March.Delay == 0 && stop.Then.Options.Count == 2);
        var h = Rig(30).Sim;
        h.GiveMission("relay_mast");
        h.March.Take(h.March.Map.Safest);
        var node = h.March.Map.Nodes.First(n => n.CanHalt);
        var halt = h.HaltCard(node, new());
        halt.Options[0].Apply();
        var again = halt.Then;
        again.Options.First(o => o.Enabled && o.Label != "STAY HERE FOR NOW").Apply();
        Check("halts: hull, core, stores and the next leg are read out; two pieces of work at most, a watch each", halt.Body.Contains("HULL") && halt.Body.Contains("DAYS OF FOOD") && halt.Options[^1].Label == "PUSH ON" && halt.Options[^2].Label == "STAY HERE FOR NOW"
            && again != null && h.March.Delay == 2 && h.HaltCard(node, new() { "a", "b" }).Options.Count == 2);
    }

    static void Say()
    {
        var r = Rig(9);
        var s = r.Sim;
        s.March.Take(s.March.Map.Shortest);
        foreach (var c in s.Living) { c.Trust = 50f; c.Resentment = 0f; c.Stress = 20f; }
        var calm = Council.Hear(s, s.March);
        Check("council: up to three people speak about the road, for and against, never the Commander", calm.Count is >= 2 and <= 3 && calm.Any(v => v.Side > 0) && calm.All(v => !v.Who.IsCommander), string.Join(", ", calm.Select(v => $"{v.Who.Id} {v.Side:+0;-0;0}")));
        var one = calm[0].Who;
        one.Resentment = 90f; one.Trust = 5f;
        var sour = Council.Hear(s, s.March).FirstOrDefault(v => v.Who == one);
        one.Resentment = 0f; one.Trust = 50f; one.Stress = 98f;
        var broken = Council.Hear(s, s.March).FirstOrDefault(v => v.Who == one);
        Check("council: the bitter will not help and the broken cannot", sour is { Side: 0 } && RouteData.Pool("sulk").Contains(sour.Text) && broken is { Side: 0 } && RouteData.Pool("shaken").Contains(broken.Text));
        one.Stress = 20f;
        var was = s.Living.ToDictionary(c => c, c => c.Trust);
        var said = Council.Hear(s, s.March);
        s.Commit();
        Check("council: those who were heard remember it, those who were overruled too, once", said.All(v => Math.Sign(v.Who.Trust - was[v.Who]) == v.Side));
        s.March.Underway = false;
        var then = s.Living.ToDictionary(c => c, c => c.Trust);
        s.Commit();
        Check("council: setting the same road again changes nobody's mind", s.Living.All(c => c.Trust == then[c]));
    }

    static void Walking()
    {
        var w = new WalkCycle();
        int feet = 0;
        for (int i = 0; i < 60 * 30; i++) if (w.Tick(1f / 60f, 1f)) feet++;
        Check("walk: one footfall every 1.9 seconds at full stride", feet is >= 14 and <= 17 && w.Force == 1f, $"{feet} in 30 s");
        for (int i = 0; i < 60 * 5; i++) w.Tick(1f / 60f, 0f);
        Check("walk: when the hull stops, so does the shaking", w.Force == 0f && w.Offset(2, 1f) == Vector2.Zero && !w.Tick(0.1f, 0f));
        float[] most = new float[3];
        bool off = true, within = true, half = true;
        for (int d = 0; d < 3; d++)
            for (int i = 0; i < 400; i++)
            {
                float phase = i % 40 / 40f, time = i * 0.05f;
                var full = WalkCycle.Offset(1f, phase, i, time, d, 1f);
                most[d] = Mathf.Max(most[d], full.Length());
                off &= WalkCycle.Offset(1f, phase, i, time, d, 0f) == Vector2.Zero;
                within &= full.Length() <= WalkCycle.Furthest(d, 1f);
                half &= WalkCycle.Offset(1f, phase, i, time, d, 0.5f).IsEqualApprox(full * 0.5f);
            }
        Check("walk: the rumble slider scales the shake in proportion, 0 is perfectly still, and the lower the deck the harder it shakes", off && within && half && most[0] < most[1] && most[1] < most[2] && most[2] < 7f, $"{most[0]:0.0} {most[1]:0.0} {most[2]:0.0} px");
        Check("walk: full stride on the march, held back in a fight, nothing in any other state", Enum.GetValues<HullState>().All(x => HullMotion.Force(x) == (x == HullState.Marching ? 1f : x == HullState.Fighting ? 0.55f : 0f)));
        int stood = w.Steps;
        for (int i = 0; i < 200; i++) w.Tick(1f / 60f, 1f);
        float at = w.Phase; int count = w.Steps;
        bool more = w.Tick(1f / 60f, 0f) | w.Tick(1f / 60f, 0f);
        Check("walk: told to stand in the middle of a stride, the cycle stops at once and only the sway dies away", count > stood && !more && w.Phase == at && w.Steps == count && w.Force is > 0f and < 1f);
    }

    static void Sound()
    {
        var m = Enumerable.Range(0, 3).Select(d => DeckMix.For(d, 1f, true)).ToArray();
        Check("deck audio: footfalls and engines are louder and deeper on every deck further down", m[0].StepLevel < m[1].StepLevel && m[1].StepLevel < m[2].StepLevel && m[0].StepPitch > m[1].StepPitch && m[1].StepPitch > m[2].StepPitch
            && m[0].Engine < m[1].Engine && m[1].Engine < m[2].Engine && m[0].Groan < m[2].Groan && m.Select(x => x.Step).Distinct().Count() == 3, string.Join(" / ", m.Select(x => $"{DeckMix.Db(x.StepLevel):0.0} dB")));
        Check("deck audio: Deck 1 has the pings and consoles, Deck 2 the rattling mugs, Deck 3 the pistons and the core", m[0].Ping > 0f && m[0].Console > 0f && m[1].Ping == 0f && m[2].Console == 0f && m[1].Rattle > m[2].Rattle && m[0].Rattle == 0f && m[2].Piston > 0.3f && m[0].Piston == 0f && m[1].Piston == 0f);
        var still = Enumerable.Range(0, 3).Select(d => DeckMix.For(d, 0f, true)).ToArray();
        Check("deck audio: nothing walks when the hull stands; half force is half as loud; Silent Running kills the instruments", still.All(x => x is { StepLevel: 0f, Sub: 0f, Engine: 0f, Rattle: 0f, Piston: 0f, Groan: 0f }) && Mathf.IsEqualApprox(DeckMix.For(2, 0.5f, true).StepLevel, m[2].StepLevel / 2f)
            && DeckMix.For(0, 0f, false) is { Console: 0f, Ping: 0f } && DeckMix.For(2, 0f, true, 90f) is { Piston: 0f } hot && hot.Core > DeckMix.For(2, 0f, true, 30f).Core);
        var need = m.Select(x => x.Step).Concat(new[] { "step_sub", "rattle", "march", "console", "core", "pistons", "hydraulic" }).ToList();
        Check("deck audio: every one of these sounds is synthesised, on the Ambience slider; the squelch is on UI", Sfx.I != null && need.All(n => Sfx.I.Has(n) && Sfx.I.BusOf(n) == AudioBuses.Ambience) && new[] { "squelch", "squelch_end" }.All(n => Sfx.I.BusOf(n) == AudioBuses.Ui));
    }

    static void Pipe()
    {
        var r = Rig(17);
        var s = r.Sim;
        var pipe = new Intercom(s);
        var crew = s.Living.Where(c => !c.IsCommander).ToList();
        for (int i = 0; i < crew.Count; i++) crew[i].PlaceAt(i % 3, new Vector2I(8, 8));
        foreach (var c in crew) { c.Stress = 30f; c.Trust = 50f; }
        var heard = new List<Exchange>();
        for (int d = 0; d < 3; d++) heard.Add(pipe.Call(d));
        Check("intercom: call any deck and somebody who is really on it answers", heard.Select((e, d) => e.Deck == d && e.Who?.Deck == d && e.Text.Length > 3).All(ok => ok));
        bool once = crew.All(c => c.Stress == 28f && c.Trust == 51f);
        pipe.Call(0); pipe.Call(1); pipe.Call(2);
        Check("intercom: the first call of the day steadies a deck a little, the second does not", once && crew.All(c => c.Stress == 28f && c.Trust == 51f) && pipe.Heard(1));
        var many = Enumerable.Range(0, 8).Select(_ => pipe.Call(2).Text).ToList();
        Check("intercom: nobody says the same thing twice in a row", many.Zip(many.Skip(1)).All(p => p.First != p.Second) && many.Distinct().Count() >= 4, $"{many.Distinct().Count()} different of 8");
        foreach (var c in crew.Where(c => c.Deck == 1)) c.PlaceAt(0, new Vector2I(8, 8));
        Check("intercom: an empty deck does not pick up", pipe.Call(1) is { Who: null, Text: not "" });
        foreach (var c in crew.Where((_, i) => i % 3 == 1)) c.PlaceAt(1, new Vector2I(8, 8));

        Exchange When(Action trouble, int viewed) { var x = new Intercom(s); x.NewDay(); trouble(); return x.Listen(viewed); }
        s.Heat = 78f;
        var core = When(() => { }, 0);
        var here = When(() => { }, 2);
        s.Heat = 35f;
        float hull = s.Hull;
        var hit = When(() => s.Hull -= 12f, 0);
        s.Hull = hull;
        s.Threat.Active = true; s.Threat.Distance = 30f;
        var x2 = new Intercom(s); x2.NewDay();
        var kinds = Enumerable.Range(0, 3).Select(_ => x2.Listen(1)?.Kind).ToList();
        s.Threat.Active = false;
        Check("intercom: the core, a hit on the hull, a contact and a noise at the hatch are each called through from the right deck, once a day", core is { Kind: "core", Deck: 2 } && hit is { Kind: "hit" } && hit.Deck != 0
            && kinds.Contains("contact") && kinds.Contains("hatch") && kinds.Count(k => k == "contact") == 1);
        Check("intercom: nobody calls the deck you are already looking at", here == null || here.Deck != 2);
        int seed = s.NextSeed();
        s.Reseed(seed); double plain = s.Roll();
        s.Reseed(seed); pipe.Call(0); pipe.Listen(0); double used = s.Roll();
        Check("intercom: it never touches the simulation's dice", plain == used);
        var copy = new Intercom(s);
        copy.Restore(pipe.Capture(), id => s.Humans.FirstOrDefault(c => c.Id == id));
        Check("intercom: saved and loaded it goes on with the same words", copy.Log.Select(e => e.Text).SequenceEqual(pipe.Log.Select(e => e.Text)) && copy.Call(0).Text == pipe.Call(0).Text);
    }
}
