using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>What the player can tell people to do, and what the Commander can walk up to: assignments, the radio, the periscope,
/// the hull hatch, the Steward bays, sealed bulkheads.</summary>
public partial class TankScene
{
    /// <summary>Which page the comms console shows.</summary>
    public bool ShowDossier;

    /// <summary>The Stewards are not drawn, listed or clickable until somebody has found them.</summary>
    public bool Shown(CrewMember c) => c.IsHuman || Sim.StewardsKnown;
    public string StationName(Station s) => s.StewardDock && !Sim.StewardsKnown ? s.Name.Replace("STEWARD BAY", "SEALED BAY") : s.Name;

    public void Select(CrewMember c)
    {
        Selected = c;
        if (c == null) { Hint = ""; return; }
        Hint = $"{c.Name.ToUpper()} SELECTED - click a station (any deck: 1/2/3 to switch).";
        Sfx?.Play(c.IsSteward ? "stewardhum" : "click", c.IsSteward ? -10f : -6f);
    }

    public Station StationById(string id) => Stations.First(s => s.Id == id);

    /// <summary>Send a crewmate or Steward to staff a station. Paths across decks via the lift shaft.</summary>
    public bool Assign(CrewMember c, Station s)
    {
        if (c == null || s == null) return false;
        if (!Planning) { Refuse("Orders are given during PLANNING."); return false; }
        if (c.IsSteward && !Sim.StewardsObeyCommander) { Refuse($"{c.Name}: 'COMMANDER AUTHORITY REVOKED BY A.E.G.I.S.'"); return false; }
        if (c.Deactivated) { Refuse($"{c.Name} is switched off. Click its bay on Deck 3."); return false; }
        if (Sim.Story.Locked.Contains(s.Id)) { Refuse($"{s.Name} is SEALED by a Steward today. Click it with nobody selected to deal with it."); return false; }
        if (c.Dormant) { Refuse($"{c.Name} is dormant. Swap in a battery."); return false; }
        if (c.IsDead) { Refuse($"{c.Name} is dead."); return false; }
        if (c.IsSteward && s.Living) { Refuse("Stewards don't sleep, wash or eat."); return false; }
        if (c.Resentment >= 85f && !s.Living) { Refuse($"{c.Name}: 'Find someone else.' (resentment {c.Resentment:0})"); return false; }
        if (s.StewardDock && !c.IsSteward) { Refuse("Steward bays only fit Stewards."); return false; }
        var taken = Crew.Where(o => o != c && o.AssignedStation == s.Id).Select(o => o.Post?.Cell ?? o.Cell).ToHashSet();
        var free = s.Access.Where(a => !taken.Contains(a)).ToList();
        if (free.Count == 0) { Refuse($"{s.Name} is fully staffed."); return false; }
        // their own bunk or stool if it is free, else the nearest place
        var goal = CrewPoses.OwnPlace(c.Id, s) is { } own && free.Contains(own) ? own : free.OrderBy(a => Mathf.Abs(a.X - c.Cell.X) + Mathf.Abs(a.Y - c.Cell.Y) + Mathf.Abs(s.Deck - c.Deck) * 20).First();
        var target = GridPos.Of(s.Deck, goal);
        c.AssignedStation = s.Id;
        c.Post = target;
        c.OnStation = false;
        if (c.GridPos == target) { c.Stop(); c.OnStation = true; return true; }
        var path = Pathfinder.FindPath(Decks, c.GridPos, target);
        if (path.Count == 0) { c.AssignedStation = null; c.Post = null; Refuse("No path to that station."); return false; }
        c.SetPath(path);
        Sfx?.Play(c.IsSteward ? "servo" : "bark", -10f, c.IsSteward ? 1f : 1.3f);
        Hint = $"{c.Name.ToUpper()} -> {s.Name} (deck {s.Deck + 1}).";
        return true;
    }

    public bool MoveTo(CrewMember c, GridPos target)
    {
        if (c == null || !Planning || c.Inert || (c.IsSteward && !Sim.StewardsObeyCommander)) return false;
        var path = Pathfinder.FindPath(Decks, c.GridPos, target);
        if (path.Count == 0) return false;
        c.AssignedStation = null;
        c.Post = null;
        c.OnStation = false;
        c.SetPath(path);
        return true;
    }

    public void ToggleSilent()
    {
        if (!Planning) return;
        Sim.ToggleSilentRunning();
        Sfx?.Play("toggle", -4f);
        if (Sim.SilentRunning) RadioOpen = false; // the receiver has no power
    }

    public void ToggleRadio()
    {
        if (!Planning) return;
        RadioOpen = !RadioOpen;
        ShowDossier = false;
        if (RadioOpen) { CareOpen = false; CloseScope(); }
        Sfx?.Play("toggle", -6f);
    }

    /// <summary>Open the comms console straight on the COMMS LOG / DOSSIER page.</summary>
    public void OpenDossier()
    {
        if (!Planning) return;
        if (!RadioOpen) ToggleRadio();
        ShowDossier = true;
    }

    // ---------- Periscope ----------
    public void ToggleScope()
    {
        if (ScopeOpen) { CloseScope(); Sfx?.Play("toggle", -6f); return; }
        if (!Planning) return;
        if (!Scope.Raise()) { Refuse(Scope.Refusal); return; }
        ScopeOpen = true;
        CareOpen = RadioOpen = false;
        Sfx?.Play("servo", -8f, 0.7f);
    }

    public void CloseScope() { ScopeOpen = false; Scope.Lower(); }

    void Refuse(string msg) { Hint = msg; Sfx?.Play("denied"); }

    // ---------- Things the Commander does in person (nobody selected, during planning) ----------
    public void Use(Station s)
    {
        if (s == null || !Planning) return;
        if (Sim.Story.Locked.Contains(s.Id)) { Open("bulkhead_sealed"); return; }
        switch (s.Id)
        {
            case "radio": ToggleRadio(); break;
            case "scope": ToggleScope(); break;
            case "hullhatch": Interrupt(Hatch.Approach()); break;
            case "bay1" or "bay2": InspectBay(); break;
            default: Hint = $"{s.Name}: {s.Effect}. Select a crewmate first to post them here."; break;
        }
    }

    /// <summary>Open the bay doors. The first time, that is how the crew find out what is in them.</summary>
    public void InspectBay() => Open(Sim.StewardsKnown ? "bay_inspect" : "bay_discovery");

    void Open(string eventId) => Interrupt(StoryData.Card(Sim, StoryData.Event(eventId)));

    void Interrupt(GameEvent card)
    {
        if (!Cycle.Interrupt(card)) return;
        CareOpen = RadioOpen = false;
        CloseScope();
    }

    // ---------- People coming and going ----------
    /// <summary>An abandoned crewmate is pulled in through the hatch.</summary>
    void Rescue(CrewMember c)
    {
        c.Status = CrewStatus.Boarded;
        c.Speed = WalkSpeed;
        c.AssignedStation = null; c.Post = null; c.OnStation = false;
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
        c.AssignedStation = null; c.Post = null; c.OnStation = false;
        foreach (var kind in Sim.Care.Where(k => k.Value == c).Select(k => k.Key).ToList()) Sim.Care.Remove(kind);
        Sim.Promises.RemoveAll(p => p.To == c);
        if (Selected == c) Selected = null;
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
        if (_carePanel == null) return;
        _carePanel.QueueFree();
        AddChild(_carePanel = new UI.CarePanel { Tank = this });
    }

    // ---------- Mouse ----------
    public void Click(Vector2 world)
    {
        // crew hit-test in screen space (capsules stand above their feet)
        var hit = Crew.Where(c => c.Deck == CurrentDeck && Shown(c))
            .OrderBy(c => (Iso.ToScreen(c.Anim.At) + new Vector2(0, -16 - c.Anim.Lift)).DistanceTo(world))
            .FirstOrDefault(c => (Iso.ToScreen(c.Anim.At) + new Vector2(0, -16 - c.Anim.Lift)).DistanceTo(world) < 22f);
        if (hit is { Deactivated: true }) { if (Planning && !CareOpen) InspectBay(); return; }
        if (hit != null) { Select(hit); return; }
        if (!Planning || CareOpen) return;
        var cell = Iso.ToCell(world);
        var grid = Decks[CurrentDeck];
        var st = TankLayout.StationAt(Stations, CurrentDeck, cell, grid)
                 ?? Stations.FirstOrDefault(s => s.Deck == CurrentDeck && s.Access.Contains(cell));
        if (Selected == null) { if (st != null) Use(st); return; } // nobody picked: the Commander goes to look
        if (st is { StewardDock: true } && !Selected.IsSteward) { InspectBay(); return; }
        if (st != null)
        {
            // putting a crewmate on the scope puts the Commander's eye to it as well
            if (Assign(Selected, st) && st.Id == "scope" && !ScopeOpen && Scope.Refusal == "") ToggleScope();
            return;
        }
        if (grid.Walkable(cell) && MoveTo(Selected, GridPos.Of(CurrentDeck, cell)))
            Hint = $"{Selected.Name.ToUpper()} moving (off station).";
    }
}
