using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>The nine rooms behind the sealed doors (v0.19): real places on the grid, each different, shut until they are paid for,
/// joined to their deck afterwards, and remembered.</summary>
public static class RoomTests
{
    public static void Pure()
    {
        var bad = new List<string>();
        var plans = TankLayout.Plan;
        var empty = new TankSim(1);
        var used = new Dictionary<string, HashSet<string>>();
        foreach (var plan in RoomPlans.All)
        {
            int room = Rooms.IndexOf(plan.Door);
            var g = plans[room];
            if (plan.Rows.Any(r => r.Length != g.Width)) bad.Add($"{plan.Door}: rows of different lengths");
            if (plan.Rows[0][0] != ' ' || plan.Rows[0][^1] != '#') bad.Add($"{plan.Door}: no chamfer on its far port corner");
            if (!g.Walkable(plan.Exit) || !(plan.Exit.X == g.Width - 1 || plan.Exit.Y == g.Height - 1)) bad.Add($"{plan.Door}: the way out is not a gap in a near wall");
            var floor = Cells(g).Where(g.Walkable).ToList();
            if (floor.Count < 24) bad.Add($"{plan.Door}: too cramped ({floor.Count} floor cells)");
            var reach = floor.Where(c => Pathfinder.FindPath(plans, GridPos.Of(room, plan.Exit), GridPos.Of(room, c)).Count > 0).ToHashSet();
            if (reach.Count != floor.Count) bad.Add($"{plan.Door}: {floor.Count - reach.Count} floor cells cannot be reached");
            foreach (var f in Rooms.Features(empty, room).ToList())
            {
                var at = new Vector2I(f["at"].AsGodotArray()[0].AsInt32(), f["at"].AsGodotArray()[1].AsInt32());
                var cells = plan.Rows[at.Y][at.X] == 'O' ? new[] { at, at + Vector2I.Left, at + Vector2I.Up, at - Vector2I.One } : plan.Rows[at.Y][at.X] == 'B' ? new[] { at, at + Vector2I.Up } : new[] { at };
                if (cells.Any(c => Rooms.At(empty, room, c) is not { } found || Sv.S(found, "id") != Sv.S(f, "id"))) bad.Add($"{plan.Door}: '{Sv.S(f, "id")}' does not answer on every cell it stands on");
                // the drowned engine is the one thing you reach over the water for
                if (!cells.Any(c => Cells(g).Any(n => reach.Contains(n) && (n - c).Abs() is var d && Mathf.Max(d.X, d.Y) <= (Sv.S(f, "id") == "engine" ? 2 : 1)))) bad.Add($"{plan.Door}: nobody can get to '{Sv.S(f, "id")}'");
            }
            used[plan.Door] = plan.Props.Values.Where(v => v != TankArt.Covered).ToHashSet();
        }
        Check("rooms: nine real rooms, every floor cell reachable from the door, everything in them within reach", bad.Count == 0 && RoomPlans.All.Length == 9, string.Join("; ", bad.Take(5)));

        // not copies of one another: at most a few things in common, never the same plan, walls or light
        bad.Clear();
        foreach (var a in RoomPlans.All)
        foreach (var b in RoomPlans.All.Where(b => string.CompareOrdinal(a.Door, b.Door) < 0))
        {
            int shared = used[a.Door].Intersect(used[b.Door]).Count();
            if (shared > 4 || shared * 2 > used[a.Door].Count) bad.Add($"{a.Door} and {b.Door} share {shared} machines");
            if (a.Rows.SequenceEqual(b.Rows) || a.BackWall == b.BackWall || a.LeftWall == b.LeftWall || a.Light == b.Light) bad.Add($"{a.Door} and {b.Door} are the same room");
        }
        Check("rooms: no two are alike in plan, walls, light or machines", bad.Count == 0, string.Join("; ", bad));
        Check("rooms: each has at least three things of its own that stand nowhere else in the hull", RoomPlans.All.All(p => used[p.Door].Count(v => v.StartsWith("props/room_") && used.All(o => o.Key == p.Door || !o.Value.Contains(v))) >= 3));

        var r = new StoryRig(5150);
        r.Morning(_ => OrderReply.Defy);
        var s = r.Sim;
        s.March.Done.Clear();
        s.Story.Flags.Remove(Rooms.Flag(CargoLift.Door)); // the tests start with the cargo lift mended, and so with its room open
        string At(int missions)
        {
            while (s.March.Done.Count < missions) s.March.Done.Add("test" + s.March.Done.Count);
            return string.Join(" ", TankLayout.Doors.Where(d => DoorQuests.Stage(s, d.id) != DoorStage.Sealed).Select(d => d.id));
        }
        var steps = new[] { At(0), At(1), At(2), At(3), At(4) };
        Check("rooms: all shut in Mission 1, then the crew may turn to them mission by mission", steps.SequenceEqual(new[] { "", "1c 3c 3d", "1a 1c 2b 3a 3c 3d", "1a 1b 1c 2a 2b 3a 3c 3d", "1a 1b 1c 2a 2b 3a 3b 3c 3d" }), string.Join(" / ", steps));
        // stripping the yard's welding cart pays for the next doors, so a crew without spares is never locked out for good
        Check("rooms: the yard's own welding cart holds the parts and the fuel for the next doors", Rooms.Features(Rooms.IndexOf("3c")).Any(f => Sv.F(Sv.D(f, "effects"), "spares") >= 2f && Sv.F(Sv.D(f, "effects"), "fuel") >= 2f));

        // the use of a thing: once, or once a day
        int mess = Rooms.IndexOf("2b"), annex = Rooms.IndexOf("1a");
        var piano = Rooms.Features(mess).First(f => Sv.S(f, "id") == "piano");
        foreach (var c in s.Living) c.Stress = 50f;
        Rooms.Card(s, mess, piano).Options[0].Apply();
        bool played = s.Living.All(c => c.Stress < 50f) && Rooms.Spent(s, mess, piano) && Rooms.Card(s, mess, piano).Options.Count == 1;
        s.Day++;
        bool again = !Rooms.Spent(s, mess, piano);
        var table = Rooms.Features(mess).First(f => Sv.S(f, "id") == "table");
        float food = s.Rations;
        Rooms.Card(s, mess, table).Options[0].Apply();
        s.Day++;
        Check("rooms: the piano plays once a day, the table is cleared once and for all", played && again && s.Rations == food + 4f && Rooms.Spent(s, mess, table));
        float odds = s.HitChanceAt(Aim.Radar), dark = s.HitChanceAt(Aim.Blind);
        Rooms.Card(s, annex, Rooms.Features(annex).First(f => Sv.S(f, "id") == "computer")).Options[0].Apply();
        Check("rooms: the annex computer helps the main guns for good, but never a shot into the dark", Mathf.IsEqualApprox(s.HitChanceAt(Aim.Radar), odds + GunTable.N("cannon", "bonus_annex")) && s.HitChanceAt(Aim.Blind) == dark);
    }

    /// <summary>Through the real scene: a door that is shut, the card, the room, walking in and out, and the deck keys.</summary>
    public static void Run(Main main)
    {
        main.StartScramble();
        foreach (var c in main.State.Crew) c.Status = CrewStatus.Boarded;
        main.StartTank();
        var t = main.Tank;
        if (t.Cycle.Phase == DayPhase.Morning) { if (t.Aegis.AwaitingReply) t.Aegis.Answer(OrderReply.Defy); t.Cycle.CloseTerminal(); }
        if (t.Cycle.Phase == DayPhase.Briefing) t.Cycle.EndBriefing();
        var s = t.Sim;
        t.CloseSheets();
        t.Select(null);
        var door = Bulkheads.All.First(d => d.Id == "1c");
        int room = Rooms.IndexOf("1c");
        var face = Iso.ToScreen(door.Cell) + new Vector2(0, -30);
        var who = t.Crew.First(c => c.IsHuman && !c.IsCommander && !c.IsDead);
        t.SetDeck(room);
        bool closed = t.CurrentDeck < 3 && Pathfinder.FindPath(t.Decks, who.GridPos, GridPos.Of(room, new(6, 5))).Count == 0;
        t.SetDeck(0);
        s.March.Done.Add("weapons_test");
        t.Click(face);
        t.Cycle.Choose(1); // ask the crew
        bool debate = t.Cycle.Phase == DayPhase.Event && t.Cycle.Current.Title == DoorQuests.Of("1c").Title && t.Cycle.Current.Voices.Count == 3 && !Rooms.Open(s, "1c");
        t.Cycle.Choose(0); // the torch
        while (t.Cycle.Phase == DayPhase.Event) t.Cycle.Choose(0);
        t.Click(face);
        bool working = t.Cycle.Phase == DayPhase.Event && !t.Cycle.Current.Options[1].Enabled && TankSigns.Under(t, face)?.Text.Contains("WORK 0 OF 1") == true;
        t.Cycle.Choose(t.Cycle.Current.Options.Count - 1);
        s.StaffCount = id => id == "magazine" ? 1 : 0;
        DoorQuests.Watch(s);
        t.Click(face);
        bool asked = debate && working && t.Cycle.Phase == DayPhase.Event && t.Cycle.Current.Options[1].Enabled;
        t.Cycle.Choose(1);
        bool inside = t.CurrentDeck == room && s.Story.Has(Rooms.Flag("1c")) && t.Cycle.Phase == DayPhase.Event;
        while (t.Cycle.Phase == DayPhase.Event) t.Cycle.Choose(0);
        Check("rooms: a shut door leads nowhere; opening it shows what is behind it and what was found", t.Planning && closed && asked && inside, $"{t.Cycle.Phase} {closed} {asked} {inside}");

        t.SetDeck(0);
        bool sign = TankSigns.Under(t, face)?.Text.Contains("CLICK TO GO IN") == true;
        t.Select(who);
        t.Click(face); // whoever is selected goes in with you
        Step(t.Tick, 60f, () => !who.IsMoving);
        bool walked = who.Deck == room && t.CurrentDeck == room;
        t.Click(Iso.ToScreen(new Vector2I(5, 7)));
        Step(t.Tick, 30f, () => !who.IsMoving);
        bool about = who.GridPos == new GridPos(room, 5, 7);
        t.Click(Iso.ToScreen(Rooms.Plan(room).Exit));
        Step(t.Tick, 30f, () => !who.IsMoving);
        Check("rooms: people walk in through the door, about the room and out again", sign && walked && about && who.Deck == 0 && who.Cell == Rooms.Front(room) && t.CurrentDeck == 0, $"{sign} {walked} {about} {who.GridPos}");

        // the deck keys belong to the three decks: from a room they step from the deck it is on
        t.Select(null);
        t.SetDeck(room);
        float zoom = t.View.Zoom;
        t.CycleDeck(1);
        bool next = t.CurrentDeck == 1;
        t.SetDeck(room);
        t.CycleDeck(-1);
        Check("rooms: Tab goes on from the deck the door is on, and the zoom is the player's", next && t.CurrentDeck == 2 && t.View.Zoom == zoom);

        t.SetDeck(room);
        float shells = s.Shells;
        var pallet = Iso.ToScreen(new Vector2I(3, 1)) + new Vector2(0, -10);
        bool named = TankSigns.Under(t, pallet)?.Text.Contains("SHELLS") == true;
        t.Click(pallet);
        if (t.Cycle.Phase == DayPhase.Event) t.Cycle.Choose(0);
        while (t.Cycle.Phase == DayPhase.Event) t.Cycle.Choose(0);
        Check("rooms: clicking a thing in there takes a look at it, and what it holds goes into the stores", named && s.Shells == shells + 3f && TankSigns.Under(t, pallet)?.Text.Contains("SEEN TO") == true);
        SaveGame.Delete();
    }

    static IEnumerable<Vector2I> Cells(DeckGrid g)
    {
        for (int y = 0; y < g.Height; y++)
        for (int x = 0; x < g.Width; x++) yield return new Vector2I(x, y);
    }
}
