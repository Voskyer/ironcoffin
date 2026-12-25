using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>Zones on the deck: posting people to a part of the tank, walking them to whatever AutoDuty decided (their rounds are in Patrol.cs).</summary>
public partial class TankScene
{
    public bool DutyOpen; // the Duty Board (planning)
    public bool GunsOpen; // the gunnery log (planning)
    public bool PlanOpen; // the hull drawing (v0.31)
    public bool LabOpen;  // the science sheet (v0.31)
    public bool LogOpen;  // the hacked log behind the terminal (v0.30)
    const float StewardShiftSpeed = 4f;

    public void ToggleCare()
    {
        if (!Planning) return;
        if (Sim.AtStations) { Refuse(NotYet); return; }
        bool open = !CareOpen;
        CloseSheets();
        CareOpen = open;
        Sfx?.Play("toggle", -8f);
    }

    public void ToggleDuty()
    {
        if (!Planning) return;
        bool open = !DutyOpen;
        CloseSheets();
        DutyOpen = open;
        Sfx?.Play("toggle", -8f);
    }

    public void ToggleGuns()
    {
        if (!AtInstruments) return; // the log can be read while the watches run
        bool open = !GunsOpen;
        CloseSheets();
        GunsOpen = open;
        Sfx?.Play("toggle", -8f);
    }

    /// <summary>The back of the A.E.G.I.S. terminal. There is nothing to open until somebody has spliced into the drum.</summary>
    public void ToggleLog()
    {
        if (!AtInstruments) return;
        if (!HackLog.Known(Sim)) { Refuse(HackLog.Line("shut")); return; }
        bool open = !LogOpen;
        CloseSheets();
        LogOpen = open;
        Sfx?.Play("toggle", -8f);
    }

    /// <summary>The hull's own drawing, right or wrong (FloorLog).</summary>
    public void TogglePlan()
    {
        if (!AtInstruments) return;
        bool open = !PlanOpen;
        CloseSheets();
        PlanOpen = open;
        Sfx?.Play("toggle", -8f);
    }

    /// <summary>The science section: bench, newcomers, replicator (Phase2/Lab/).</summary>
    public void ToggleLab()
    {
        if (!AtInstruments) return;
        if (Sim.AtStations) { Refuse(NotYet); return; }
        bool open = !LabOpen;
        CloseSheets();
        LabOpen = open;
        Sfx?.Play("toggle", -8f);
    }

    /// <summary>Post someone to a zone. What they do there is their business. Returns false (with a reason in Hint) if they will not go.</summary>
    public bool SetZone(CrewMember c, Zone zone, bool replan = true)
    {
        if (c == null) return false;
        if (!Planning) { Refuse("Zones are set during PLANNING."); return false; }
        if (Unfit(c) is { } why) { Refuse(why); return false; }
        if (zone == Zone.OffDuty && c.IsHuman && Sim.AtStations) { Refuse(NotYet); return false; }
        if (zone != Zone.OffDuty && c.IsHuman && c.Resentment >= AutoDuty.RefuseAt) { Refuse($"{c.Name}: 'Find someone else.' (resentment {c.Resentment:0})"); return false; }
        c.Zone = zone;
        c.Forced = null;
        if (replan) Replan();
        Sfx?.Play(c.IsSteward ? "servo" : "bark", -10f, c.IsSteward ? 1f : 1.3f);
        string where = zone == Zone.OffDuty && c.IsSteward ? "ITS BAY" : zone.Label();
        Hint = $"{c.Name.ToUpper()} -> {where}. {(zone == Zone.OffDuty ? "Resting today." : "They will find what needs doing.")}";
        return true;
    }

    /// <summary>Two people trade zones and shifts in one go.</summary>
    public bool SwapZones(CrewMember a, CrewMember b)
    {
        if (a == null || b == null || a == b) return false;
        var (za, zb) = (a.Zone, b.Zone);
        if (!SetZone(a, zb, replan: false)) return false;
        if (!SetZone(b, za, replan: false)) { string why = Hint; a.Zone = za; Replan(); Hint = why; return false; }
        if (a.IsHuman && b.IsHuman) (a.Shift, b.Shift) = (b.Shift, a.Shift);
        Replan();
        Hint = $"{a.Name.ToUpper()} AND {b.Name.ToUpper()} HAVE SWAPPED ZONES.";
        return true;
    }

    /// <summary>Cancel today's emergency order: back to their zone.</summary>
    public void StandDown(CrewMember c)
    {
        if (!Planning || c?.Forced == null) return;
        c.Forced = null; c.AssignedStation = null; c.Post = null; c.OnStation = false;
        Replan();
        Hint = $"{c.Name.ToUpper()}: emergency order cancelled.";
    }

    /// <summary>Why this one cannot be told anything at all, or null.</summary>
    string Unfit(CrewMember c) =>
        c.IsDead ? $"{c.Name} is dead."
        : c.Deactivated ? $"{c.Name} is switched off. Click its bay on Deck 3."
        : c.IsSteward && !Sim.ObeysCommander(c) ? $"{c.Name}: '{StewardData.Of(c.Id)?.Refusal ?? "NO."}'  {(Sim.Dark ? "" : "[COMMANDER AUTHORITY REVOKED BY A.E.G.I.S.]")}"
        : c.Dormant ? $"{c.Name} is dormant. Swap in a battery." : null;

    /// <summary>The zone a click means: living spaces are for resting, a bay is for docking, anything else is that deck's work.</summary>
    static Zone ZoneFor(int deck, Station s) => s != null && (s.Living || s.StewardDock) ? Zone.OffDuty : (Zone)Rooms.Main(deck);

    /// <summary>Planning: ask AutoDuty who would stand where first thing, and send them there. Off-duty people drift to the living spaces.</summary>
    public void Replan()
    {
        if (!Planning) return;
        var held = Crew.ToDictionary(c => c, c => c.Post);
        AutoDuty.Plan(Sim, 0);
        foreach (var c in Crew.Where(c => c.Post != held[c])) Return(c); // given something else to do
        var taken = Crew.Where(c => c.Post != null).Select(c => c.Post.Value).ToHashSet();
        foreach (var c in Crew.Where(c => !c.Inert))
        {
            // a core over the red line is run to, not walked to
            if (c.IsHuman) c.Speed = c.Post is { } job && Rooms.Main(job.Deck) == 2 && AutoDuty.ReactorCrisis(Sim) ? ShiftChangeSpeed : WalkSpeed;
            if (c.Post is { } post) { if (!Wandering(c)) SendTo(c, post); continue; }
            c.OnStation = false;
            if (c.IsSteward || Sim.OnRounds(c, 0)) continue; // Patrol walks them
            if (c.AssignedStation != null) continue;
            if (Wandering(c)) continue; // stretching their legs; Patrol brings them back
            var spot = LivingSpot(c, taken);
            taken.Add(spot);
            SendTo(c, spot);
        }
    }

    /// <summary>Walk somewhere, unless already there or on the way.</summary>
    void SendTo(CrewMember c, GridPos goal)
    {
        if (c.Destination == goal) return;
        if (c.GridPos == goal && !c.IsMoving && c.Pos.DistanceTo(c.Cell) < 0.05f) { c.OnStation = c.Post == goal; return; }
        c.OnStation = false;
        c.SetPath(Pathfinder.FindPath(Decks, c.GridPos, goal));
    }
}
