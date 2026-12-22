using System;
using System.Collections.Generic;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

public enum OpeningStep { Dispatch, Stations, Route, Over }

/// <summary>The first minutes aboard: the dispatch comes off the printer, Hale calls battle stations and says what needed saying, and the
/// map is on the table. One line at a time, like the cold open, with the same Auto-Proceed. Skipping loses no order and no boost.</summary>
public sealed class Opening
{
    const float PrintSpeed = 170f, SpeakSpeed = 46f;
    readonly TankSim _sim;
    public readonly Mission Mission;
    public readonly string[] Dispatch;
    public readonly List<StationLine> Lines;
    public OpeningStep Step { get; private set; }
    /// <summary>The station line on screen, and how many letters of the dispatch or of that line are out.</summary>
    public int Line { get; private set; }
    public float Letters { get; private set; }
    float _waited;
    /// <summary>Battle stations have been called / somebody starts a new line / the map is wanted.</summary>
    public event Action Called, Spoke, Mapped;

    public Opening(TankSim sim, string mission)
    {
        _sim = sim;
        sim.GiveMission(mission);
        Mission = sim.March.Mission;
        Dispatch = Mission.Dispatch;
        Lines = Mission.Stations;
    }

    public string Printout => string.Join("\n\n", Dispatch);
    public StationLine Now => Step == OpeningStep.Stations ? Lines[Line] : null;
    int Length => Step == OpeningStep.Dispatch ? Printout.Length : Now?.Text.Length ?? 0;
    public bool Finished => Letters >= Length;
    public float Waited => _waited;

    public void Tick(float dt)
    {
        if (Step >= OpeningStep.Route) return;
        if (!Finished) { Letters = Mathf.Min(Length, Letters + dt * (Step == OpeningStep.Dispatch ? PrintSpeed : SpeakSpeed)); return; }
        _waited += dt;
        // the dispatch always waits for a key: it is an order, and there is a lot of it
        if (Step == OpeningStep.Stations && Settings.AutoProceed && _waited >= Settings.ReadDelay) Next();
    }

    /// <summary>A key or a click: first finish what is being said, then go on.</summary>
    public void Next()
    {
        if (Step >= OpeningStep.Route) return;
        if (!Finished) { Letters = Length; return; }
        if (Step == OpeningStep.Dispatch) { if (Lines.Count == 0) { ToMap(); return; } Step = OpeningStep.Stations; Line = 0; Reset(); Called?.Invoke(); Spoke?.Invoke(); }
        else if (Line + 1 < Lines.Count) { Line++; Reset(); Spoke?.Invoke(); }
        else ToMap();
    }

    void Reset() { Letters = 0f; _waited = 0f; }

    /// <summary>Straight to the map. Hale still said it; you just were not listening.</summary>
    public void Skip() { if (Step < OpeningStep.Route) ToMap(); }

    void ToMap()
    {
        _sim.Steel();
        Step = OpeningStep.Route;
        Mapped?.Invoke();
    }

    /// <summary>A road was set, or the decision was put off until the day's planning.</summary>
    public void Close() => Step = OpeningStep.Over;
}
