using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>What the hologram on the sector map is doing.</summary>
public enum HoloState { Standing, Walking, UnderWay, Halted, Silent, OnTarget }

/// <summary>Where the hologram walker is on the map. It follows the hull instead of jumping to it: along the road leg by leg, standing still
/// for a moment wherever the hull really halted. If the map was shut meanwhile, it walks the missed stretch when the map is opened again.
/// For show only: it reads the march and changes nothing.</summary>
public sealed class HoloTrack
{
    /// <summary>Watches of road per second at an ordinary pace, the longest a catch-up may take, and how long a halt on the way is held.</summary>
    public const float Pace = 0.5f, CatchUp = 4f, Pause = 1.1f;
    /// <summary>Seconds for one full stride (both feet).</summary>
    const float Stride = 1.7f;

    /// <summary>How far along the whole road the walker is shown, in watches from the start of the mission.</summary>
    public float Shown { get; private set; }
    /// <summary>0 = both feet planted, 1 = full stride; and how far through the stride it is.</summary>
    public float Gait { get; private set; }
    public float Step { get; private set; }
    public HoloState State { get; private set; }
    /// <summary>The place it is passing or standing at, else -1.</summary>
    public int Place { get; private set; } = -1;
    string _road = "";
    float _rest;

    static IEnumerable<int> Path(March m) => m.Trail.Concat(m.Plan);

    /// <summary>Where the hull really is, on the same scale as <see cref="Shown"/>.</summary>
    public static float Covered(March m) => m.Map == null ? 0f : m.Map.LegsOf(m.Trail.Append(m.At).ToList()).Sum(l => l.Watches) + m.Walked;

    public void Tick(March m, bool silent, float dt)
    {
        if (m?.Map == null) { _road = ""; return; }
        float goal = Covered(m);
        string road = $"{m.RunSeed}/{m.MissionId}/{m.Done.Count}";
        if (road != _road || Shown > goal) { _road = road; Shown = goal; _rest = 0f; }
        bool moving = false;
        if (_rest > 0f) _rest -= dt;
        else if (Shown < goal)
        {
            moving = true;
            float next = Mathf.Min(goal, Shown + dt * Mathf.Max(Pace, (goal - Shown) / CatchUp));
            foreach (var (node, at) in Places(m))
                if (at > Shown && at <= next && m.Rested.Contains(node)) { next = at; _rest = Pause; break; }
            Shown = next;
        }
        Place = Places(m).Where(p => Mathf.IsEqualApprox(p.at, Shown)).Select(p => p.node).DefaultIfEmpty(-1).First();
        Gait = Mathf.MoveToward(Gait, moving ? 1f : 0f, dt * 2.5f);
        Step = Gait > 0f ? Mathf.PosMod(Step + dt / Stride, 1f) : 0f;
        bool there = Shown >= goal;
        State = moving ? HoloState.Walking
            : Place >= 0 && m.Rested.Contains(Place) && (!there || m.Walked == 0) ? HoloState.Halted
            : m.OnTarget ? HoloState.OnTarget
            : silent ? HoloState.Silent
            : m.Delay > 0 ? HoloState.Halted
            : m.Underway ? HoloState.UnderWay : HoloState.Standing;
    }

    /// <summary>Every place on the road with its distance from the start.</summary>
    static IEnumerable<(int node, float at)> Places(March m)
    {
        float sum = 0f;
        int last = -1;
        foreach (int n in Path(m))
        {
            if (last >= 0) sum += m.Map.Leg(last, n)?.Watches ?? 0;
            last = n;
            yield return (n, sum);
        }
    }

    /// <summary>The leg the walker is on and how much of it is behind it. At the end of the road both places are the same.</summary>
    public (int from, int to, float along) On(March m)
    {
        var path = Places(m).ToList();
        for (int i = 1; i < path.Count; i++)
            if (Shown < path[i].at) return (path[i - 1].node, path[i].node, (Shown - path[i - 1].at) / (path[i].at - path[i - 1].at));
        return (path[^1].node, path[^1].node, 0f);
    }

    public string Label => State switch
    {
        HoloState.Walking => "WALKING", HoloState.UnderWay => "UNDER WAY", HoloState.Halted => "HALTED",
        HoloState.Silent => "STANDING SILENT", HoloState.OnTarget => "ON TARGET", _ => "STANDING",
    };
}
