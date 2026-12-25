using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Away;
using IronCoffin.Core;
using IronCoffin.Phase2;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>Smoke part `awayrun` (v0.34): the suit lockers, the rooms, a fight and the way home through the real scene; a save written in the middle of a room,
/// in the middle of a fight and after it, loaded with CONTINUE, for each Hale; a place reached from a road card, watched and unwatched.</summary>
public static class AwaySceneTests
{
    const double Dt = 1.0 / 30.0;
    static TankScene _t;
    static AwayScene Trek => _t.Trek;
    static string Showing => Trek?.Showing ?? "";

    static void Press(Key key) => _t._UnhandledInput(new InputEventKey { Pressed = true, Keycode = key, PhysicalKeycode = key });
    static void Tick(int n = 1) { for (int i = 0; i < n; i++) { if (_t.Trek != null) _t.Trek._Process(Dt); else _t._Process(Dt); } }
    static bool Until(Func<bool> done, int most = 4000) { for (int i = 0; i < most && !done(); i++) Tick(); return done(); }

    static TankSim Planning(Main main, bool female)
    {
        App.FemaleHale = female;
        main.StartScramble();
        foreach (var c in main.State.Crew) c.Status = CrewStatus.Boarded;
        main.StartTank();
        return Settle(main);
    }

    static TankSim Settle(Main main)
    {
        _t = main.Tank;
        var s = _t.Sim;
        (_t.Cycle.StoryChance, _t.Cycle.BroadcastChance, s.ContactChance, _t.Cycle.WatchDelay) = (0f, 0f, 0f, 0f);
        _t.ShowAway = true; _t.FastAway = true;
        return s;
    }

    /// <summary>Play on by rule until `stop` says so, or they are back aboard.</summary>
    static bool Drive(Func<bool> stop, Func<GameEvent, int> card = null, Func<AwayRun, int> node = null, int most = 6000)
    {
        for (int i = 0; i < most; i++)
        {
            if (stop()) return true;
            if (Trek == null) { Tick(); continue; }
            var run = Trek.Run;
            switch (Showing)
            {
                case "node": Trek.Pick(node?.Invoke(run) ?? run.Choices().FindLastIndex(c => c.Enabled)); break;
                case "card":
                    var cur = _t.Cycle.Current;
                    Trek.Pick(cur.After ? 0 : card?.Invoke(cur) ?? cur.Options.FindLastIndex(o => o.Enabled));
                    break;
                case "fight": if (Trek.FightReady) Trek.FightKey(run.Fight.Over ? "enter" : "a"); break;
                case "report": Trek.Pick(0); break;
            }
            Tick();
        }
        return stop();
    }

    static bool Reload(Main main, string who, string when)
    {
        bool can = _t.Cycle.CanSave;
        bool wrote = can && SaveGame.Write(_t);
        var old = _t;
        bool loaded = wrote && main.ContinueRun() && main.Tank != old;
        Check($"away scene ({who}): a save {when} is allowed, written, and CONTINUE loads it", can && wrote && loaded, $"can {can} wrote {wrote} {SaveGame.LastError}");
        if (loaded) Settle(main);
        return loaded;
    }

    public static void Run(Main main)
    {
        bool open = Expeditions.StartsOpen, female = App.FemaleHale;
        try
        {
            Expeditions.StartsOpen = false;
            Ward(main, false);
            Road(main);
            Ward(main, true);
        }
        finally { Expeditions.StartsOpen = open; App.FemaleHale = female; }
    }

    static TankSim Ready(Main main, bool female)
    {
        var s = Planning(main, female);
        s.Compliance = 60f;
        if (_t.Aegis.AwaitingReply) _t.Aegis.Answer(OrderReply.Obey);
        _t.Cycle.CloseTerminal();
        while (_t.Cycle.Briefing.Current is { } line) _t.Cycle.Briefing.Answer(line, 0);
        _t.Cycle.EndBriefing();
        while (_t.Cycle.Phase == DayPhase.Event) _t.Cycle.Choose(_t.Cycle.Current.Options.FindLastIndex(o => o.Enabled));
        _t.CareOpen = false;
        s.Rations = s.Water = 60f; s.Ammo = 30f; s.Fuel = 8f; s.Rifles = 3f; s.Batteries = 6f; s.Coolant = 40f;
        s.Lift.Mend();
        s.Story.Flags.UnionWith(new[] { "ward_met", "ward_tag", "ward_line", "ward_rigs" });
        return s;
    }

    static void Ward(Main main, bool female)
    {
        string who = female ? "female Hale" : "male Hale";
        var s = Ready(main, female);
        var c = _t.Cycle;
        if (!female)
        {
            // nobody has been off the hull yet: the post is cards, as it was
            c.Interrupt(StoryData.Card(s, StoryData.Event("ward_porters")));
            Tick(20);
            Check("away scene: before the Small Mercy a card that is met in a room is still only a card", _t.KitFor == null && Trek == null && !_t.AwayBusy && c.Phase == DayPhase.Event && c.Current.Id == "ward_porters");
            while (c.Phase == DayPhase.Event) c.Choose(c.Current.Options.FindLastIndex(o => o.Enabled));
            s.Story.Flags.RemoveWhere(f => f.StartsWith("ward_") && f is not ("ward_met" or "ward_tag" or "ward_line" or "ward_rigs"));
            s.Story.Due.RemoveAll(d => d.id.StartsWith("ward_"));
        }
        s.Story.Flags.Add(Expeditions.OpenFlag);
        c.Interrupt(StoryData.Card(s, StoryData.Event("ward_porters")));
        Tick(6);
        var sheet = _t.KitList;
        Check($"away scene ({who}): the card opens the suit lockers instead, with the Commander on the sheet, and the hull waits", _t.KitFor?.Id == "ward" && _t.AwayBusy && Trek == null && sheet.Any(l => l.Id == "hale" && l.Going) && sheet.Count(l => l.Going && !l.Robot) == 3 && c.Current.Id == "ward_porters");
        Press(Key.M);
        bool deaf = !_t.RouteOpen && !_t.KitUnwatched();
        float ammo = s.Ammo;
        bool went = _t.KitGo() && Until(() => Trek != null, 1500);
        Check($"away scene ({who}): GO DOWN signs the kit out, rides the cargo lift and puts the hull away; nothing of the story can be sent unwatched", deaf && went && s.Ammo < ammo && !_t.Visible && _t.ProcessMode == Node.ProcessModeEnum.Disabled && Trek.Run == s.Away.Run && Trek.Run.Party.Any(m => m.Commander));
        if (!went) return;

        Drive(() => Trek == null || Showing == "node" && Trek.Run.Node.Id == "front_door");
        var run = Trek.Run;
        Check($"away scene ({who}): they walk by themselves and stop at the first thing that is a choice", Showing == "node" && run.Room.Id == "front" && run.Done.Contains("front_beds") && Trek.Actors.Count(a => !a.Foe) == run.Party.Count, $"{Showing} {run.Node?.Id}");
        string mark = $"{run.Room.Id}/{run.Node.Id}/{run.Party[0].O2:0.#}/{string.Join(",", run.Done.OrderBy(x => x))}/{run.Dice.Thrown}/{s.Ammo:0.##}";
        if (!Reload(main, who, "in the middle of a room")) return;
        s = _t.Sim; c = _t.Cycle;
        bool back = Until(() => Trek != null && Showing == "node", 1500);
        run = _t.Sim.Away.Run;
        Check($"away scene ({who}): the same party is in the same room at the same door with the same air, the lockers do not open twice, and the same Hale is in the suit",
            back && run != null && Trek.Run == run && _t.KitFor == null && $"{run.Room.Id}/{run.Node?.Id}/{run.Party[0].O2:0.#}/{string.Join(",", run.Done.OrderBy(x => x))}/{run.Dice.Thrown}/{s.Ammo:0.##}" == mark
            && c.Current?.Id == "ward_porters" && App.FemaleHale == female && (main.State.Commander.Body == Wardrobe.FemaleHale) == female && !_t.Visible, mark);
        if (!back) return;

        // down the stair, the valve, and back up to the door
        Func<GameEvent, int> cards = e => e.Id == "ward_jars" ? 1 : 0;
        Func<AwayRun, int> nodes = r => r.Node.Kind == "forced" ? 0 : r.Choices().FindLastIndex(x => x.Enabled);
        bool fight = Drive(() => Trek == null || Showing == "fight" && Trek.FightReady && Trek.Run.Fight.Round == 2, cards, nodes) && Trek != null;
        run = Trek?.Run;
        Check($"away scene ({who}): the porters and the jars are met where they are, turning the cold off brings the breach, and the fight opens in the front ward",
            fight && run.Room.Id == "front" && run.Fight.Def.Id == "ward_breach" && s.Story.Has("ward_ended") && run.Done.Contains("stair_porters") && run.Done.Contains("jars_valve") && Trek.Actors.Count(a => a.Foe) == run.Fight.Units.Count(u => !u.Ours), $"{Showing} {run?.Room.Id} {run?.Node?.Id}");
        if (!fight) return;
        if (!female)
        {
            string units = string.Join(" ", run.Fight.Units.Select(u => $"{u.Name}@{u.At}:{u.Hp}:{u.Active}"));
            if (!Reload(main, who, "in the middle of a fight")) return;
            s = _t.Sim; c = _t.Cycle;
            bool again = Until(() => Trek != null && Showing == "fight" && Trek.FightReady, 1500);
            Check($"away scene ({who}): the fight comes back in its second round with everybody where they stood and as hurt as they were",
                again && Trek.Run.Fight.Round == 2 && string.Join(" ", Trek.Run.Fight.Units.Select(u => $"{u.Name}@{u.At}:{u.Hp}:{u.Active}")) == units, units);
            if (!again) return;
        }
        bool after = Drive(() => Trek == null || Showing == "card" && _t.Cycle.Current is { Id: "ward_debrief", After: false }, cards, nodes) && Trek != null;
        Check($"away scene ({who}): the fight hands back to the room, and the debrief is read among the beds", after && Trek.Run.Fight == null && Trek.Run.Fights == 1 && s.Story.Flags.Any(f => f.StartsWith("fight_ward_breach_")) && Trek.Run.Room.Id == "front");
        if (!after) return;
        if (!female)
        {
            float worst = s.Humans.Min(h => h.Health);
            if (!Reload(main, who, "after the fight")) return;
            s = _t.Sim; c = _t.Cycle;
            bool again = Until(() => Trek != null && Showing == "card", 1500);
            Check($"away scene ({who}): after the fight the debrief is still waiting, and nobody is better or worse than they were", again && c.Current.Id == "ward_debrief" && Mathf.IsEqualApprox(s.Humans.Min(h => h.Health), worst) && s.Story.Has("ward_ended"));
            if (!again) return;
        }
        bool home = Drive(() => Trek == null, cards, nodes) && Until(() => !_t.TripRunning && !_t.AwayBusy, 1500);
        Tick(10);
        Check($"away scene ({who}): they come up on the lift they went down on, the hull is back as it was, and the story stands where the cards would have left it",
            home && _t.Visible && _t.ProcessMode != Node.ProcessModeEnum.Disabled && s.Away.Run == null && s.Story.Has("ward_done") && s.Story.Has("ward_ended") && s.Story.Has("away_been_ward") && c.Phase == DayPhase.Planning
            && s.Humans.All(h => !h.IsDead), $"{c.Phase} trek {Trek != null} run {s.Away.Run != null}");
        Check($"away scene ({who}): nothing stale about the machines afterwards, and the game can be saved", RobotMemory.Stale(s).Count == 0 && c.CanSave && SaveGame.Write(_t), string.Join("; ", RobotMemory.Stale(s)));
    }

    /// <summary>A place met on the road: sent unwatched once, then walked, with a save while they are inside.</summary>
    static void Road(Main main)
    {
        var s = _t.Sim; var c = _t.Cycle;
        var e = RouteData.Encounters.First(x => x.Id == "away_wreck");
        void Send()
        {
            c.Interrupt(s.EncounterCard(e));
            c.Choose(0);
            for (int i = 0; i < 6 && c.Phase == DayPhase.Event; i++) { Tick(2); if (c.Phase == DayPhase.Event && c.Current.After) c.Choose(0); }
            Tick(6);
        }
        Send();
        Check("away scene: a road card that sends a party opens the lockers once it has been read", _t.KitFor?.Id == "wreck" && s.Away.Pending == "wreck" && c.Phase == DayPhase.Planning && !s.Story.Has("away_been_wreck"));
        float spares = s.SpareParts;
        _t.KitUnwatched();
        Tick(4);
        Check("away scene: SEND THEM, AND DO NOT WATCH settles it on paper: no rooms, the known haul, and the day goes on", _t.KitFor == null && Trek == null && !_t.AwayBusy && s.Away.Pending == "" && s.Story.Has("away_been_wreck") && s.SpareParts > spares);

        Send();
        foreach (var l in _t.KitList.Where(l => l.Robot)) l.Going = true;
        bool went = _t.KitGo() && Until(() => Trek != null, 1500);
        Drive(() => Trek == null || Showing == "node" && Trek.Run.Node.Id == "belly_door", null, AwayPilot.NoGun);
        Check("away scene: the wreck is walked: lockers, lift, the belly lock, and a stop at the welded door", went && Trek != null && Trek.Run.Site.Id == "wreck" && Trek.Run.Party.Count(m => m.Robot) == 2 && c.Phase == DayPhase.Planning, $"{Showing}");
        if (Trek == null) return;
        string mark = $"{Trek.Run.Node.Id}/{Trek.Run.Party.Count}/{string.Join(",", Trek.Run.Party.SelectMany(m => m.Carry))}/{Trek.Run.AirUsed:0.#}";
        if (!Reload(main, "male Hale", "while a party is inside a wreck")) return;
        s = _t.Sim; c = _t.Cycle;
        bool back = Until(() => Trek != null && Showing == "node", 1500);
        Check("away scene: loaded, they are at the same door with the same things in their hands", back && $"{Trek.Run.Node.Id}/{Trek.Run.Party.Count}/{string.Join(",", Trek.Run.Party.SelectMany(m => m.Carry))}/{Trek.Run.AirUsed:0.#}" == mark, mark);
        if (!back) return;
        float coolant = s.Coolant; int tapes = (int)s.Tapes;
        var run = Trek.Run;
        bool home = Drive(() => Trek == null, null, AwayPilot.NoGun) && Until(() => !_t.TripRunning && !_t.AwayBusy, 1500);
        Check("away scene: with no shot fired they reach the crew deck, and what they carried is in the stores when the lift is up",
            home && run.Fights == 0 && run.Banked.Count > 0 && (s.Coolant > coolant || s.Tapes > tapes) && s.Story.Has(RobotMemory.SpoolFlag("wreck")) && s.Away.Run == null && _t.Visible, $"banked {string.Join(",", run.Banked)}");
    }
}
