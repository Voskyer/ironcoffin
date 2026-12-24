using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>What the player can tell people to do, and what the Commander can walk up to: emergency orders, the radio, the periscope,
/// the hull hatch, the Steward bays, sealed bulkheads.</summary>
public partial class TankScene
{
    /// <summary>Which page the comms console shows.</summary>
    public bool ShowDossier;
    /// <summary>The comms console shows the CODEX (the hull, the Titan tiers, ORTHO) instead.</summary>
    public bool ShowCodex;

    /// <summary>The Stewards are not drawn, listed or clickable until somebody has found them.</summary>
    public bool Shown(CrewMember c) => (c.IsHuman || Sim.StewardsKnown) && Outing?.Party.Contains(c) != true;
    public string StationName(Station s) => s.StewardDock && !Sim.StewardsKnown ? s.Name.Replace("STEWARD BAY", "SEALED BAY") : s.Name;

    public void Select(CrewMember c)
    {
        Selected = c;
        if (c == null) { Hint = ""; return; }
        Hint = $"{c.Name.ToUpper()} SELECTED - click a deck to post them to its zone. SHIFT+click a station = emergency order.";
        Sfx?.Play(c.IsSteward ? "stewardhum" : "click", c.IsSteward ? -10f : -6f);
    }

    public Station StationById(string id) => Stations.First(s => s.Id == id);

    /// <summary>EMERGENCY ORDER: this person, this exact station, today only. Overrides their zone. Paths across decks via the lift shaft.</summary>
    public bool Assign(CrewMember c, Station s)
    {
        if (c == null || s == null) return false;
        if (!Planning) { Refuse("Orders are given during PLANNING."); return false; }
        if (Unfit(c) is { } why) { Refuse(why); return false; }
        if (Sim.Story.Locked.Contains(s.Id)) { Refuse($"{s.Name} is SEALED by a Steward today. Click it with nobody selected to deal with it."); return false; }
        if (c.IsHuman && s.Living && Sim.AtStations) { Refuse(NotYet); return false; }
        if (c.IsSteward && s.Living) { Refuse("Stewards don't sleep, wash or eat."); return false; }
        if (c.IsSteward && s.Id == SimBay.Id) { Refuse("The visor finds no eyes to show anything to. The pods are for people."); return false; }
        if (c.Resentment >= AutoDuty.RefuseAt && !s.Living) { Refuse($"{c.Name}: 'Find someone else.' (resentment {c.Resentment:0})"); return false; }
        if (s.StewardDock && !c.IsSteward) { Refuse("Steward bays only fit Stewards."); return false; }
        // whoever auto-duty put there steps aside; another emergency order (or someone resting) does not
        var taken = Crew.Where(o => o != c && o.AssignedStation == s.Id && (o.Forced != null || o.Zone == Zone.OffDuty)).Select(o => o.Post?.Cell ?? o.Cell).ToHashSet();
        var free = s.Access.Where(a => !taken.Contains(a)).ToList();
        if (free.Count == 0) { Refuse($"{s.Name} is fully staffed."); return false; }
        // their own bunk or stool if it is free, else the nearest place
        var goal = CrewPoses.OwnPlace(c.Id, s) is { } own && free.Contains(own) ? own : s.Id == "washroom" ? free[0] /* a stall before a basin */ : free.OrderBy(a => Mathf.Abs(a.X - c.Cell.X) + Mathf.Abs(a.Y - c.Cell.Y) + Mathf.Abs(s.Deck - c.Deck) * 20).First();
        var target = GridPos.Of(s.Deck, goal);
        c.AssignedStation = c.Forced = s.Id;
        c.Post = target;
        c.OnStation = false;
        if (c.GridPos == target) { c.Stop(); c.OnStation = true; Replan(); return true; }
        var path = Pathfinder.FindPath(Decks, c.GridPos, target);
        if (path.Count == 0) { c.AssignedStation = c.Forced = null; c.Post = null; Refuse("No path to that station."); return false; }
        c.SetPath(path);
        Replan();
        Sfx?.Play(c.IsSteward ? "servo" : "bark", -10f, c.IsSteward ? 1f : 1.3f);
        Hint = $"EMERGENCY ORDER: {c.Name.ToUpper()} -> {s.Name} ({Rooms.Where(s.Deck).ToLower()}), today only.";
        return true;
    }

    public bool MoveTo(CrewMember c, GridPos target)
    {
        if (c == null || !Planning || c.Inert || (c.IsSteward && !Sim.ObeysCommander(c))) return false;
        var path = Pathfinder.FindPath(Decks, c.GridPos, target);
        if (path.Count == 0) return false;
        c.AssignedStation = c.Forced = null;
        c.Post = null;
        c.OnStation = false;
        c.SetPath(path);
        return true;
    }

    public void ToggleSilent()
    {
        if (!AtInstruments) return;
        Sim.ToggleSilentRunning();
        if (Planning) Replan(); // no power: the radar and galley crews find something else to do
        Sfx?.Play("toggle", -4f);
        if (Sim.SilentRunning) RadioOpen = false; // the receiver has no power
    }

    public void ToggleRadio()
    {
        if (!AtInstruments) return;
        bool open = !RadioOpen;
        CloseSheets();
        RadioOpen = open;
        ShowDossier = ShowCodex = false;
        Sfx?.Play("toggle", -6f);
    }

    /// <summary>Open the comms console straight on the COMMS LOG / DOSSIER page.</summary>
    public void OpenDossier()
    {
        if (!AtInstruments) return;
        if (!RadioOpen) ToggleRadio();
        ShowDossier = true;
        ShowCodex = false;
    }

    /// <summary>Open the comms console on the CODEX.</summary>
    public void OpenCodex()
    {
        if (!AtInstruments) return;
        if (!RadioOpen) ToggleRadio();
        ShowDossier = false;
        ShowCodex = true;
    }

    // ---------- Periscope ----------
    public void ToggleScope()
    {
        if (ScopeOpen) { CloseScope(); Sfx?.Play("toggle", -6f); return; }
        if (!AtInstruments) return;
        if (!Scope.Raise()) { Refuse(Scope.Refusal); return; }
        CareOpen = RadioOpen = DutyOpen = GunsOpen = LogOpen = PlanOpen = LabOpen = RouteOpen = IntercomOpen = false;
        CloseFile();
        ScopeOpen = true;
        Sfx?.Play("servo", -8f, 0.7f);
    }

    public void CloseScope() { ScopeOpen = false; Scope.Lower(); }

    void Refuse(string msg) { Hint = msg; Sfx?.Play("denied"); }

    // ---------- Things the Commander does in person (nobody selected, during planning) ----------
    public void Use(Station s)
    {
        if (s == null || !AtInstruments || !Planning && s.Id is not (Lab.Bench or Vetting.Rig or "radio" or "scope" or "radar" or "wartable" or "terminal")) return;
        if (Sim.Story.Locked.Contains(s.Id)) { Open("bulkhead_sealed"); return; }
        switch (s.Id)
        {
            case "radio": ToggleRadio(); break;
            case "scope" or "radar" or "cannon" or "cannon2": ToggleScope(); break;
            case "terminal" when Sim.OnRange: OpenReport(); break;
            case "terminal" when HackLog.Known(Sim): ToggleLog(); break;
            case "wartable": ToggleRoute(); break;
            case Lab.Bench or Vetting.Rig: ToggleLab(); break;
            case CargoLift.Id when Sim.AtStations: Refuse(NotYet); break;
            case CargoLift.Id: Interrupt(Sim.Lift.Card()); break;
            case "hullhatch" when Sim.AtStations: Refuse(NotYet); break;
            case "hullhatch": Interrupt(Hatch.Approach()); break;
            case "bay1" or "bay2": InspectBay(); break;
            default: Hint = $"{s.Name}: {s.Effect}. Select a crewmate and click a deck to post them to its zone."; break;
        }
    }

    /// <summary>Open the bay doors. The first time, that is how the crew find out what is in them.</summary>
    public void InspectBay() => Open(Sim.StewardsKnown ? "bay_inspect" : "bay_discovery");

    void Open(string eventId) => Interrupt(StoryData.Card(Sim, StoryData.Event(eventId)));

    void Interrupt(GameEvent card)
    {
        if (Cycle.Phase == DayPhase.Resolving) { Refuse("Not while the watch is running. Do it when the clock stands."); return; }
        if (!Cycle.Interrupt(card)) return;
        CloseSheets();
    }

    // ---------- People coming and going ----------
    /// <summary>An abandoned crewmate is pulled in through the hatch.</summary>
    void Rescue(CrewMember c)
    {
        c.Status = CrewStatus.Boarded;
        c.Speed = WalkSpeed;
        c.AssignedStation = c.Forced = null; c.Post = null; c.OnStation = false;
        c.Zone = Zone.OffDuty; // they have been outside: bed first
        c.Health = Mathf.Max(20f, 60f - 8f * Sim.Day);
        c.Stress = 70f; c.Hunger = 65f; c.Thirst = 60f; c.Fatigue = 80f; c.Hygiene = 15f; c.Trust = 45f; c.Resentment = 25f;
        c.PlaceAt(2, TankLayout.ArrivalCells[0]);
        Sim.Story.RescuedId = c.Id;
        Sim.Story.LostId = "";
        Sim.Story.Flags.Add("rescued_someone");
        Sim.Overnight.Add("rescue");
        Muster();
    }

    /// <summary>Someone is put out through the hatch. They join the abandoned, and they know who gave the order.</summary>
    void Exile(CrewMember c)
    {
        c.Status = CrewStatus.Abandoned;
        c.Stop();
        c.AssignedStation = c.Forced = null; c.Post = null; c.OnStation = false;
        Sim.Care.Drop(c);
        Sim.Promises.RemoveAll(p => p.To == c);
        if (Selected == c) Selected = null;
        if (FileOn == c) CloseFile();
        Sim.Story.LostId = c.Id;
        Sim.Story.Flags.Add("exiled_someone");
        Sim.Overnight.Add("exile");
        Muster();
    }

    /// <summary>Rebuild the crew lists (in roster order, exactly as loading a save does) and everything that lists them.</summary>
    void Muster()
    {
        var stewards = Crew.Where(c => c.IsSteward).ToList();
        Sim.Humans.Clear();
        Sim.Humans.Add(Run.Commander);
        Sim.Humans.AddRange(Run.Survivors);
        Crew.Clear();
        Crew.AddRange(Sim.Humans);
        Crew.AddRange(stewards);
        GetChildren().OfType<UI.TankHud>().FirstOrDefault()?.Muster();
        GetChildren().OfType<UI.DutyPanel>().FirstOrDefault()?.Muster();
        Replan();
        if (_carePanel == null) return;
        _carePanel.QueueFree();
        AddChild(_carePanel = new UI.CarePanel { Tank = this });
    }

    // ---------- Mouse ----------
    /// <summary>Someone is selected: a click posts them to that deck's zone; `emergency` (Shift) orders them to the exact station.</summary>
    public void Click(Vector2 world, bool emergency = false)
    {
        // crew hit-test in screen space (capsules stand above their feet)
        var hit = Crew.Where(c => c.Deck == CurrentDeck && Shown(c))
            .OrderBy(c => (Iso.ToScreen(c.Anim.At) + new Vector2(0, -16 - c.Anim.Lift)).DistanceTo(world))
            .FirstOrDefault(c => (Iso.ToScreen(c.Anim.At) + new Vector2(0, -16 - c.Anim.Lift)).DistanceTo(world) < 22f);
        if (hit is { Deactivated: true }) { if (Planning && !CareOpen) InspectBay(); return; }
        if (hit != null) { Select(hit); return; }
        if (!AtInstruments || CareOpen || DutyOpen || GunsOpen || LogOpen || PlanOpen || LabOpen || RouteOpen || IntercomOpen) return;
        if (Selected == null && Phase2.Passengers.Under(this, world) is { } guest) { Interrupt(Phase2.Passengers.Card(Sim, guest)); return; }
        if (Selected == null && Newcomers.Under(this, world) is { } stranger) { Interrupt(Newcomers.Card(Sim, stranger)); return; }
        var cell = Iso.ToCell(world);
        var grid = Decks[CurrentDeck];
        var st = TankLayout.StationAt(Stations, CurrentDeck, cell, grid)
                 ?? Stations.FirstOrDefault(s => s.Deck == CurrentDeck && s.Access.Contains(cell));
        // the face of a sealed door is drawn above its own cell, so it is only asked once no station or floor is under the pointer
        if (st == null && !grid.Walkable(cell) && Bulkheads.Under(CurrentDeck, world) is { } door)
        {
            if (Rooms.Open(Sim, door.Id)) GoIn(door.Id);
            else if (Selected == null) Interrupt(Bulkheads.Card(Sim, door));
            else Refuse($"{door.Name} is shut. Click it with nobody selected to see what it would take to open it.");
            return;
        }
        if (Rooms.Is(CurrentDeck) && st == null) { ClickRoom(world, cell); return; }
        if (Selected == null || !Planning) { if (st != null) Use(st); return; } // nobody picked: the Commander goes to look
        if (st is { StewardDock: true } && !Selected.IsSteward) { InspectBay(); return; }
        if (emergency && st != null)
        {
            // putting a crewmate on the scope puts the Commander's eye to it as well
            if (Assign(Selected, st) && st.Id == "scope" && !ScopeOpen && Scope.Refusal == "") ToggleScope();
            return;
        }
        if (st != null || grid.Walkable(cell)) SetZone(Selected, ZoneFor(CurrentDeck, st));
    }
}
