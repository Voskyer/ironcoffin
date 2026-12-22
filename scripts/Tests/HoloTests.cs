using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase1;
using IronCoffin.Phase2;
using IronCoffin.UI;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>v0.16: the alarm light breathes and never strobes, the hologram on the sector map follows the hull, and every picture of the
/// Commander is there and whole.</summary>
public static class HoloTests
{
    const float Dt = 1f / 30f;

    public static void Pure() { Light(); Follow(); Commander(); }

    static void Light()
    {
        var level = Enumerable.Range(0, (int)(ShipScene.Duration / Dt)).Select(i => AlertGlow.Level(i * Dt, i * Dt / ShipScene.Duration)).ToList();
        int swells = Enumerable.Range(1, level.Count - 2).Count(i => level[i] > level[i - 1] && level[i] >= level[i + 1]);
        float jump = level.Zip(level.Skip(1), (a, b) => Mathf.Abs(b - a)).Max() / Dt;
        Check("alarm light: one slow breath every few seconds for the whole 90, never a strobe", swells <= 20 && jump < 1.2f && level[0] == 0f && level.All(l => l is >= 0f and <= 1f), $"{swells} swells, fastest change {jump:0.00} a second");
        Check("alarm light: it deepens towards the end instead of speeding up", level.TakeLast(300).Max() > level.Skip(60).Take(300).Max() + 0.15f);
    }

    static TankSim Sim(out March m)
    {
        var r = new StoryRig(3);
        r.Sim.GiveMission(RouteData.Missions[0].Id);
        m = r.Sim.March;
        m.Take(m.Map.Safest);
        return r.Sim;
    }

    static void Follow()
    {
        var s = Sim(out var m);
        int halt = m.Plan.Skip(1).First(n => m.Map.Node(n).CanHalt), after = m.Plan[m.Plan.IndexOf(halt) + 1];
        m.Chosen.Add(halt);
        var track = new HoloTrack();
        var walk = new WalkCycle();
        float into = 0f;
        void Run(float sec, HullState hull, float watch = 0f)
        {
            for (float t = 0; t < sec; t += Dt)
            {
                walk.Tick(Dt, HullMotion.Force(hull));
                into = watch > 0f ? Mathf.Min(1f, into + Dt / watch) : 0f;
                track.Tick(m, hull, into, walk);
            }
        }
        Run(1f, HullState.Standing);
        bool still = track is { State: HoloState.Standing, Shown: 0f, Gait: 0f, Step: 0f };
        s.Commit();
        Run(5f, HullState.Ready);
        Check("hologram: a road that is set moves nothing; it stands by, a still picture, until a watch runs", still && track is { State: HoloState.StandingBy, Shown: 0f, Gait: 0f, Step: 0f }, $"{track.State} at {track.Shown}");

        // three watches of road, one after the other: it covers each in step with the hull and never jumps
        float last = 0f, longest = 0f;
        bool forward = true, instep = true;
        for (int w = 0; w < 3; w++)
        {
            into = 0f;
            for (float t = 0; t < 2.4f; t += Dt)
            {
                Run(Dt * 0.5f, HullState.Marching, 2.4f);
                forward &= track.Shown >= last;
                longest = Mathf.Max(longest, track.Shown - last);
                last = track.Shown;
                instep &= track.State == HoloState.Walking && track.Gait == walk.Force && track.Step == walk.Stride;
            }
            m.Walked++;
            if (m.Walked >= m.Leg.Watches) m.Step();
        }
        Check("hologram: while a watch runs it covers that stretch of road on the hull's own footfalls, without a jump", forward && instep && longest < 0.1f && Mathf.IsEqualApprox(last, HoloTrack.Covered(m), 0.02f), $"at {last:0.00} of {HoloTrack.Covered(m)}, longest step {longest:0.00} watches");

        while (m.At != halt) m.Step();
        m.Walked = 0;
        m.Rested.Add(halt);
        Run(1f, HullState.Halted);
        bool rests = track.State == HoloState.Halted && track.Place == halt && track.Gait == 0f && track.Shown == HoloTrack.Covered(m);
        m.Step();
        Run(1f, HullState.Halted);
        var (from, to, along) = track.On(m);
        Check("hologram: it halts where the hull halts, on both feet, facing the road ahead", rests && from == after && along == 0f && m.At == after, $"{from}>{to}, at {m.At}, halt {halt}, after {after}");
        var fresh = new HoloTrack();
        fresh.Tick(m, HullState.Silent, 0f, new WalkCycle());
        Check("hologram: a loaded game shows it where the hull stands, and says so when Silent Running holds it", fresh.Shown == HoloTrack.Covered(m) && fresh is { State: HoloState.Silent, Gait: 0f } && fresh.Label.Contains("SILENT RUNNING"), $"{fresh.State} {fresh.Shown}");

        var copy = new March();
        copy.Restore(m.Capture());
        bool same = Json.Stringify(copy.Capture()) == Json.Stringify(m.Capture()) && copy.Trail.SequenceEqual(m.Trail) && copy.Rested.SetEquals(m.Rested) && copy.Trail.Count > 0;
        var old = m.Capture();
        old.Remove("trail"); old.Remove("rested");
        copy.Restore(old);
        copy.Finish(9);
        Check("hologram: the road behind is saved, and a save from before it existed still loads", same && copy.Trail.Count == 0);
    }

    /// <summary>Every sheet, every mood, no empty frame, nothing the size of somebody else's.</summary>
    static void Commander()
    {
        var bad = new List<string>();
        Image Load(string path) { var i = ResourceLoader.Exists("res://assets/art/" + path) ? GD.Load<Texture2D>("res://assets/art/" + path).GetImage() : null; if (i == null) bad.Add(path + " missing"); return i; }
        foreach (var (clip, frames) in new[] { ("idle", 8), ("walk", 8), ("operate", 8), ("sit", 9), ("eat", 6), ("talk", 13) })
            foreach (string side in new[] { "se", "ne" })
            {
                string path = $"people/hale/{clip}_{side}.png";
                if (Load(path) is not { } im) continue;
                if (im.GetSize() != new Vector2I(96 * frames, 96)) { bad.Add($"{path} is {im.GetSize()}"); continue; }
                for (int i = 0; i < frames; i++)
                {
                    var used = im.GetRegion(new Rect2I(i * 96, 0, 96, 96)).GetUsedRect();
                    if (used.Size.Y < 40 || used.Size.X < 14) bad.Add($"{path} frame {i} is {used.Size}");
                }
            }
        if (Load("people/hale/sleep.png") is { } nap && nap.GetSize() != new Vector2I(640, 128)) bad.Add("sleep.png is " + nap.GetSize());
        if (Load("people/hale.png") is { } body && body.GetSize() != new Vector2I(64, 64)) bad.Add("hale.png is " + body.GetSize());
        var face = Load("people/portrait_hale.png");
        foreach (string mood in new[] { "content", "stressed", "upset", "angry", "fractured" })
            if (Load($"people/moods/hale_{mood}.png") is { } m && face != null && (m.GetSize() != face.GetSize() || m.GetUsedRect() != face.GetUsedRect())) bad.Add($"mood {mood} is not the same bust as the portrait");
        Check("Commander: every sheet, frame, mood and portrait is there and whole", bad.Count == 0, string.Join("; ", bad.Take(5)));
    }

    /// <summary>Through the real scenes: no red in the cold open, the light in the 90 seconds, the map while the watches run.</summary>
    public static void Watching(TankScene t)
    {
        var s = t.Sim;
        var panel = t.GetChildren().OfType<RoutePanel>().First();
        t.EndDay();
        for (int i = 0; i < 300 && t.Cycle.Phase != DayPhase.Resolving; i++) t.Tick(Dt);
        t.ToggleRoute();
        panel._Process(Dt);
        int road = s.March.Plan.Count, halts = s.March.Chosen.Count;
        t.PickPlace(s.March.Plan[^1]); t.TakeRoad(false); t.HoldRoad();
        bool locked = panel.Commit.Disabled && s.March.Plan.Count == road && s.March.Chosen.Count == halts && s.March.Underway;
        bool up = t.Cycle.Phase == DayPhase.Resolving && t.RouteOpen && panel.Sheet.IsVisibleInTree();
        t.ToggleRoute();
        Check("sector map: it can be opened to watch while the watches run, and nothing on it can be changed then", up && locked && !t.RouteOpen);
    }
}
