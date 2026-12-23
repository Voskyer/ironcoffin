using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>v0.24: the trades at work, through the real scene. Shells travel from the magazine to a breech in somebody's arms, the galley cooks, the
/// medic dresses the wounded, and none of it touches a number.</summary>
public static class JobTests
{
    const double Dt = 1.0 / 30.0;
    static readonly CrewAction[] Trades = { CrewAction.Carry, CrewAction.Load, CrewAction.Cook, CrewAction.Chop, CrewAction.Treat };

    public static void Run(Main main)
    {
        Sheets();
        var t = MissionTests.Board(main);
        var (s, c) = (t.Sim, t.Cycle);
        c.StoryChance = 0f; c.BroadcastChance = 0f; s.ContactChance = 0f;
        t.Opening.Next(); t.Opening.Next(); t.Opening.Skip();
        t.TakeRoad(true);
        t.CommitRoad();
        Station(t, s);
        Kitchen(t);
        Sickbay(t);
        Dropped(t, s, c);
        SaveGame.Delete();
    }

    static void Sheets()
    {
        var bad = new List<string>();
        void Has(string id, CrewAction a, params Facing[] looks)
        {
            foreach (string look in new[] { id, id + "_u" })
                foreach (var f in looks)
                    if (CrewSheets.Find(look, a, f) is not { } sheet || sheet.FrameSize != 96 || sheet.Frames < 8) bad.Add($"{look} {a} {f}");
        }
        foreach (string id in new[] { "brandt", "volkova" }) { Has(id, CrewAction.Carry, Facings.All); Has(id, CrewAction.Load, Facing.NE, Facing.NW); }
        Has("pereira", CrewAction.Cook, Facing.NE); Has("pereira", CrewAction.Chop, Facing.SW); Has("tanaka", CrewAction.Treat, Facings.All);
        Check("jobs: the gunners, the cook and the medic have painted clips in boarding clothes and in uniform", bad.Count == 0, string.Join("; ", bad));
        bad.Clear();
        foreach (var c in CrewRoster.Crewmates().Append(CrewRoster.Commander()))
            foreach (var a in Trades)
                foreach (var f in Facings.All)
                    if (CrewSheets.Find(c, a, f) == null) bad.Add($"{c.Id} {a} {f}");
        Check("jobs: everybody else has something to show for every trade: their own walk or arm work, with the shell laid in their arms", bad.Count == 0, string.Join("; ", bad.Take(5)));
    }

    /// <summary>The guns, while the clock stands and everybody is at battle stations.</summary>
    static void Station(TankScene t, TankSim s)
    {
        s.Shells = Mathf.Max(s.Shells, 3f);
        var (shells, heat, noise) = (s.Shells, s.Heat, s.Noise);
        var bad = new List<string>();
        var loaded = new HashSet<string>();
        var carried = new HashSet<string>();
        for (int i = 0; i < 90 * 30; i++)
        {
            t.Tick(Dt);
            var guns = new HashSet<GridPos>();
            foreach (var p in t.Crew.Where(p => p.IsHuman))
            {
                if (p.Burdened) { carried.Add(p.Id); if (p.IsMoving && p.Anim.Action != CrewAction.Carry) bad.Add($"{p.Id} walks with a shell as {p.Anim.Action}"); }
                if (p.Checking is not { Act: CrewAction.Load } ram) continue;
                loaded.Add(p.Id);
                var gun = t.Stations.FirstOrDefault(g => g.Id is "cannon" or "cannon2" or "mortar" && g.Deck == p.Deck && g.Access.Contains(p.Cell));
                if (gun == null || t.Decks[p.Deck].At(p.Cell + (Vector2I)ram.Look.Grid()) != gun.Prop) bad.Add($"{p.Id} loads nothing at {p.Cell}");
                if (!guns.Add(p.GridPos)) bad.Add("two at one breech");
            }
            foreach (string post in new[] { "cannon", "cannon2", "magazine" })
                if (i > 600 && t.Crew.Any(p => p.AssignedStation == post) && s.StaffCount(post) == 0) bad.Add(post + " counts as empty while its crew fetch a shell");
        }
        Check("jobs: shells are carried from the magazine to the guns and rammed into a breech", bad.Count == 0 && loaded.Count >= 2 && loaded.IsSubsetOf(carried), $"carried by {string.Join(" ", carried)}, loaded by {string.Join(" ", loaded)} {string.Join("; ", bad.Distinct().Take(3))}");
        Check("jobs: it is for show: no shell is spent, no heat, no noise", s.Shells == shells && s.Heat == heat && s.Noise == noise);
    }

    static void Kitchen(TankScene t)
    {
        var cook = t.Crew.First(p => p.Id == "pereira");
        var seen = Watch(t, cook, Zone.Habitat, 80f);
        var kitchen = t.StationById("replicator");
        Check("jobs: the cook works at the stove and at the board", seen.Contains(CrewAction.Cook) && seen.Contains(CrewAction.Chop) && kitchen.Deck == cook.Deck, string.Join(" ", seen));
    }

    static void Sickbay(TankScene t)
    {
        var medic = t.Crew.First(p => p.Id == "tanaka");
        var hurt = t.Crew.First(p => p.Id == "kessler");
        var seen = Watch(t, medic, Zone.Habitat, 50f);
        bool dressings = seen.Contains(CrewAction.Treat);
        // somebody on the cot: the medic turns to them
        var bay = t.StationById("medbay");
        hurt.AssignedStation = null; hurt.Post = null; hurt.Zone = Zone.OffDuty;
        hurt.PlaceAt(bay.Deck, bay.Access[1]);
        bool faced = false;
        for (int i = 0; i < 90 * 30 && !faced; i++)
        {
            hurt.Activity = Activity.Treatment; // hold them there: planning would let them get up
            hurt.Stop();
            hurt.PlaceAt(bay.Deck, bay.Access[1]);
            t.Tick(Dt);
            faced = medic.Checking is { Act: CrewAction.Treat } look && medic.Cell == bay.Access[0] && look.Look == Facing.NW && t.Patient == hurt;
        }
        hurt.Activity = Activity.Idle;
        Check("jobs: the medic winds dressings, and turns to whoever is on the cot", dressings && faced, $"{dressings} {faced}");
    }

    static HashSet<CrewAction> Watch(TankScene t, CrewMember who, Zone zone, float seconds)
    {
        who.Zone = zone;
        who.AssignedStation = null; who.Post = null;
        who.PlaceAt(zone.Deck(), t.StationById("medbay").Access[0]);
        var seen = new HashSet<CrewAction>();
        for (float s = 0; s < seconds; s += (float)Dt) { t.Tick(Dt); if (who.Anim.Settled && !who.IsMoving) seen.Add(who.Anim.Action); }
        return seen;
    }

    static void Dropped(TankScene t, TankSim s, DayCycle c)
    {
        bool Busy() => t.Crew.Any(p => p.Burdened);
        for (int i = 0; i < 120 * 30 && !Busy(); i++) t.Tick(Dt);
        bool was = Busy();
        c.WatchDelay = 2.4f;
        t.EndDay();
        t.Tick(Dt);
        bool clear = !Busy() && t.Crew.All(p => !p.IsHuman || !t.AtJob(p));
        bool begun = false;
        for (int i = 0; i < 60 && c.Phase == DayPhase.Resolving && s.Watch == 0; i++) { t.Tick(Dt); begun |= t.Crew.Any(p => p.Burdened); }
        Check("jobs: when the watch is called everybody drops what they carry, and nothing is begun that the watch is too short for", was && clear && !begun, $"{was} {clear} {begun}");
    }
}
