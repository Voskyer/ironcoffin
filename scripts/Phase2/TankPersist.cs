using System.Linq;
using Godot;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>Saving and resuming the tank scene: which deck is up, the Stewards, and each system's own record.</summary>
public partial class TankScene
{
    public Dict Capture() => new()
    {
        ["deck"] = CurrentDeck,
        ["stewards"] = new Godot.Collections.Array(Crew.Where(c => c.IsSteward).Select(c => (Variant)SaveGame.CaptureCrew(c))),
        ["sim"] = Sim.Capture(), ["aegis"] = Aegis.Capture(), ["cycle"] = Cycle.Capture(), ["radio"] = Radio.Capture(), ["scope"] = Scope.Capture(), ["hatch"] = Hatch.Capture(), ["intercom"] = Intercom.Capture(),
    };

    /// <summary>Called from _Ready instead of the new-run arrival. The humans were already restored with the run state.</summary>
    void RestoreFrom(Dict save)
    {
        var tank = Sv.D(save, "tank");
        var run = Sv.D(save, "run");
        CrewMember Who(string id) => Crew.FirstOrDefault(c => c.Id == id);
        var records = tank["stewards"].AsGodotArray().Select(v => v.AsGodotDictionary()).ToList();
        foreach (var rec in records)
            if (Who(Sv.S(rec, "id")) is { } s) SaveGame.ApplyCrew(s, rec);
        Sim.Restore(Sv.D(tank, "sim"), Who);
        Aegis.Restore(Sv.D(tank, "aegis"));
        Cycle.Restore(Sv.D(tank, "cycle"), Who);
        Radio.Restore(Sv.D(tank, "radio"));
        Scope.Restore(Sv.D(tank, "scope"));
        Hatch.Restore(Sv.D(tank, "hatch"));
        Intercom.Restore(Sv.D(tank, "intercom"), Who);
        Rooms.Join(Decks, Sim);
        // the cargo lift stood on the open deck until v0.25: nobody goes on holding a post that is not there
        foreach (var c in Crew.Where(c => c.AssignedStation == CargoLift.Id && c.Post?.Deck < Rooms.First)) { c.AssignedStation = c.Forced = null; c.Post = null; c.OnStation = false; }

        // anyone caught mid-walk carries on to where they were going
        records.Add(Sv.D(run, "commander"));
        records.AddRange(run["crew"].AsGodotArray().Select(v => v.AsGodotDictionary()));
        foreach (var rec in records.Where(r => r.ContainsKey("dest")))
            if (Who(Sv.S(rec, "id")) is { Inert: false } c)
                c.SetPath(Pathfinder.FindPath(Decks, c.GridPos, Sv.Pos(rec["dest"])));

        CloseSheets();
        SetDeck(Sv.I(tank, "deck", 1));
        _heldDay = Sim.Day;
        _resume = Sim.Away.Run != null; // a party was off the hull when this was saved: back to them
        if (Planning && Sim.MustPlot) RouteOpen = true;
        Hint = Planning && Sim.AtStations ? Sim.MustPlot ? PlotFirst : "RESUMED at battle stations. WALK ON [ENTER] when you are ready." : Planning ? "RESUMED. Set crew care [C], duty board [Z], END DAY when ready." : "";
    }
}
