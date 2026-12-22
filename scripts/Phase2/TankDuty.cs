using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>Zones on the deck: posting people to a part of the tank, walking them to whatever AutoDuty decided, and their rounds.</summary>
public partial class TankScene
{
    public bool DutyOpen; // the Duty Board (planning)
    const float StewardShiftSpeed = 4f;
    readonly Dictionary<CrewMember, (int stop, float wait)> _rounds = new();

    public void ToggleDuty()
    {
        if (!Planning) return;
        DutyOpen = !DutyOpen;
        if (DutyOpen) { CareOpen = RadioOpen = false; CloseScope(); }
        Sfx?.Play("toggle", -8f);
    }

    /// <summary>Post someone to a zone. What they do there is their business. Returns false (with a reason in Hint) if they will not go.</summary>
    public bool SetZone(CrewMember c, Zone zone, bool replan = true)
    {
        if (c == null) return false;
        if (!Planning) { Refuse("Zones are set during PLANNING."); return false; }
        if (Unfit(c) is { } why) { Refuse(why); return false; }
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
        : c.IsSteward && !Sim.ObeysCommander(c) ? $"{c.Name}: '{StewardData.Of(c.Id)?.Refusal ?? "NO."}'  [COMMANDER AUTHORITY REVOKED BY A.E.G.I.S.]"
        : c.Dormant ? $"{c.Name} is dormant. Swap in a battery." : null;

    /// <summary>The zone a click means: living spaces are for resting, a bay is for docking, anything else is that deck's work.</summary>
    static Zone ZoneFor(int deck, Station s) => s != null && (s.Living || s.StewardDock) ? Zone.OffDuty : (Zone)deck;

    /// <summary>Planning: ask AutoDuty who would stand where first thing, and send them there. Off-duty people drift to the living spaces.</summary>
    public void Replan()
    {
        if (!Planning) return;
        AutoDuty.Plan(Sim, 0);
        var taken = Crew.Where(c => c.Post != null).Select(c => c.Post.Value).ToHashSet();
        foreach (var c in Crew.Where(c => !c.Inert))
        {
            if (c.Post is { } post) { SendTo(c, post); continue; }
            c.OnStation = false;
            if (c.IsSteward || Sim.OnRounds(c, 0)) continue; // Roam walks them
            if (c.AssignedStation != null) continue;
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

    /// <summary>People on rounds walk from stop to stop with a pause at each. Presentation only: it rolls no dice.</summary>
    void Roam(float dt)
    {
        if (Cycle.Phase is not (DayPhase.Planning or DayPhase.Resolving)) return;
        int watch = Planning ? 0 : Mathf.Min(Sim.Watch, Sim.WatchesPerDay - 1);
        int index = 0;
        foreach (var c in Crew)
        {
            index++;
            bool walking = !c.Inert && c.Forced == null && c.Post == null && c.Zone != Zone.OffDuty && (c.IsSteward || Sim.OnRounds(c, watch));
            if (!walking) { _rounds.Remove(c); continue; }
            if (c.IsMoving) continue;
            var stops = AutoDuty.Stops[c.Zone];
            var (stop, wait) = _rounds.GetValueOrDefault(c, (index, 0f));
            wait -= dt;
            if (wait <= 0f)
            {
                var path = Pathfinder.FindPath(Decks, c.GridPos, GridPos.Of(c.Zone.Deck(), stops[stop % stops.Length]));
                c.SetPath(path);
                (stop, wait) = (stop + 1, 2f + index % 3);
            }
            _rounds[c] = (stop, wait);
        }
    }
}
