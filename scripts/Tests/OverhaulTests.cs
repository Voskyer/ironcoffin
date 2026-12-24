using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase1;
using IronCoffin.Phase2;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>v0.11 without a scene: the shape of the decks, the guns, the suits, and talking to people.</summary>
public static class OverhaulTests
{
    public static void Run()
    {
        Plans();
        Guns();
        Talking();
        StewardTalk();
    }

    static CrewMember Who(TankSim s, string id) => s.Humans.First(c => c.Id == id);

    static void Plans()
    {
        Check("phase 1: the scramble is 90 seconds", ShipScene.Duration == 90f);
        var decks = TankLayout.BuildAll(); // stations stand in rooms too since the cargo lift moved into 3-D
        var stations = TankLayout.BuildStations();
        var bad = new List<string>();
        for (int d = 0; d < Rooms.First; d++)
        {
            var g = decks[d];
            var room = Cells(g).Where(c => g.At(c) is not ('#' or ' ')).ToList();
            int box = (room.Max(c => c.X) - room.Min(c => c.X) + 1) * (room.Max(c => c.Y) - room.Min(c => c.Y) + 1);
            if (box - room.Count < 12) bad.Add($"deck {d + 1} is a plain box");
            // machines, racks and gear that touch no wall: the room is furnished, not lined
            int inner = room.Count(c => g.IsProp(c.X, c.Y) && g.At(c) != 'L' && !Around(c).Any(n => g.IsWall(n.X, n.Y)));
            if (inner < 8) bad.Add($"deck {d + 1} has only {inner} fixtures away from the walls");
            // every bare floor cell can be walked to from the lift
            var lift = room.First(c => g.At(c) == 'L');
            foreach (var c in room.Where(c => g.Walkable(c) && Pathfinder.FindPath(decks, GridPos.Of(d, lift), GridPos.Of(d, c)) is null or { Count: 0 } && c != lift)) bad.Add($"deck {d + 1} {c} is cut off");
        }
        Check("layout: no deck is a rectangle, the middle of each is furnished, and no floor is cut off", bad.Count == 0, string.Join("; ", bad.Take(5)));

        bad.Clear();
        foreach (var s in stations)
            foreach (var a in s.Access)
            {
                var g = decks[s.Deck];
                if (!g.Walkable(a)) bad.Add($"{s.Id} {a} not walkable");
                if (!Around(a).Any(n => g.At(n) == s.Prop || s.Prop == 'B' && g.At(n) == 'Y')) bad.Add($"{s.Id} {a} touches no {s.Prop}");
            }
        bad.AddRange(stations.SelectMany(s => s.Access.Select(a => (s.Deck, a))).GroupBy(k => k).Where(k => k.Count() > 1).Select(k => $"{k.Key} shared"));
        Check("layout: every place to stand is on the floor, beside its station, and belongs to one station", bad.Count == 0, string.Join("; ", bad.Take(5)));

        string[] guns = { "cannon", "cannon2", "magazine", "mortar", "mgport", "mgstar", "torpedo", "mgbelly", "mines", "cbrn" };
        Check("ordnance: two cannons, magazine, mortar, three bolters, torpedoes, mine chute and suit rack are all stations somebody can be posted to",
            guns.All(id => stations.Any(s => s.Id == id && !s.Living) && AutoDuty.ZoneOf(id) != null));
        var heroes = stations.Where(s => guns.Contains(s.Id)).Select(s => string.Join("+", s.Hero.Select(h => TankArt.PropTile(s.Deck, h)).Where(t => t != TankArt.Covered))).ToList();
        Check("ordnance: no two of them are drawn with the same machine", heroes.Distinct().Count() == guns.Length && heroes.All(h => h != ""), string.Join(" ", heroes));
        Check("home: a bunk each for eleven, two of them in the double bunks, three showers and two basins", stations.First(s => s.Id == "bunks").Access.Length == 11
            && CrewPoses.Showers.Count == 3 && stations.First(s => s.Id == "washroom").Access.Length == 5);
        Check("chairs: war table, sonar, terminal and radio each have their own, all different, with a back that is drawn over the sitter",
            new[] { "wartable", "radar", "terminal", "radio" }.All(id => stations.First(s => s.Id == id).Access.Any(CrewPoses.Chairs.ContainsKey))
            && CrewPoses.Chairs.Values.Distinct().Count() == CrewPoses.Chairs.Count && CrewPoses.Chairs.Values.All(c => Art.Exists("props/" + c) && Art.Exists($"props/{c}_back")));
        Check("rounds: every deck has at least 20 places worth inspecting", Enumerable.Range(0, 3).All(d => InspectSpots.On(d).Count >= 20), string.Join(",", Enumerable.Range(0, 3).Select(d => InspectSpots.On(d).Count)));
    }

    static IEnumerable<Vector2I> Around(Vector2I c) => new[] { c + Vector2I.Up, c + Vector2I.Down, c + Vector2I.Left, c + Vector2I.Right };

    static IEnumerable<Vector2I> Cells(DeckGrid g) => Enumerable.Range(0, g.Height).SelectMany(y => Enumerable.Range(0, g.Width).Select(x => new Vector2I(x, y)));

    static void Guns()
    {
        var r = new StoryRig(4242);
        r.Morning(_ => OrderReply.Defy);
        var s = r.Sim;
        var manned = new HashSet<string>();
        s.StaffCount = id => manned.Contains(id) ? 1 : 0;
        s.Shells = 5f; s.Ammo = 3f;
        bool none = s.CanFire;
        manned.Add("scope"); float eye = s.HitChanceAt(Aim.Marked); bool byEye = s.CanFire;
        manned.Add("cannon"); float both = s.HitChanceAt(Aim.Marked);
        manned.Remove("scope"); float hand = s.HitChanceAt(Aim.Radar);
        Check("cannon: nobody on it cannot fire; the scope or the breech can; both together shoot best", !none && byEye && s.CanFire && both > eye && eye > hand && hand > 0f, $"{hand} {eye} {both}");
        manned.Add("magazine");
        Check("magazine: a loader makes the gun quicker on target", s.HitChanceAt(Aim.Radar) > hand);

        Check("bolters: each covers its own half of the horizon", TankSim.BolterFor(270f) == "mgport" && TankSim.BolterFor(90f) == "mgstar" && TankSim.BolterFor(-10f) == "mgport");
        void Hit() { s.Noise = 40f; s.Threat.Active = true; s.Threat.Distance = 5f; s.Threat.Bearing = 90f; s.ResolveThreat(); }
        float Lost() { float hull = s.Hull = 90f; Hit(); return hull - s.Hull; }
        manned.Clear();
        float open = Lost();
        manned.Add("mgport"); float wrongSide = Lost();
        manned.Add("mgstar"); float ammo = s.Ammo, covered = Lost();
        Check("bolters: a gunner on the right side halves a hull impact and spends ammo; the wrong side does not", open == 12f && wrongSide == 12f && covered == 6f && s.Ammo == ammo - 1f, $"{open} {wrongSide} {covered}");
        manned.Clear(); manned.Add("mgbelly");
        Check("belly gun: reaches anything on the hull", Lost() == 6f);
        manned.Clear(); manned.Add("torpedo");
        Hit();
        string torpedo = s.WhyNot("torpedo");
        s.Shells = 1f;
        Hit();
        string dry = s.WhyNot("torpedo");
        Check("torpedo: its key works with somebody at the rack and two shells, not with one", torpedo == "" && dry != "");
        s.Threat.Active = false;

        // people find the guns by themselves
        s.Shells = 6f; s.Ammo = 6f; s.Heat = 20f; s.Rations = 60f; s.SuitDays = 3; s.PackedDay = s.Day;
        foreach (var c in s.Humans) { c.Zone = Zone.Command; c.Shift = ShiftKind.Day; c.Resentment = 0f; }
        AutoDuty.Plan(s, 0);
        bool quiet = s.Humans.All(c => c.AssignedStation is not ("cannon" or "mgport" or "mgstar" or "magazine"));
        s.Threat.Active = true; s.Threat.Distance = 50f; s.Threat.Bearing = 90f;
        AutoDuty.Plan(s, 0);
        Check("duty: the guns stand empty on a quiet day, and are manned when something is out there (the bolter on its side only)", quiet
            && new[] { "cannon", "magazine", "mgstar" }.All(id => s.Humans.Any(c => c.AssignedStation == id)) && s.Humans.All(c => c.AssignedStation != "mgport"));
        s.Threat.Active = false;
    }

    static void Talking()
    {
        var r = new StoryRig(5151);
        r.Morning(_ => OrderReply.Defy);
        var s = r.Sim;
        var okafor = Who(s, "okafor"); var brandt = Who(s, "brandt");
        foreach (var c in s.Humans) { c.Trust = 60f; c.Resentment = 0f; c.Stress = 40f; c.Hunger = c.Thirst = c.Fatigue = 20f; }
        Check("talk: bios for all nine", s.Humans.All(c => CrewTalk.Bio(c).Length > 80));
        Check("talk: nobody can be asked about the Stewards while they are a secret, and Novak's file does not give it away",
            s.Humans.All(c => CrewTalk.For(s, c).All(t => t.Id != "stewards")) && !CrewTalk.FlawOf(s, Who(s, "novak")).Contains("Steward"));

        string first = s.Talks.Ask(s, okafor, "holding");
        float trust = okafor.Trust, stress = okafor.Stress;
        Check("talk: asking how somebody is holding up gets a line from their own file and helps a little", CrewTalk.Lines(okafor, "holding_ok").Contains(first) && trust > 60f && stress < 40f, first);
        Check("talk: not twice in a day, and the second try changes nothing", s.Talks.Ask(s, okafor, "holding") == null && okafor.Trust == trust && okafor.Stress == stress);
        Check("talk: the others can still be asked", s.Talks.Ask(s, brandt, "holding") is { } b && b != first);
        Check("talk: they answer for this morning's order", CrewTalk.Lines(okafor, "aegis_defied").Length == 2 && s.Talks.Ask(s, okafor, "aegis") is { } said && !said.Contains('{') && !CrewTalk.Lines(okafor, "aegis_none").Contains(said));
        Check("talk: reassurance and a stern order share one turn", s.Talks.Ask(s, okafor, "reassure") != null && s.Talks.Ask(s, okafor, "order") == null);
        float grudge = brandt.Resentment = 50f;
        string snap = s.Talks.Ask(s, brandt, "order");
        Check("talk: a stern order to somebody who resents you makes it worse", CrewTalk.Lines(brandt, "order_bad").Contains(snap) && brandt.Resentment > grudge && brandt.Trust < 60f);

        var copy = new TalkBook();
        copy.Restore(s.Talks.Capture());
        Check("talk: what was asked today survives a save", copy.Ask(s, okafor, "holding") == null);
        s.Day++;
        string again = s.Talks.Ask(s, okafor, "holding");
        Check("talk: tomorrow they can be asked again, and say something new", again != null && again != first, again);
        okafor.Stress = 90f; s.Day++;
        Check("talk: somebody at the end of their rope says so", CrewTalk.Lines(okafor, "holding_bad").Contains(s.Talks.Ask(s, okafor, "holding")));
        okafor.Health = 0f;
        Check("talk: the dead do not answer", s.Talks.Ask(s, okafor, "outside") == null);

        // every subject, every way it can go, for everyone: no unfilled {token} ever reaches the screen
        var bad = new List<string>();
        foreach (var c in s.Humans.Concat(s.Stewards))
            foreach (var t in CrewTalk.Subjects.Where(t => t.Suits(c)))
                foreach (string line in t.Variants.SelectMany(v => CrewTalk.Lines(c, v.Say)))
                    if (s.Fill(line, c) is var full && (full.Contains('{') || full.Trim() == "")) bad.Add($"{c.Id}/{t.Id}: {full}");
        Check("talk: every line fills in its names", bad.Count == 0, string.Join("; ", bad.Take(3)));
    }

    static void StewardTalk()
    {
        var r = new StoryRig(6161);
        r.Morning(_ => OrderReply.Obey);
        var s = r.Sim;
        var (cantor, warden) = (s.Stewards[0], s.Stewards[1]);
        Check("talk: a Steward that is switched off does not answer", s.Talks.Ask(s, cantor, "report") == null);
        s.DiscoverStewards(); s.ActivateStewards();
        Check("talk: once they are found the crew will talk about them", CrewTalk.For(s, Who(s, "novak")).Any(t => t.Id == "stewards") && s.Talks.Ask(s, Who(s, "novak"), "stewards") != null);
        string c = s.Talks.Ask(s, cantor, "trial"), w = s.Talks.Ask(s, warden, "trial");
        Check("talk: CANTOR answers in capitals, WARDEN never does", c != null && w != null && c == c.ToUpperInvariant() && w != w.ToUpperInvariant() && c != w, $"{c} / {w}");
        var shared = CrewTalk.Subjects.Where(t => t.For == "steward").SelectMany(t => t.Variants).SelectMany(v => CrewTalk.Lines(cantor, v.Say).Intersect(CrewTalk.Lines(warden, v.Say)));
        Check("talk: the two units share no line", !shared.Any());
        s.Day++; s.Story.Stage = StewardStage.Interfering;
        Check("talk: what they say turns with their stage", CrewTalk.Lines(cantor, "trial_wrong").Contains(s.Talks.Ask(s, cantor, "trial")) && s.Talks.Ask(s, cantor, "trial") == null);
    }
}
