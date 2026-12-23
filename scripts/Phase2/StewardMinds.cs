using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>The experiment: two units, two ways of being controlled. CANTOR does exactly what is written, in the order it is written, whatever
/// it breaks. WARDEN does what it has decided you meant, and tidies the evidence. Their words are data (data/stewards/).</summary>
public sealed partial class TankSim
{
    public const string CantorId = "steward1", WardenId = "steward2";
    /// <summary>How much lower than the truth the core gauge reads while WARDEN looks after Engineering.</summary>
    public const float GaugeLie = 15f;

    public CrewMember Cantor => Stewards.FirstOrDefault(s => s.Id == CantorId);
    public CrewMember Warden => Stewards.FirstOrDefault(s => s.Id == WardenId);
    public static string BayOf(CrewMember unit) => unit.Id == WardenId ? "bay2" : "bay1";
    static bool Awake(CrewMember unit) => unit is { Inert: false };

    /// <summary>CANTOR is wherever Compliance says. WARDEN wanders: some mornings it is a stage further on than anyone was told.</summary>
    public StewardStage StageOf(CrewMember unit)
    {
        if (unit.Deactivated) return StewardStage.Offline;
        if (unit.Id != WardenId || StewardLinkCut || Story.Stage < StewardStage.Logging) return Story.Stage;
        return (StewardStage)Mathf.Min((int)StewardStage.Lockdown, (int)Story.Stage + Story.WardenDrift);
    }

    public bool ObeysCommander(CrewMember unit) => StageOf(unit) != StewardStage.Lockdown;

    /// <summary>What the unit's own panel says about itself. CANTOR's is accurate. WARDEN's is reassuring.</summary>
    public string Readout(CrewMember unit) => unit.Dormant ? "NO CHARGE" : StewardData.Of(unit.Id)?.Readout(StageOf(unit), Day) ?? StewardState;

    /// <summary>WARDEN keeps the core gauge calm "for mission continuity", unless CANTOR is on the same deck writing the real number down.</summary>
    public bool GaugeFalse => Awake(Warden) && Warden.Zone == Zone.Engineering && StageOf(Warden) >= StewardStage.Logging && !(Awake(Cantor) && Cantor.Zone == Zone.Engineering);
    /// <summary>Core heat as the instruments show it. The people read this; the hull cares about Heat.</summary>
    public float GaugeHeat => GaugeFalse ? Mathf.Max(20f, Heat - GaugeLie) : Heat;

    /// <summary>Which post in its zone a Steward takes this watch. `open` says whether a post still has room.</summary>
    public string StewardJob(CrewMember unit, int watch, Func<string, bool> open)
    {
        var jobs = AutoDuty.Jobs[unit.Zone];
        // the checklist does not have a line for "is this needed"
        if (unit.Id == CantorId) return Enumerable.Range(0, jobs.Length).Select(i => jobs[(watch + i) % jobs.Length]).FirstOrDefault(open);
        var ranked = jobs.Where(open).OrderByDescending(id => AutoDuty.Need(this, id)).ToList();
        return StageOf(unit) >= StewardStage.Interfering ? ranked.LastOrDefault() : ranked.FirstOrDefault();
    }

    /// <summary>Awake, and posted to the zone this person works in.</summary>
    public bool WorksBeside(CrewMember c, CrewMember unit) => Awake(unit) && c.Zone == unit.Zone && c.Zone != Zone.OffDuty;

    /// <summary>What it is like to work beside them, once a watch.</summary>
    void ResolveMinds()
    {
        foreach (var unit in Stewards.Where(u => Awake(u) && u.Zone != Zone.OffDuty))
        {
            var stage = StageOf(unit);
            var near = Living.Where(h => h.Zone == unit.Zone && h.Activity is Activity.Duty or Activity.Rounds).ToList();
            bool cantor = unit.Id == CantorId;
            // CANTOR is dreadful from the start and never gets worse than itself. WARDEN is a comfort until it is not.
            float strain = cantor ? 1f + (stage >= StewardStage.Interfering ? 1f : 0f) : stage <= StewardStage.Docile ? -1f : (int)stage - 1f;
            foreach (var h in near) Mood(h, stress: h.Flaw == "Terrified of Stewards" ? Mathf.Abs(strain) + 2f : strain);
            if (cantor || stage < StewardStage.Interfering || Watch != WatchesPerDay - 1) continue;
            // it has been telling each of them what the other one said
            var pair = near.Where(h => !h.IsCommander).Take(2).ToList();
            if (pair.Count == 2) Story.AddFriction(pair[0].Id, pair[1].Id, 6f);
        }
    }

    public const string UnitsBegin = "unit_receipt";

    /// <summary>Morning: WARDEN's mood swings, one thing done in the zone a unit was given, and what they said to each other in the night.</summary>
    List<string> MindsMorning()
    {
        var said = new List<string>();
        var up = Stewards.Where(Awake).ToList();
        if (up.Count == 0) { Story.WardenDrift = 0; return said; }
        // the first of the cards that follow them through the campaign; each one sends the next (data/aegis/events_units.json)
        if (!StewardLinkCut && Story.Flags.Add("units_begun")) Story.Schedule(UnitsBegin, Day + 1);
        bool loose = !StewardLinkCut && Story.Stage >= StewardStage.Logging;
        Story.WardenDrift = loose && Roll() < 0.3 + Story.Pressure * 0.02 ? 1 : 0;
        foreach (var unit in up.Where(u => !ObeysCommander(u) && u.Id == WardenId))
            unit.Zone = AutoDuty.WorkZones[(int)(Roll() * 3) % 3]; // it has reviewed your roster and made a small improvement

        var unitToday = up[Day % up.Count];
        if (loose && unitToday.Zone != Zone.OffDuty && StoryData.Pick(this, StewardData.Of(unitToday.Id)?.Acts(unitToday.Zone, StageOf(unitToday)).Where(a => a.Fits(this)) ?? Array.Empty<ZoneAct>()) is { } act)
        {
            said.Add($"{StewardData.Of(unitToday.Id).Name}: {Fill(act.Text)}");
            Effects.Apply(this, act.Effects);
            Overnight.Add("steward");
        }
        if (up.Count == 2 && StoryData.Pick(this, StewardData.Crosstalk.Where(x => x.Fits(this) && !Story.Has("talk_" + x.Id))) is { } talk)
        {
            Story.Flags.Add("talk_" + talk.Id);
            said.AddRange(talk.Lines.Select(l => Fill(l)));
            Effects.Apply(this, talk.Effects);
        }
        return said;
    }

    /// <summary>The last line each unit writes in the day's log: a record from one, an opinion from the other.</summary>
    void MindsLog()
    {
        foreach (var unit in Stewards.Where(Awake))
            if (StewardData.Of(unit.Id) is { } p && p.LogLine(StageOf(unit), Day) is { Length: > 0 } line) Say($"{p.Name} LOG: {Fill(line)}");
        if (Heat < 45f || !Awake(Warden) || Warden.Zone != Zone.Engineering || StageOf(Warden) < StewardStage.Logging) return;
        // the lie goes in the log as the truth, unless CANTOR is there to write both numbers down
        if (StewardData.Of(GaugeFalse ? WardenId : CantorId) is { } author)
            Say($"{author.Name} LOG: " + author.GaugeLine.Replace("{gauge_true}", $"{Heat:0}").Replace("{gauge_told}", $"{Mathf.Max(20f, Heat - GaugeLie):0}"));
    }
}
