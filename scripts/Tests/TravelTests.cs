using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>v0.24: a stretch of road takes real time, and she keeps walking while the player reads, listens, looks and talks. Only Esc, Silent
/// Running, a contact, a halt or a card stops her, and what is already walked stays walked. Through the real scene, with the real keys.</summary>
public static class TravelTests
{
    const double Dt = 1.0 / 30.0;
    static TankScene _t;

    static void Press(Key key) => _t._UnhandledInput(new InputEventKey { Pressed = true, Keycode = key, PhysicalKeycode = key });
    static void Wait(float seconds) { for (float s = 0; s < seconds; s += (float)Dt) _t._Process(Dt); }

    /// <summary>Let time pass and say how much road went by and how many steps she took.</summary>
    static (float road, int steps) Walked(float seconds)
    {
        var (road, steps) = (_t.Cycle.RoadPart, _t.Walk.Steps);
        Wait(seconds);
        return (_t.Cycle.RoadPart - road, _t.Walk.Steps - steps);
    }

    static void Set(Main main, float watch = 60f)
    {
        _t = MissionTests.Board(main);
        _t.Cycle.StoryChance = 0f; _t.Cycle.BroadcastChance = 0f; _t.Sim.ContactChance = 0f;
        _t.Opening.Next(); _t.Opening.Next(); _t.Opening.Skip();
        _t.TakeRoad(true);
        _t.CommitRoad();
        _t.Cycle.WatchDelay = 2.4f; _t.Cycle.RoadDelay = watch;
        _t.EndDay();
        Wait(0.5f);
    }

    public static void Run(Main main)
    {
        Set(main);
        Menus();
        Stops(main);
        Pace(main);
        SaveGame.Delete();
    }

    static void Menus()
    {
        var c = _t.Cycle;
        var person = _t.Crew.First(p => p.IsHuman && !p.IsCommander);
        var menus = new (string name, System.Action open, System.Func<bool> up, System.Action shut)[]
        {
            ("sector map", () => Press(Key.M), () => _t.RouteOpen, () => Press(Key.M)),
            ("intercom", () => Press(Key.I), () => _t.IntercomOpen, () => Press(Key.I)),
            ("gunnery log", () => Press(Key.G), () => _t.GunsOpen, () => Press(Key.G)),
            ("hull drawing", () => Press(Key.B), () => _t.PlanOpen, () => Press(Key.B)),
            ("science sheet", () => { _t.Sim.March.Stations = false; Press(Key.J); }, () => _t.LabOpen, () => { Press(Key.J); _t.Sim.March.Stations = true; }), // shut on Mission 1, which is what this march is
            ("gunnery station", () => Press(Key.V), () => _t.ScopeOpen, () => _t.ToggleScope()),
            ("comms log", () => Press(Key.L), () => _t.RadioOpen && _t.ShowDossier, () => _t.ToggleRadio()),
            ("codex", () => Press(Key.K), () => _t.RadioOpen && _t.ShowCodex, () => _t.ToggleRadio()),
            ("radio", () => Press(Key.T), () => _t.RadioOpen, () => _t.ToggleRadio()),
            ("personnel file", () => _t.OpenFile(person), () => _t.FileOn == person, () => _t.CloseFile()),
        };
        var bad = new List<string>();
        foreach (var (name, open, up, shut) in menus)
        {
            open();
            bool shown = up();
            var (road, steps) = Walked(4f);
            if (!shown || !up()) bad.Add($"{name} does not stay open");
            if (c.Phase != DayPhase.Resolving || Mathf.Abs(road - 4f / 60f) > 0.004f || steps < 2) bad.Add($"{name}: {road:0.000} of the road, {steps} steps, {c.Phase}");
            if (_t.Motion != HullState.Marching || _t.Walk.Force <= 0f) bad.Add($"{name}: {_t.Motion}");
            shut();
            if (up()) bad.Add($"{name} does not close");
        }
        Check("travel: she keeps walking, step for step, with every one of ten menus open", bad.Count == 0, string.Join("; ", bad));

        float was = c.RoadPart;
        int noise = _t.Sim.Sights.Pings;
        _t.ToggleScope();
        _t.PingRadar();
        Wait(1f);
        _t.ToggleScope();
        _t.OpenFile(person);
        var talk = _t.Talk("holding");
        _t.CloseFile();
        Check("travel: on the road the radar can be pinged and people can be talked to", _t.Sim.Sights.Pings > noise && talk && c.RoadPart > was, $"pings {noise} -> {_t.Sim.Sights.Pings}, talk {talk}, {_t.Sim.Sights.Report}");
    }

    static void Stops(Main main)
    {
        var (s, c) = (_t.Sim, _t.Cycle);
        float at = c.RoadPart;
        main.Pause.Toggle();
        bool frozen = !_t.CanProcess() && c.RoadPart == at;
        main.Pause.Toggle();
        Check("travel: Esc is what stops the clock", frozen && _t.CanProcess() && at > 0.3f, $"{at:0.00}");

        Press(Key.Space);
        Wait(0.8f);
        var held = Walked(5f);
        bool still = s.SilentRunning && held == (0f, 0) && c.RoadPart > 0.3f;
        Press(Key.Space);
        var on = Walked(3f);
        Check("travel: Silent Running in the middle of a stretch holds her where she is; lifted, she goes on from there", still && !s.SilentRunning && on.road > 0.04f && on.steps > 0 && c.RoadPart > at, $"held {held}, then {on}");

        int walked = s.March.Walked;
        for (float t = 0; t < 70f && s.March.Walked == walked && c.Phase == DayPhase.Resolving; t += (float)Dt) _t._Process(Dt);
        bool arrived = s.March.Walked > walked || c.Phase is DayPhase.Event or DayPhase.Action;
        for (int i = 0; i < 60 && c.Phase == DayPhase.Resolving && c.RoadPart > 0.1f; i++) _t._Process(Dt);
        Check("travel: the end of the stretch is a halt, and there she stands", arrived && c.RoadPart < 0.1f, $"{c.Phase} {c.RoadPart:0.00} walked {walked} -> {s.March.Walked}");
    }

    static void Pace(Main main)
    {
        Set(main, 45f);
        var c = _t.Cycle;
        float seconds = 0.5f;
        for (; seconds < 90f && c.Phase == DayPhase.Resolving && _t.Sim.March.Walked == 0; seconds += (float)Dt) _t._Process(Dt);
        Check("travel: a watch on the road takes the 45 seconds it says", seconds is > 43f and < 47f, $"{seconds:0.0} s");
        float was = Settings.WatchSeconds;
        _t.Paced = true;
        Settings.WatchSeconds = 80f;
        _t._Process(Dt);
        bool follows = Mathf.IsEqualApprox(c.RoadDelay, 80f);
        Settings.WatchSeconds = was;
        _t.Paced = false;
        Check("travel: the length of a watch follows the slider in Options, 45 seconds unless it is moved", follows && Settings.WatchSeconds >= 10f);
        c.RoadDelay = 0f;
    }
}
