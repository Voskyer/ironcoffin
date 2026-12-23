using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>What the hologram on the sector map is doing.</summary>
public enum HoloState { Standing, Walking, StandingBy, Halted, Silent, OnTarget, Away }

/// <summary>Where the hologram walker is on the map. It has no clock of its own: it stands where the hull stands, and while a watch is
/// running it covers that watch's stretch of road in step with the footfalls. Whenever the hull is not on the move (planning, a halt,
/// Silent Running) it is a still picture. For show only: it reads the march and changes nothing.</summary>
public sealed class HoloTrack
{
    /// <summary>How far along the whole road the walker is shown, in watches from the start of the mission.</summary>
    public float Shown { get; private set; }
    /// <summary>0 = both feet planted, 1 = full stride; and how far through the stride it is.</summary>
    public float Gait { get; private set; }
    public float Step { get; private set; }
    public HoloState State { get; private set; }
    /// <summary>The place it is passing or standing at, else -1.</summary>
    public int Place { get; private set; } = -1;

    static IEnumerable<int> Path(March m) => m.Trail.Concat(m.Plan);

    /// <summary>Where the hull really is, on the same scale as <see cref="Shown"/>.</summary>
    public static float Covered(March m) => m.Map == null ? 0f : m.Map.LegsOf(m.Trail.Append(m.At).ToList()).Sum(l => l.Watches) + m.Walked;

    /// <summary>`into` = how much of the present stretch of road is walked (0-1); she stays there when Silent Running or a card stops her; `walk` = the hull's own walking rhythm.</summary>
    public void Tick(March m, HullState hull, float into, WalkCycle walk)
    {
        if (m?.Map == null) return;
        bool moving = HullMotion.Force(hull) > 0f;
        Shown = Covered(m) + (m.Detour == 0 && hull is HullState.Marching or HullState.Silent or HullState.Fighting or HullState.Ready ? Mathf.Clamp(into, 0f, 1f) : 0f);
        Place = Places(m).Where(p => Mathf.IsEqualApprox(p.at, Shown)).Select(p => p.node).DefaultIfEmpty(-1).First();
        Gait = m.Detour > 0 ? 0f : walk?.Force ?? 0f; // off the road there is no road to show her on; else it settles onto both feet as the sway of the hull dies away
        Step = Gait > 0f ? walk.Stride : 0f;
        State = m.Detour > 0 && hull != HullState.Silent ? HoloState.Away
            : moving ? HoloState.Walking
            : hull == HullState.Silent ? HoloState.Silent
            : hull == HullState.OnTarget ? HoloState.OnTarget
            : hull == HullState.Halted || Place >= 0 && m.Rested.Contains(Place) ? HoloState.Halted
            : hull == HullState.Ready ? HoloState.StandingBy : HoloState.Standing;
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
        HoloState.Walking => "WALKING", HoloState.StandingBy => "STANDING BY", HoloState.Halted => "HALTED",
        HoloState.Silent => "HELD: SILENT RUNNING", HoloState.OnTarget => "ON TARGET", HoloState.Away => "OFF THE ROAD", _ => "STANDING",
    };
}
