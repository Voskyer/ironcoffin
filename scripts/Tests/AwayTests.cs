using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Away;
using IronCoffin.Core;
using IronCoffin.Phase2;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>Smoke part `away` (v0.34), without a scene: air and suits, the cover sum, what is carried and what it lets somebody do, the machines and what
/// the crew may know of them, every fight played many times, every place walked every plain way, and a save between every two steps.</summary>
public static partial class AwayTests
{
    static float R(string rule) => AwayData.Rule(rule);
    static TankSim Sim(params string[] flags)
    {
        var s = DescentTests.At("bone_yard", flags.Append(Expeditions.OpenFlag).ToArray());
        s.Ammo = 30f; s.Fuel = 8f; s.Rifles = 3f; s.Batteries = 6f;
        return s;
    }
    static void Stand(AwayRun run, string room, string node = "")
    {
        run.RoomIndex = run.Site.Rooms.FindIndex(r => r.Id == room);
        run.Node = run.Room.Nodes.FirstOrDefault(n => n.Id == node);
        run.Stage = node == "" ? AwayStage.Walk : AwayStage.Prompt;
    }

    public static void Run()
    {
        Air();
        Suits();
        CoverSum();
        Loadouts();
        Machines();
        Fights();
        Places();
        Saves();
        AwayWardTests.Run();
    }

    static void Air()
    {
        var s = Sim();
        var run = AwayPilot.Begin(s, "wreck");
        var hale = run.Party.First(m => m.Commander);
        var mate = run.Party.First(m => !m.Commander && !m.Robot);
        Check("air: one bottle is 60 breaths and twin bottles 110, and the twin costs a step", AwayData.Tank("single").O2 == 60 && AwayData.Tank("twin").O2 == 110 && AwayData.Tank("twin").Move < 0 && hale.O2 == hale.Tank.O2);
        float before = hale.O2;
        run.Beat(3);
        Check("air: in a room with no air every beat costs everybody in a suit the same, and nothing else", Mathf.IsEqualApprox(before - hale.O2, 3 * R("beat_o2")) && run.Room.Foul, $"{before} -> {hale.O2}");
        mate.Seal = 0; mate.Patches = 0;
        (float torn, float whole) = (mate.O2, hale.O2);
        run.Beat(1);
        Check("air: a torn suit loses its air faster, by the leak", Mathf.IsEqualApprox(torn - mate.O2, R("beat_o2") + R("leak_o2")) && Mathf.IsEqualApprox(whole - hale.O2, R("beat_o2")) && mate.Breached, $"{torn - mate.O2}");
        Check("air: a machine breathes nothing", run.Party.Where(m => m.Robot).All(m => m.O2 == 0f && !m.Breached));

        // bad air that eats rubber gets into a torn suit, and only a torn one
        Stand(run, "deck"); var bunker = AwayPilot.Begin(Sim(), "bunker");
        Stand(bunker, "maps");
        var b1 = bunker.Party.First(m => !m.Robot); var b2 = bunker.Party.Last(m => !m.Robot);
        b1.Seal = 0; b1.Patches = 0;
        (float h1, float h2) = (b1.Real.Health, b2.Real.Health);
        bunker.Beat(1);
        Check("air: foul air hurts whoever is in a torn suit, and nobody in a whole one", Mathf.IsEqualApprox(h1 - b1.Real.Health, R("toxic_health")) && b2.Real.Health == h2 && bunker.Room.Air == "toxic", $"{h1 - b1.Real.Health}");

        // the warning, and the way home
        mate.Seal = mate.Suit.Seal; mate.O2 = R("low_o2") - 1f;
        Stand(run, "deck");
        run.Next();
        Check("air: when somebody is down to the way back, the party stops and is asked", run.Stage == AwayStage.Prompt && run.Node.Id == "_air" && run.Choices().Count == 2 && run.Choices()[0].Option.Leave, run.Node?.Id);
        run.Pick(0); run.Next();
        Check("air: TURN BACK takes everybody to the lift", run.Stage == AwayStage.Report);

        // running dry: walked out, hurt, never killed
        var dry = AwayPilot.Begin(Sim(), "wreck");
        var d = dry.Party.First(m => !m.Commander && !m.Robot);
        d.O2 = 1f; d.Real.Health = 14f;
        dry.Beat(1);
        Check("air: whoever runs dry is walked out on somebody else's hose, hurt and alive", d.Out && !d.Here && d.Real.Health >= R("floor_health") && d.Real.Health < 14f, $"{d.Real.Health}");
        for (int i = 0; i < 80; i++) dry.Beat(1);
        Check("air: nobody dies of an expedition, however long they stay", dry.Party.Where(m => m.Real != null).All(m => m.Real.Health >= R("floor_health") && !m.Real.IsDead), string.Join(" ", dry.Party.Where(m => m.Real != null).Select(m => $"{m.Real.Health:0}")));

        var ward = AwayPilot.Begin(DescentTests.At(Ward.Mission, "ward_met", Expeditions.OpenFlag), "ward", "ward_porters");
        var wh = ward.Party.First(m => m.Commander);
        float good = wh.O2;
        ward.Beat(5);
        bool free = wh.O2 == good && !ward.Room.Foul;
        Stand(ward, "stair"); wh.O2 = 1f;
        ward.Beat(2);
        Check("air: a room with good air costs nothing; and the Commander is never sent home from the story's own rooms", free && wh.O2 == 0f && !wh.Out && wh.Real.Health >= R("floor_health"));

        // a fight in bad air is counted by the round
        var fight = AwayPilot.Begin(Sim(), "wreck");
        fight.StartFight("wreck_fight");
        var u = fight.Fight.Ours.First(x => !x.Robot);
        float at = u.M.O2;
        foreach (var x in fight.Fight.Ours) x.Ap = 0;
        fight.Fight.EndTurn();
        Check("air: each round of a fight in bad air costs a round's worth", fight.Fight.Over || Mathf.IsEqualApprox(at - u.M.O2, R("round_o2")), $"{at - u.M.O2}");
    }

    static void Suits()
    {
        var haz = AwayData.Suit("hazmat"); var pre = AwayData.Suit("pressure");
        Check("suits: the pressure suit holds more, stops more, tears less and is slower than the hazmat suit", pre.Seal > haz.Seal && pre.Armour > haz.Armour && pre.Breach < haz.Breach && pre.Move < haz.Move && pre.Patches >= haz.Patches);
        var s = Sim();
        int Tears(string suit)
        {
            int n = 0;
            for (int seed = 1; seed <= 300; seed++)
            {
                var sheet = Kitting.Sheet(s, AwayData.Site("wreck"));
                foreach (var l in sheet) { l.Suit = suit; l.Gun = ""; if (l.Robot) l.Going = false; }
                var run = new AwayRun(s, AwayData.Site("wreck"), Kitting.Issue(s, sheet), new Dice(seed));
                Stand(run, "deck", "deck_tank");
                int by = run.Choices().FindIndex(c => c.Option.Hazard);
                var who = run.Doer(run.Choices()[by].Option.Needs);
                run.Pick(by);
                if (who.Patches < who.Suit.Patches || who.Breached) n++;
            }
            return n;
        }
        float coolant = s.Coolant;
        int soft = Tears("hazmat"), hard = Tears("pressure");
        Check("suits: a job with a sharp edge tears a hazmat suit about one time in three and a pressure suit about one in eight", soft is > 75 and < 135 && hard is > 15 and < 60, $"hazmat {soft}/300, pressure {hard}/300");
        Check("suits: and the job is done either way", Mathf.IsEqualApprox(s.Coolant - coolant, 600 * 8f), $"{s.Coolant - coolant}");

        var bunker = AwayPilot.Begin(Sim(), "bunker", "", sheet => { foreach (var l in sheet) { l.Suit = "hazmat"; l.Gun = ""; l.Hand = "wrench"; } });
        Stand(bunker, "stair", "stair_door");
        int wheel = bunker.Choices().FindIndex(c => c.Option.Seal > 0);
        var hand = bunker.Doer("person");
        bunker.Pick(wheel);
        Check("suits: rough work wears the seal down by what the job says", hand.Seal == haz.Seal - 20 && !hand.Breached, $"{hand.Seal}");
        hand.Seal = 0; int patches = hand.Patches;
        bunker.StartFight("bunker_fight");
        var unit = bunker.Fight.Units.First(x => x.M == hand);
        bool patched = bunker.Fight.Patch(unit);
        Check("suits: a tear is patched in a fight for a turn, and the patch holds less than the suit did", patched && hand.Seal == (int)R("patch_seal") && hand.Patches == patches - 1 && unit.Ap == 0 && !bunker.Fight.Patch(unit));
    }

    static Dictionary<Vector2I, string> Map(params (Vector2I at, string tier)[] cover) => cover.ToDictionary(c => c.at, c => c.tier);

    static void CoverSum()
    {
        var rifle = AwayData.Gun("rifle"); var breacher = AwayData.Gun("breacher"); var wrench = AwayData.Hand("wrench");
        Vector2I me = new(0, 0), them = new(5, 0);
        Dictionary<Vector2I, string> With(string tier, int x = 4) => new() { [new Vector2I(x, 0)] = tier };
        int light = AwayData.Tier("light").Mitigation, heavy = AwayData.Tier("heavy").Mitigation, flank = -AwayData.Tier("flanked").Mitigation, hunker = (int)R("hunker_bonus");
        var open = Cover.Shot(rifle, me, them, new Dictionary<Vector2I, string>(), false);
        var half = Cover.Shot(rifle, me, them, With("light"), false);
        var bags = Cover.Shot(rifle, me, them, With("heavy"), false);
        var wrong = Cover.Shot(rifle, me, them, With("heavy", 6), false);
        var down = Cover.Shot(rifle, me, them, With("heavy"), true);
        Check("cover: the numbers are 25% for light cover, 50% for heavy, +15 when flanked, and nothing in the open", light == 25 && heavy == 50 && flank == 15 && AwayData.Tier("exposed").Mitigation == 0);
        Check("cover: in the open a shot inside its best range is the gun's aim", open.Final == rifle.Aim && open.Tier.Id == "exposed" && open.Mitigated == 0, open.Sum);
        Check("cover: light cover stops a quarter of the chance", half.Tier.Id == "light" && half.Mitigated == Mathf.RoundToInt(rifle.Aim * 0.25f) && half.Final == rifle.Aim - half.Mitigated, half.Sum);
        Check("cover: heavy cover stops half of it", bags.Tier.Id == "heavy" && bags.Mitigated == Mathf.RoundToInt(rifle.Aim * 0.5f) && bags.Final == rifle.Aim - bags.Mitigated, bags.Sum);
        Check("cover: cover on the wrong side is flanked: it stops nothing and makes the shot easier", wrong.Tier.Id == "flanked" && wrong.Final == Mathf.Min((int)R("most_chance"), rifle.Aim + flank), wrong.Sum);
        Check("cover: keeping a head down behind cover takes 15 more off; in the open it does nothing", down.Final == bags.Final - hunker && Cover.Shot(rifle, me, them, new Dictionary<Vector2I, string>(), true).Final == open.Final, down.Sum);
        var far = Cover.Shot(rifle, me, new Vector2I(10, 0), new Dictionary<Vector2I, string>(), false);
        Check("cover: past its best range a gun loses its falloff a step, and past its reach it cannot fire", far.Final == rifle.Aim - rifle.Falloff * (10 - rifle.Near) && !Cover.Shot(rifle, me, new Vector2I(rifle.Range + 1, 0), Map(), false).Sight, far.Sum);
        var cut = Cover.Shot(breacher, new Vector2I(3, 0), them, With("heavy"), false);
        Check("cover: the breaching gun is stopped only half as much", cut.Mitigated == Mathf.RoundToInt(breacher.Aim * 0.5f * (1f - breacher.Pierce)) && breacher.Pierce == 0.5f && breacher.Breaks == "light", cut.Sum);
        Check("cover: at arm's length nothing is in the way", Cover.Shot(wrench, new Vector2I(4, 1), them, Map((new Vector2I(4, 1), "heavy"), (new Vector2I(5, 1), "heavy")), true).Final == wrench.Aim);
        Check("cover: the chance is never under 5 or over 95", Cover.Shot(rifle with { Aim = 8 }, me, them, With("heavy"), true).Final == (int)R("least_chance") && Cover.Shot(rifle, me, them, Map(), false, true, 60).Final == (int)R("most_chance"));
        var diag = Cover.Shot(rifle, me, new Vector2I(4, 4), Map((new Vector2I(3, 4), "light"), (new Vector2I(4, 3), "heavy")), false);
        Check("cover: a shot along the diagonal meets the better of the two sides", diag.Tier.Id == "heavy");
        Check("cover: the sum on the screen names the tier and what it took off", half.Sum.Contains($"{half.Final}%") && half.Sum.Contains($"LIGHT COVER -{half.Mitigated}") && wrong.Sum.Contains($"FLANKED +{flank}"), half.Sum + " / " + wrong.Sum);
        var bad = new List<string>();
        foreach (var g in AwayData.Guns.Where(g => !g.Reach))
            for (int dist = 2; dist <= g.Range; dist++)
            {
                int F(string tier, int x) => Cover.Shot(g, me, new Vector2I(dist, 0), tier == "" ? Map() : Map((new Vector2I(x, 0), tier)), false).Final;
                if (F("", 0) < F("light", dist - 1) || F("light", dist - 1) < F("heavy", dist - 1) || F("heavy", dist + 1) < F("", 0)) bad.Add($"{g.Id}@{dist}");
            }
        Check("cover: for every gun at every range, heavy is never worse than light, light never worse than nothing, and flanked never better", bad.Count == 0, string.Join(" ", bad));
        var room = AwayData.Site("ward").Room("front");
        var k = AwayPilot.Begin(DescentTests.At(Ward.Mission, "ward_met", Expeditions.OpenFlag), "ward", "ward_porters");
        k.StartFight("ward_breach");
        Check("cover: the beds, crates and sandbags of a room are its cover, tier by tier", k.Fight.Cover.Values.Count(v => v == "light") >= 4 && k.Fight.Cover.Values.Count(v => v == "heavy") >= 2 && k.Fight.Cover.Count == room.Rows.SelectMany(r => r).Count(ch => room.Cover.ContainsKey(ch)));
    }

    static void Loadouts()
    {
        var s = Sim();
        var site = AwayData.Site("wreck");
        var sheet = Kitting.Sheet(s, site);
        var going = sheet.Where(l => l.Going).ToList();
        Check("kit: the sheet comes filled in: the Commander, two more, and the crawler", going.Count(l => !l.Robot) == (int)R("party") && going[0].Id == "hale" && going.Count(l => l.Robot) == 1 && going.Any(l => l.Id == "ferret") && Kitting.Problem(s, site, sheet) == "");
        var cost = Kitting.Cost(sheet);
        (float ammo, float fuel, float cells) = (s.Ammo, s.Fuel, s.Batteries);
        var run = s.Away.Begin(site, sheet);
        Check("kit: what is signed out leaves the stores: rounds, cutting gas, a cell for the machine", Mathf.IsEqualApprox(ammo - s.Ammo, cost.ammo) && Mathf.IsEqualApprox(fuel - s.Fuel, cost.fuel) && Mathf.IsEqualApprox(cells - s.Batteries, cost.batteries) && cost.ammo > 0f && cost.batteries > 0f, $"{cost}");
        Check("kit: four weapon kinds and two things to hit with, each its own", AwayData.Guns.Select(g => g.Id).SequenceEqual(new[] { "sidearm", "rifle", "breacher", "torch" }) && AwayData.Gun("rifle").Range > AwayData.Gun("sidearm").Range && AwayData.Gun("torch").Reach && AwayData.Gun("breacher").Door >= 2 && AwayData.Hand("axe").Max > AwayData.Hand("wrench").Max);

        var poor = Sim();
        poor.Ammo = poor.Fuel = poor.Rifles = poor.Batteries = 0f;
        var bare = Kitting.Sheet(poor, site);
        Check("kit: with empty lockers there is still a way down: in suits, with a wrench", Kitting.Problem(poor, site, bare) == "" && bare.Where(l => l.Going).All(l => !l.Robot && l.Gun == "") && bare.Count(l => l.Going) == (int)R("party"));
        foreach (var l in bare.Where(l => !l.Robot).Take(4)) l.Going = true;
        bool four = Kitting.Problem(poor, site, bare) != "";
        var story = Kitting.Sheet(s, AwayData.Site("ward"));
        story.First(l => l.Id == "hale").Going = false;
        Check("kit: the lift takes three in suits, and the story's own rooms need the Commander", four && Kitting.Problem(s, AwayData.Site("ward"), story) != "");

        // what is carried decides what can be chosen
        AwayRun With(string gun, string hand) { var r = AwayPilot.Begin(Sim(), "wreck", "", sh => { foreach (var l in sh) { l.Gun = gun; l.Hand = hand; if (l.Robot) l.Going = false; } }); return r; }
        bool Can(AwayRun r, string room, string node, Func<NodeOption, bool> which) { Stand(r, room, node); return r.Choices().First(c => which(c.Option)).Enabled; }
        Check("kit: a welded door is cut by the torch or the breaching gun, and not by a sidearm and a wrench",
            Can(With("torch", "wrench"), "belly", "belly_door", o => o.Needs == "door:2") && Can(With("breacher", "wrench"), "belly", "belly_door", o => o.Needs == "door:2") && !Can(With("sidearm", "wrench"), "belly", "belly_door", o => o.Needs == "door:2") && !Can(With("", "axe"), "belly", "belly_door", o => o.Needs == "door:2"));
        var unarmed = With("", "wrench");
        Stand(unarmed, "deck", "deck_people");
        Check("kit: nobody without a gun is offered a shootout, and there is still something to do", !unarmed.Choices().First(c => c.Option.Fight != "").Enabled && unarmed.Choices().Count(c => c.Enabled) >= 2);
        var torch = With("torch", "wrench");
        torch.StartFight("wreck_fight");
        var cutter = torch.Fight.Ours.First();
        Check("kit: the torch is no gun across a room, and the worst thing in it at arm's length", cutter.Gun == null && cutter.Hand.Id == "torch" && cutter.Hand.Max > AwayData.Hand("axe").Max);
    }

    static void Machines()
    {
        var s = Sim();
        int living = s.Living.Count(), humans = s.Humans.Count();
        string crawler = AwayData.Robot("ferret").Given, word = crawler[..1] + crawler[1..].ToLower();
        Check("machines: until somebody has let them be named they are the crawler and the hauler, on the sheet and in a sentence",
            RobotMemory.Word(s, "ferret") == "the crawler" && s.Fill("{crawler} and {hauler}") == "the crawler and the hauler" && Member.Of(s, AwayData.Robot("ferret")).Name == "CRAWLER" && crawler != "");
        var named = Sim(RobotMemory.NamedFlag("ferret"));
        Check("machines: once the Commander has let the chalk stand, that one has its name and the other has not", named.Fill("{crawler} and {hauler}") == $"{word} and the hauler" && Member.Of(named, AwayData.Robot("ferret")).Name == crawler);
        Check("machines: the two in the bays are not on the sheet before they are awake", Kitting.Machines(s).All(r => r.Role != "heavy") && Kitting.Machines(s).Count() == 2);

        // alone on its cable: what it saw is known when it is back on its hook, and not before
        var run = AwayPilot.Begin(s, "wreck", "", sheet => { foreach (var l in sheet) l.Going = l.Id == "ferret"; });
        var pilot = new AwayPilot(s, run) { AtNode = AwayPilot.FirstOpen };
        bool early = false, held = false;
        pilot.Halt = p => { if (p.Run.Stage != AwayStage.Over && p.Run.Party[0].Spool.Count > 0) { held = true; early |= s.Story.Has(RobotMemory.SpoolFlag("wreck")) || s.Story.Dossier.Any(d => d.Id.StartsWith("spool_")); } return false; };
        bool home = pilot.Fly();
        Check("machines: the crawler goes alone, does what one machine can, and comes back", home && run.Unmanned && s.Away.Run == null && run.Beats > 0 && s.Living.Count() == living, $"{run.Stage} beats {run.Beats}");
        Check("machines: what it saw is on its spool until it is on its hook, and nobody aboard knows it sooner", held && !early && s.Story.Has(RobotMemory.SpoolFlag("wreck")) && s.Story.Dossier.Any(d => d.Id == "spool_wreck_ferret") && run.Party[0].Spool.Count == 0);
        Check("machines: nothing stale after a trip", RobotMemory.Stale(s).Count == 0, string.Join("; ", RobotMemory.Stale(s)));

        // spent on purpose
        var b = Sim();
        var down = AwayPilot.Begin(b, "bunker", "", sheet => { foreach (var l in sheet.Where(l => l.Robot)) l.Going = true; });
        Stand(down, "stair", "stair_gun");
        down.Pick(down.Choices().FindIndex(c => c.Option.Sacrifice));
        var mule = down.Party.First(m => m.Id == "mule");
        bool gone = mule.Lost && b.Away.Gone.Contains("mule") && b.Story.Has(RobotMemory.LostFlag("mule")) && Kitting.Machines(b).All(r => r.Id != "mule");
        new AwayPilot(b, down).Fly();
        Check("machines: a hauler sent to draw the guns does not come back, is on no later sheet, and is spoken of as lost", gone && Kitting.Sheet(b, AwayData.Site("wreck")).All(l => l.Id != "mule") && b.Fill("{hauler}") == "the hauler we lost" && down.Marks.Contains("guns_dead"));
        Check("machines: nobody of ours can be spent that way", AwayData.Sites.SelectMany(x => x.Nodes).SelectMany(n => n.Options).Where(o => o.Sacrifice).All(o => o.Needs is "salvage" or "recon" or "robot"));

        // lost with something on its spool: it stays down there
        var c = Sim();
        var lost = AwayPilot.Begin(c, "bunker");
        var ferret = lost.Party.First(m => m.Robot);
        ferret.Spool.Add("A fuse board."); ferret.Lost = true;
        RobotMemory.Lose(c, ferret);
        new AwayPilot(c, lost).Fly();
        Check("machines: a machine that is lost takes what it saw with it", ferret.Spool.Count == 0 && !c.Story.Has(RobotMemory.SpoolFlag("bunker")) && !c.Story.Dossier.Any(d => d.Id.StartsWith("spool_bunker")) && RobotMemory.Stale(c).Count == 0);
        var restored = Sim();
        restored.Away.Restore(Json.ParseString(Json.Stringify(c.Away.Capture())).AsGodotDictionary());
        Check("machines: and a save remembers that it is gone", restored.Away.Gone.SetEquals(c.Away.Gone) && restored.Away.Trips == c.Away.Trips && Kitting.Machines(restored).All(r => r.Id != "ferret"));

        // the boundary itself
        var ids = AwayData.Robots.Where(r => r.Role != "heavy").Select(r => r.Id).ToList();
        Check("machines: they are on no roll call, eat no plate and have no card", s.Humans.Count() == humans && s.Living.Count() == living && !s.Humans.Any(h => ids.Contains(h.Id)) && !s.Passengers.Any(ids.Contains) && CrewRoster.Crewmates().All(m => !ids.Contains(m.Id)));
        var all = new[] { s, b, c, named };
        Check("machines: nothing in the game makes one a shipmate", all.All(x => !x.Story.Flags.Any(f => f.StartsWith("robot_shipmate_"))) && !ids.Any(id => RobotMemory.Shipmate(s, id)));
        var spoiled = Sim();
        spoiled.Story.Flags.Add(RobotMemory.SpoolFlag("rig"));
        spoiled.Story.Flags.Add("recruit_ferret_aboard");
        Check("machines: a spool that was never read out, or a machine with a person's flag, is noticed", RobotMemory.Stale(spoiled).Count == 2, string.Join("; ", RobotMemory.Stale(spoiled)));
        var card = StoryData.Card(Sim(), StoryData.Event("away_lockers"));
        var tools = Sim(); var chalk = Sim();
        StoryData.Card(chalk, StoryData.Event("away_lockers")).Options[0].Apply();
        StoryData.Card(tools, StoryData.Event("away_lockers")).Options[1].Apply();
        Check("machines: the card that names them is the only thing that does, and the other answer leaves them tools", card.Options.Count == 2 && RobotMemory.Named(chalk, AwayData.Robot("ferret")) && RobotMemory.Named(chalk, AwayData.Robot("mule")) && !RobotMemory.Named(tools, AwayData.Robot("mule")) && tools.Fill("{hauler}") == "the hauler"
            && !StoryData.Event("away_lockers").Fits(chalk) && !StoryData.Event("away_lockers").Fits(tools));
    }

    static void Fights()
    {
        var results = new Dictionary<string, int>();
        var kinds = new HashSet<string>(); var guns = new HashSet<string>();
        var bad = new List<string>();
        int rounds = 0, played = 0, hurt = 0, downs = 0;
        foreach (var site in AwayData.Sites)
            foreach (var def in site.Fights)
                for (int seed = 1; seed <= 24; seed++)
                {
                    var s = site.Story ? DescentTests.At(Ward.Mission, "ward_met", Expeditions.OpenFlag) : Sim();
                    s.Ammo = 30f; s.Fuel = 8f; s.Rifles = 3f; s.Batteries = 6f;
                    var sheet = Kitting.Sheet(s, site);
                    if (seed % 3 == 0) foreach (var l in sheet.Where(l => l.Robot)) l.Going = true;
                    if (seed % 4 == 0) foreach (var l in sheet.Where(l => !l.Robot)) l.Gun = seed % 8 == 0 ? "" : "rifle";
                    var run = new AwayRun(s, site, Kitting.Issue(s, sheet), new Dice(seed));
                    run.StartFight(def.Id);
                    var k = run.Fight;
                    int guard = 0;
                    while (!k.Over && guard++ < 40) SkirmishBot.OursRound(k);
                    played++; rounds += k.Round; hurt += k.Units.Where(u => u.Ours).Sum(u => u.HpMax - u.Hp); downs += k.Units.Count(u => u.Ours && u.Down);
                    if (!k.Over) { bad.Add($"{def.Id}#{seed}: never ends"); continue; }
                    results[$"{def.Id}:{k.Result}"] = results.GetValueOrDefault($"{def.Id}:{k.Result}") + 1;
                    foreach (var beat in k.Feed) { kinds.Add(beat.Kind); if (beat.Kind == "shoot" && beat.Who.Ours) guns.Add(beat.Who.Gun.Id); if (beat.Kind == "strike" && beat.Who.Ours) guns.Add(beat.Who.Hand.Id); }
                    run.EndFight();
                    if (run.Stage != AwayStage.Walk || run.Fight != null || !s.Story.Has($"fight_{def.Id}_{k.Result}")) bad.Add($"{def.Id}#{seed}: does not hand back to the walk");
                    if (s.Humans.Any(h => h.IsDead || h.Health < R("floor_health"))) bad.Add($"{def.Id}#{seed}: somebody died");
                    if (k.Result == "driven" && !site.Story) { run.Next(); if (run.Stage != AwayStage.Report) bad.Add($"{def.Id}#{seed}: driven out and still inside"); }
                }
        Check("fights: every fight, played many ways with many kits, ends, hands back to the walk and kills nobody of ours", bad.Count == 0, $"{played} fights, {rounds} rounds. " + string.Join("; ", bad.Take(5)));
        if (OS.GetCmdlineUserArgs().Contains("--away-odds")) GD.Print(string.Join(" ", results.OrderBy(r => r.Key).Select(r => $"{r.Key}={r.Value}")) + $" hp lost {hurt} downs {downs} rounds {rounds}");
        Check("fights: each can be won, and none is a walkover every time", AwayData.Sites.SelectMany(x => x.Fights).All(f => results.GetValueOrDefault($"{f.Id}:won") + results.GetValueOrDefault($"{f.Id}:held") > 0) && results.Keys.Any(k => k.EndsWith(":driven")), string.Join(" ", results.OrderBy(r => r.Key).Select(r => $"{r.Key}={r.Value}")) + $" hp lost {hurt} downs {downs} rounds {rounds}");
        Check("fights: moving, shooting, hitting, keeping down, searching, stripping, patching and breaking cover all happen", new[] { "move", "shoot", "strike", "hunker", "search", "salvage", "smash", "leave" }.All(kinds.Contains), string.Join(" ", kinds));
        Check("fights: sidearm, rifle, breaching gun, torch, wrench and axe are each used", new[] { "sidearm", "rifle", "breacher", "torch", "wrench", "axe" }.All(guns.Contains), string.Join(" ", guns));

        // a round, by hand
        var hand = AwayPilot.Begin(DescentTests.At(Ward.Mission, "ward_met", Expeditions.OpenFlag), "ward", "ward_porters");
        hand.StartFight("ward_breach");
        var f = hand.Fight;
        var me = f.Ours.First(u => u.Gun != null);
        var foe = f.Theirs.OrderByDescending(t => f.OddsOf(me, t).Final).First();
        int shown = f.OddsOf(me, foe).Final, feed = f.Feed.Count;
        bool shot = f.Shoot(me, foe);
        Check("fights: a shot costs the turn, is in the feed with its damage, and the odds shown are the odds thrown", shot && me.Ap == 0 && !f.Shoot(me, foe) && f.Feed.Count > feed && f.Feed.Last(b => b.Kind == "shoot").At == foe && shown is >= 5 and <= 95);
        Check("fights: holding the ward is four rounds, and it is said so", f.Def.Goal == "hold" && f.Def.Rounds == 4 && f.Def.Caches.Count == 2);
        int hits = 0, tries = 0;
        for (int seed = 1; seed <= 400; seed++)
        {
            var dice = new Dice(seed);
            tries++; if (dice.Chance(shown)) hits++;
        }
        Check("fights: over many throws a chance comes up as often as it says", Mathf.Abs(hits * 100f / tries - shown) < 8f, $"{hits}/{tries} at {shown}%");
    }

}
