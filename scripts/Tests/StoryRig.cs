using System;
using System.Collections.Generic;
using System.Linq;
using IronCoffin.Core;
using IronCoffin.Phase2;

namespace IronCoffin.Tests;

/// <summary>A tank with no scene: the simulation, A.E.G.I.S., the day cycle, radio, periscope and hatch, driven straight from code.
/// A competent crew is assumed (core, radar, scope and galley manned unless a Steward has sealed them), so a run measures the story, not staffing.</summary>
public sealed class StoryRig
{
    public readonly GameState Run = GameState.NewRun();
    public readonly TankSim Sim;
    public readonly AegisTerminal Aegis;
    public readonly DayCycle Cycle;
    public readonly Periscope Scope;
    public readonly HullHatch Hatch;
    /// <summary>Everything said at breakfast, day by day: (day, who, topic, text).</summary>
    public readonly List<(int day, string who, string topic, string text)> Said = new();
    public readonly List<string> Orders = new(), Cards = new();
    /// <summary>What the clock stopped for, in order: contact, range or halt.</summary>
    public readonly List<string> Stops = new();

    /// <summary>A rig whose first morning order is the one named, instead of the usual day-1 order.</summary>
    public static StoryRig Scripted(int seed, string firstOrder, params string[] abandoned) => new(seed, abandoned, firstOrder);

    public StoryRig(int seed, params string[] abandoned) : this(seed, abandoned, null) { }

    StoryRig(int seed, string[] abandoned, string firstOrder)
    {
        foreach (var c in Run.Crew) c.Status = abandoned.Contains(c.Id) ? CrewStatus.Abandoned : CrewStatus.Boarded;
        var keep = TankSim.FixedSeed;
        TankSim.FixedSeed = seed;
        Sim = TankSim.FromRun(Run);
        TankSim.FixedSeed = keep;
        Sim.Humans.Add(Run.Commander);
        Sim.Humans.AddRange(Run.Survivors);
        Sim.Stewards.AddRange(CrewRoster.Stewards());
        Sim.Rations = 30f; Sim.Water = 60f; Sim.Pucks = 30f; Sim.Coolant = 60f; Sim.Shells = 6f; Sim.Medkits = 3f; Sim.Batteries = 2f; Sim.Tapes = 2f;
        Sim.StaffCount = id => (id is "reactor" or "radar" or "scope" or "replicator" || id == "hullhatch" && Sim.Hull < 90f || id == CargoLift.Id) && !Sim.Story.Locked.Contains(id) ? 1 : 0;
        Sim.OnRescue = c => { c.Status = CrewStatus.Boarded; c.Health = 50f; Sim.Humans.Add(c); Sim.Story.RescuedId = c.Id; Sim.Story.Flags.Add("rescued_someone"); Sim.Overnight.Add("rescue"); };
        Sim.OnExile = c => { c.Status = CrewStatus.Abandoned; Sim.Humans.Remove(c); Sim.Story.LostId = c.Id; Sim.Story.Flags.Add("exiled_someone"); Sim.Overnight.Add("exile"); };
        Aegis = new AegisTerminal(Sim);
        Cycle = new DayCycle(Sim, Aegis) { WatchDelay = 0f };
        Scope = new Periscope(Sim);
        Hatch = new HullHatch(Sim);
        Cycle.MorningStarted += Scope.NewDay;
        if (firstOrder != null) Aegis.Script.Enqueue(firstOrder);
        Cycle.StartMorning();
    }

    public bool Over => Cycle.Phase == DayPhase.GameOver;
    public CrewMember Who(string id) => Sim.Humans.First(c => c.Id == id);

    /// <summary>Answer the morning order and sit through breakfast, stopping at planning.</summary>
    public void Morning(Func<Directive, OrderReply> reply, int answer = 0)
    {
        if (Aegis.AwaitingReply) { Orders.Add(Aegis.Pending.Id); Aegis.Answer(reply(Aegis.Pending)); }
        Cycle.CloseTerminal();
        foreach (var l in Cycle.Briefing.Lines) Said.Add((Sim.Day, l.Who.Id, l.Topic, l.Text));
        while (Cycle.Briefing.Current is { } line) Cycle.Briefing.Answer(line, Math.Min(answer, line.Options.Count - 1));
        Cycle.EndBriefing();
        Sim.SetSilentRunning(false); // a new day: power back on
    }

    /// <summary>END DAY and answer every card (see Sensible) through to the next morning.</summary>
    public void Night(Func<GameEvent, int?> pick = null)
    {
        Cycle.ExecuteShift();
        for (int i = 0; i < 4000 && Cycle.Phase != DayPhase.Morning && !Over; i++)
        {
            Cycle.Tick(1.0);
            if (Cycle.Phase == DayPhase.Action) Stand();
            if (Cycle.Phase != DayPhase.Event) continue;
            var card = Cycle.Current;
            Cards.Add(card.Title);
            Cycle.Choose(pick?.Invoke(card) ?? Sensible(card));
        }
    }

    /// <summary>The clock has stopped: shoot while shells last, otherwise hide from a contact, then let the day go on.</summary>
    void Stand()
    {
        Stops.Add(Sim.Threat.Active ? "contact" : Sim.OnRange ? "range" : "halt");
        if (Sim.Sights.Now != null) Gunner.Fight(Sim, Cycle, Scope, Sim.OnRange ? 0f : 2f);
        if (Sim.Threat.Active && Sim.Shells <= 2f && !Sim.OnRange) Sim.SetSilentRunning(true);
        Cycle.CarryOn();
    }

    /// <summary>What a careful Commander does with a card: story cards take the first option on offer.</summary>
    int Sensible(GameEvent card)
    {
        if (card.Title.EndsWith("WHAT DO WE REPORT?")) return 0;
        return card.Options.FindIndex(o => o.Enabled);
    }

    public void Day(Func<Directive, OrderReply> reply, int answer = 0) { Morning(reply, answer); Night(); }

    /// <summary>Open a card during planning and click through it; returns the titles of every card shown.</summary>
    public List<string> Play(GameEvent card, params int[] picks)
    {
        var shown = new List<string>();
        int n = 0;
        if (!Cycle.Interrupt(card)) return shown;
        while (Cycle.Phase == DayPhase.Event && shown.Count < 12)
        {
            var now = Cycle.Current;
            shown.Add(now.Title);
            int pick = n < picks.Length && now.Options.Count > 1 ? picks[n++] : now.Options.FindIndex(o => o.Enabled);
            Cycle.Choose(pick);
        }
        return shown;
    }
}
