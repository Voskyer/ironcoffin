using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Mercy;
using IronCoffin.Phase2;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>The Small Mercy's last day (v0.21): the march to her, what is never seen, the 90 seconds behind the lift door, and who is aboard afterwards.</summary>
public static class MercyTests
{
    const float Dt = 1f / 30f;

    /// <summary>Plays the run the way a hand on the keys would: walk to a cell, hold [E], walk on.</summary>
    public sealed class Bot
    {
        public readonly MercyRun Run;
        public Bot(MercyRun run) { Run = run; run.Start(); }
        bool Stuck;

        public bool Go(Vector2I to, float most = 30f)
        {
            for (float t = 0f; t < most && !Run.Done; t += Dt)
            {
                if (Run.Cmdr.Pos.DistanceTo(to) < 0.12f) return true;
                var path = Run.Cmdr.Cell == to ? null : Pathfinder.FindPath(new[] { Run.Grid }, Run.Cmdr.GridPos, GridPos.Of(0, to));
                if (path is { Count: 0 }) { Run.Tick(Dt, Vector2.Zero, false); continue; } // shut in: wait for the door
                // square up on the cell before turning a corner, as a hand on the keys does
                Vector2 next = path == null || Run.Cmdr.Pos.DistanceTo(Run.Cmdr.Cell) > 0.2f && Stuck ? to == Run.Cmdr.Cell ? to : Run.Cmdr.Cell : path[0].Cell;
                var was = Run.Cmdr.Pos;
                Run.Tick(Dt, (next - Run.Cmdr.Pos).Normalized(), false);
                Stuck = Run.Cmdr.Pos.DistanceTo(was) < 0.02f ? true : Run.Cmdr.Pos.DistanceTo(Run.Cmdr.Cell) > 0.2f && Stuck;
            }
            return false;
        }

        public void Hold(System.Func<bool> until, float most = 60f) { for (float t = 0f; t < most && !Run.Done && !until(); t += Dt) Run.Tick(Dt, Vector2.Zero, true); }
        public void Wait(System.Func<bool> until, float most = 120f) { for (float t = 0f; t < most && !Run.Done && !until(); t += Dt) Run.Tick(Dt, Vector2.Zero, false); }
        public void Do(string id) { if (Run.Job(id) == null) return; Go(MercyPlan.Places[id].at); Hold(() => Run.Job(id).Finished); }

        /// <summary>Hask first, then the door, then everybody, the captain last.</summary>
        public Bot Best()
        {
            Do("hask");
            Go(MercyPlan.Door + Vector2I.Down);
            Hold(() => Run.DoorOpen);
            foreach (string id in new[] { "renn", "log", "wick", "goat", "marrow" }) Do(id);
            Go(MercyPlan.Hatch[1]);
            Wait(() => Run.Wait == "");
            Run.Seal();
            return this;
        }
    }

    public static StoryRig Rig(int seed)
    {
        var r = new StoryRig(seed);
        r.Sim.ContactChance = 0f; r.Cycle.StoryChance = 0f; r.Cycle.BroadcastChance = 0f;
        r.Morning(_ => OrderReply.Defy);
        return r;
    }

    public static void Pure()
    {
        Plan();
        Runs();
        Road();
        MercyRoll.Force = MercyRoll.Everyone(); // who is alive is MercyLootTests' business
        After();
        MercyRoll.Force = null;
    }

    static void Plan()
    {
        var shut = MercyPlan.Build(false);
        var open = MercyPlan.Build(true, MercyPlan.Lurches.SelectMany(l => l.falls).ToDictionary(f => f.cell, f => f.piece));
        bool Reach(DeckGrid g, Vector2I to) => Pathfinder.FindPath(new[] { g }, GridPos.Of(0, MercyPlan.Start), GridPos.Of(0, to)).Count > 0;
        var beyond = MercyPlan.Places.Where(p => p.Value.at.Y < MercyPlan.Bulkhead).Select(p => p.Key).ToList();
        Check("small mercy: only the lift door leads forward, and three of them, the goat and both books are behind it",
            beyond.Count == 6 && beyond.All(id => !Reach(shut, MercyPlan.Places[id].at)) && Reach(shut, MercyPlan.Places["hask"].at) && MercyPlan.Cutters.All(c => Reach(shut, c)));
        Check("small mercy: with the door cut and everything that falls on the floor, everybody can still be reached",
            MercyPlan.Places.Values.All(p => Reach(open, p.at) && open.IsProp(p.by.X, p.by.Y)) && MercyPlan.Hatch.Take(3).All(h => open.At(h) == 'H'));
        var bad = new List<string>();
        for (int y = 0; y < shut.Height; y++)
        for (int x = 0; x < shut.Width; x++)
        {
            var c = new Vector2I(x, y);
            string here = shut.IsWall(x, y) ? MercyPlan.Wall(shut, c) : shut.IsProp(x, y) ? MercyPlan.Prop(shut, c) : null;
            if (here == null) continue;
            if (!Art.Exists(here)) bad.Add("no picture " + here);
            if (here.EndsWith("wall_low")) continue;
            foreach (var n in new[] { c + Vector2I.Right, c + Vector2I.Down })
                if ((shut.IsWall(n.X, n.Y) ? MercyPlan.Wall(shut, n) : shut.IsProp(n.X, n.Y) ? MercyPlan.Prop(shut, n) : null) == here) bad.Add($"{here} twice at {c}");
        }
        foreach (string id in MercyBook.Ids) if (!Art.Exists("mercy/" + id)) bad.Add("no picture of " + id);
        Check("small mercy: every wall and piece of wreckage has its picture, and no two neighbours are the same", bad.Count == 0, string.Join("; ", bad.Take(5)));
        var words = MercyBook.People;
        Check("small mercy: five to bring out, each with something to shout, to say aboard and to do at night",
            words.Count == 5 && words.All(p => new[] { "call", "need", "done", "out", "lost", "gone", "was_gone", "called", "work" }.All(k => Sv.S(p, k) != "") && DataFile.Strings(p, "talk").Length >= 3));
        string seen = Json.Stringify(DataFile.Files("res://data/aegis/", new()).First(f => f.file.EndsWith("events_mercy.json")).root).ToLowerInvariant();
        Check("the thing outside: no card ever says what it looks like", new[] { "its legs", "its head", "its arm", "its eye", "silhouette", "its shape was", "we saw it", "its guns" }.All(w => !seen.Contains(w)) && seen.Contains("you do not see it"));
    }

    static void Runs()
    {
        var idle = new Bot(new MercyRun(new[] { "reyes", "tanaka" }));
        float through = -1f;
        idle.Go(MercyPlan.Hatch[1]);
        idle.Wait(() => { if (idle.Run.DoorOpen && through < 0f) through = MercyRun.Duration - idle.Run.TimeLeft; return false; });
        Check("rescue: left alone, the two who came along cut the lift door in about 50 seconds, and nobody gets out by themselves",
            through is > 45f and < 56f && idle.Run.Done && idle.Run.Result.Saved.Count == 0 && !idle.Run.Result.Dragged && idle.Run.Job("renn").Part is > 0.3f and < 1f, $"{through:0.0}");

        var best = new Bot(new MercyRun(new[] { "reyes", "tanaka" })).Best();
        var r = best.Run;
        Check("rescue: free Hask, cut with them, and all five and the log book come out with time on the clock",
            r.Done && r.Result.Saved.Count == 5 && r.Result.Log && !r.Result.Dragged && r.TimeLeft is > 3f and < 45f, $"{r.Result.Saved.Count} saved, {r.TimeLeft:0.0} s left");

        var slow = new Bot(new MercyRun(new[] { "reyes", "tanaka" }));
        slow.Wait(() => slow.Run.DoorOpen);
        float before = slow.Run.TimeLeft;
        slow.Go(MercyPlan.Places["wick"].at);
        float walked = before - slow.Run.TimeLeft;
        before = slow.Run.TimeLeft;
        slow.Hold(() => slow.Run.Job("wick").Finished);
        bool valve = before - slow.Run.TimeLeft is > MercyRun.ValveCost and < MercyRun.ValveCost + 3f;
        bool refused = !slow.Run.Seal() && !slow.Run.Done;
        slow.Do("marrow");
        float load = slow.Run.TimeLeft;
        Vector2 from = slow.Run.Cmdr.Pos;
        slow.Go(new Vector2I(6, 5));
        float pace = from.DistanceTo(slow.Run.Cmdr.Pos) / Mathf.Max(0.01f, load - slow.Run.TimeLeft);
        slow.Wait(() => false);
        Check("rescue: Wick's valve costs twelve seconds, the captain is carried at a walk, and the hatch will not shut from the far end",
            valve && refused && pace is > 0.7f and < 1.9f && walked > 1f, $"pace {pace:0.00}");
        Check("rescue: at 00:00 a Commander who is still inside is dragged out alive, and whoever was on his back is not saved",
            slow.Run.Done && slow.Run.Result.Dragged && !slow.Run.Result.Saved.Contains("marrow") && slow.Run.Result.Saved.Contains("wick"));

        var lurch = new Bot(new MercyRun(new[] { "reyes", "tanaka" }));
        lurch.Wait(() => lurch.Run.TimeLeft < 20f);
        Check("rescue: the hull settles twice, wreckage comes down on fixed cells, and never on anybody",
            lurch.Run.Fallen.Count >= 4 && lurch.Run.Party.Concat(new[] { lurch.Run.Cmdr }).All(c => lurch.Run.Grid.Walkable(c.Cell)));
    }

    static void Road()
    {
        var r = Rig(7101);
        var s = r.Sim;
        s.Story.Flags.Add("ally_met");
        var call = StoryData.Card(s, StoryData.Event("ally_distress"));
        call.Options[0].Apply();
        var motion = HullMotion.Of(s, r.Cycle);
        bool set = s.March.Detour == 2 && !s.March.HasMission && s.March.Walking(s) && s.March.Status(s).StartsWith("OFF THE ROAD") && motion == HullState.Ready;
        s.SetSilentRunning(true);
        float hull = s.Hull;
        s.ResolveWatch();
        bool held = s.March.Detour == 2 && HullMotion.HeldSilent(s) && s.Hull == hull;
        s.SetSilentRunning(false);
        var copy = new TankSim(5);
        copy.Restore(s.Capture(), _ => null);
        s.ResolveWatch();
        bool half = s.March.Detour == 1 && s.Events.Count == 0;
        s.ResolveWatch();
        Check("distress: answering it takes the hull two watches off the road, with or without a mission, and Silent Running holds her",
            set && held && half && s.March.Detour == 0 && s.Events.Count == 1 && s.Events.Peek().Title == StoryData.Event("mercy_arrival").Title && !s.Threat.Active, $"{set} {held} {half} {s.Events.Count}");
        Check("distress: a save made on the way there loads with the way still to go", copy.March.Detour == 2 && copy.March.DetourThen == "mercy_arrival");

        var on = Rig(7102);
        on.Sim.GiveMission("relay_mast");
        on.Sim.March.Take(on.Sim.March.Map.Shortest);
        on.Sim.Commit();
        int left = on.Sim.March.WatchesLeft;
        Effects.Apply(on.Sim, StoryData.Event("ally_distress").Options[0].Effects);
        on.Sim.ResolveWatch(); on.Sim.ResolveWatch();
        Check("distress: the mission's road waits where it was left while she is away from it", on.Sim.March.WatchesLeft == left && on.Sim.March.Detour == 0 && on.Sim.March.Underway);
    }

    static void After()
    {
        TankSim Down(params string[] picks)
        {
            var r = Rig(7200 + picks.Length);
            var s = r.Sim;
            s.Rations = 40f; s.Water = 40f;
            s.Story.Flags.Add("ally_met");
            s.Raise("mercy_arrival");
            int Pick(GameEvent c) { int i = c.Options.FindIndex(o => o.Enabled && picks.Any(o.Label.StartsWith)); return i >= 0 ? i : c.Options.FindIndex(o => o.Enabled); }
            r.Night(c => Pick(c));
            return s;
        }
        var kept = Down();
        float ammo = kept.Ammo;
        bool aboard = kept.Story.Has("mercy_down") && kept.Story.Has("mercy_aboard") && kept.Passengers.Count() == 5 && Mathf.IsEqualApprox(kept.MercyPlates, 4.5f)
            && kept.Story.Dossier.Any(d => d.Id == "mercy_run") && kept.Story.Dossier.Any(d => d.Id == "mercy_log") && kept.Story.Due.Any(d => d.id == "41-PERSONS") && !kept.Story.Has("ally_lost");
        Check("aftermath: taken in, the five of them are aboard, eat four and a half plates, are filed, and A.E.G.I.S. will ask about them", aboard, $"{kept.Passengers.Count()} {kept.MercyPlates}");
        float food = kept.FoodIssue;
        kept.Heat = 60f;
        MercyBook.Night(kept);
        Check("aftermath: they work for their plates every night (shot, a cooler core, a quieter road, calmer people)", kept.Ammo == ammo + 1f && kept.Heat == 54f && kept.March.Calm >= 2 && food >= kept.Living.Count() + 4.5f - 0.01f);
        Effects.Apply(kept, StoryData.Order("41-PERSONS").Obey.Effects);
        Check("aftermath: obeying 41-PERSONS hands them over, and only then", !kept.Passengers.Any() && kept.Story.Has("ally_turned") && kept.MercyPlates == 0f);

        var west = Down("OPEN THE HATCH", "GIVE THEM WHAT");
        var told = Down("OPEN THE HATCH", "REPORT THEM");
        var shut = Down("NOBODY LEAVES");
        Check("aftermath: or they are sent west with food, or reported, or never fetched at all; every way is the Commander's",
            west.Story.Has("ally_free") && !west.Passengers.Any() && told.Story.Has("ally_turned") && shut.Story.Has("ally_lost") && shut.Story.Has("mercy_left") && !shut.Story.Has("mercy_saved_renn"));

        var few = Rig(7300).Sim;
        var some = new MercyResult { Dragged = true };
        some.Saved.UnionWith(new[] { "renn", "goat" });
        float health = few.Living.First(c => c.IsCommander).Health;
        MercyBook.Settle(few, some);
        var none = Rig(7301).Sim;
        MercyBook.Settle(none, new MercyResult());
        Check("aftermath: the card that follows counts who came out, and names who did not",
            few.Events.Peek().Title == StoryData.Event("mercy_after_some").Title && few.Events.Peek().Body.Contains("RENN and THE QUARTERMASTER") && few.Events.Peek().Body.Contains("Tobin Hask was holding the door")
            && none.Events.Peek().Title == StoryData.Event("mercy_after_none").Title && few.Living.First(c => c.IsCommander).Health == health - 18f);
        foreach (var c in kept.Living.Where(c => !c.IsCommander))
            if (CrewVoices.Voices[c.Id].Talk.GetValueOrDefault("mercy") is not { Length: >= 2 }) Check($"aftermath: {c.Id} has something to say about it", false);
    }

    // ---------- through the real scene ----------
    public static void Run(Main main)
    {
        MercyRoll.Force = MercyRoll.Everyone();
        try { Scene(main); } finally { MercyRoll.Force = null; }
    }

    static void Scene(Main main)
    {
        main.StartScramble();
        foreach (var c in main.State.Crew) c.Status = CrewStatus.Boarded;
        main.StartTank();
        var t = main.Tank;
        var s = t.Sim;
        if (t.Aegis.AwaitingReply) t.Aegis.Answer(OrderReply.Defy);
        t.Cycle.CloseTerminal();
        while (t.Cycle.Briefing.Current is { } line) t.Cycle.Briefing.Answer(line, 0);
        t.Cycle.EndBriefing();
        t.Tick(Dt);
        while (t.Cycle.Phase == DayPhase.Event) t.Cycle.Choose(t.Cycle.Current.Options.Count - 1);
        if (t.Cycle.Phase != DayPhase.Planning) { Check("rescue scene: the hull is in planning to start from", false, t.Cycle.Phase.ToString()); return; }
        var heard = new List<string>();
        void Ear(string name) => heard.Add(name);
        s.Rations = 40f; s.Water = 40f;
        t.Cycle.Interrupt(StoryData.Card(s, StoryData.Event("mercy_falls")));
        t.Cycle.Choose(0);
        bool read = t.Away == null && t.Cycle.Phase == DayPhase.Event; // the card that sends them is read to the end first
        t.Cycle.Choose(0);
        t.Tick(Dt);
        var away = t.Away;
        bool gone = away != null && !t.Visible && t.ProcessMode == Node.ProcessModeEnum.Disabled && t.FindChildren("*", nameof(CanvasLayer), true, false).OfType<CanvasLayer>().All(l => !l.Visible);
        Check("rescue scene: going through her hatch puts the hull and all its panels away", gone && read);
        if (away == null) return;
        Audio.Sfx.I.Played += Ear;
        bool waits = !away.Run.Started;
        away.Tick(1f);
        waits &= away.Run.TimeLeft == MercyRun.Duration;
        away.Begin();
        var bot = new Bot(away.Run);
        bot.Do("hask");
        for (int i = 0; i < 300; i++) { away.DebugMove = Vector2.Zero; away.Tick(Dt); }
        bool torch = Audio.Sfx.I.Sounding("mercy_torch") && heard.Contains("mercy_step") && !heard.Any(TankScene.MarchSounds.Contains);
        Check("rescue scene: the clock waits for the player, then there is a torch and one far-off step, and no footfall of our own", waits && torch, string.Join(" ", heard.Distinct()));
        float rumble = Settings.Rumble;
        Settings.Rumble = 0f;
        var cam = away.GetChildren().OfType<Camera2D>().First();
        bool still = true;
        for (int i = 0; i < 400 && !away.Run.DoorOpen; i++) { away.DebugHold = false; away._Process(Dt); still &= cam.Offset == Vector2.Zero; }
        Settings.Rumble = rumble;
        Check("rescue scene: with HULL RUMBLE at OFF the picture does not move, whatever comes down", still);
        bot.Best();
        for (int i = 0; i < 90 && t.Away != null; i++) away.Tick(Dt);
        Audio.Sfx.I.Played -= Ear;
        for (int i = 0; i < 5; i++) t.Tick(Dt);
        bool back = t.Away == null && t.Visible && t.ProcessMode == Node.ProcessModeEnum.Inherit && t.CurrentDeck == Outing.Deck && t.Cycle.Phase == DayPhase.Event && t.Cycle.Current.Title.StartsWith("EVERYBODY");
        Check("rescue scene: when the hatch shuts the hull is back as it was, in the cargo lock where the lift comes up, with the card of who came out", back, $"{t.Cycle.Phase} {t.Cycle.Current?.Title}");
        t.Cycle.Choose(0);
        while (t.Cycle.Phase == DayPhase.Event) t.Cycle.Choose(0);
        t.SetDeck(Passengers.Deck);
        t.Select(null);
        var grid = t.Decks[Passengers.Deck];
        bool room = Passengers.Cells.Values.All(grid.Walkable) && Passengers.Cells.Values.All(c => t.Stations.All(st => st.Deck != Passengers.Deck || !st.Access.Contains(c)));
        t.Click(Iso.ToScreen(Passengers.Cells["marrow"]) + new Vector2(0, -20));
        bool card = t.Cycle.Phase == DayPhase.Event && t.Cycle.Current.Title.Contains("MARROW");
        if (card) { t.Cycle.Choose(0); }
        Check("passengers: they stand on Deck 2 out of everybody's way, and the Commander can sit with each once a day", room && card && s.Passengers.Count() == 5 && !Passengers.Card(s, "marrow").Options[0].Enabled);
        var saved = new TankSim(5);
        saved.Restore(s.Capture(), _ => null);
        SaveGame.Delete();
        Check("passengers: a saved game still has them aboard", saved.Passengers.SequenceEqual(s.Passengers) && saved.MercyPlates == s.MercyPlates);
    }
}
