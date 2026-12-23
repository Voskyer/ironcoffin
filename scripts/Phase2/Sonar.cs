using System.Collections.Generic;
using Godot;

namespace IronCoffin.Phase2;

/// <summary>Something on the radar glass that the beam can strike: where it is drawn, and whether it has been pinged to a fix.</summary>
public readonly record struct Echo(float Bearing, float Range, bool Fixed);

/// <summary>The note the radar set gives each time its beam passes a contact (v0.26). Heard ONLY at the gunnery station, with the set alive and
/// something on the glass that moves: no contact, no note. Ground and wreckage send nothing back worth hearing. Pure sums: no dice, no stats,
/// nothing saved. UI/SonarEar.cs listens for it; RadarDisplay draws a contact exactly where this says it is.</summary>
public static class Sonar
{
    /// <summary>The echo off a contact, and the pulse the set sends out when the player pings.</summary>
    public const string Return = "sonar", Out = "sonar_out";
    /// <summary>A false return has a bearing and no range: the set puts it here.</summary>
    public const float GhostRange = 45f;

    /// <summary>The middle of the smear an unpinged contact leaves: the right side of the sky, and no more than that.</summary>
    public static float SmearAt(Target t) => t.Bearing + (t.Range * 7f + t.Bearing) % 24f - 12f;

    /// <summary>Everything on the glass that answers the beam at this moment. Empty = the set is silent.</summary>
    public static List<Echo> Echoes(TankSim s)
    {
        var all = new List<Echo>();
        if (!s.RadarOnline) return all;
        if (s.Sights.Now is { } t) all.Add(s.Sights.Plotted ? new Echo(t.Bearing, t.Range, true) : new Echo(SmearAt(t), t.Range, false));
        if (s.Story.GhostDay == s.Day) all.Add(new Echo(s.Story.GhostBearing, GhostRange, false));
        return all;
    }

    /// <summary>0 at the edge of the glass, 1 on top of the hull.</summary>
    public static float Near(float range) => 1f - Mathf.Clamp(range / UI.RadarDisplay.Edge, 0f, 1f);

    /// <summary>Closer is a little louder and a little higher; a smear nobody has pinged is fainter than a fix.</summary>
    public static float Db(Echo e) => Mathf.Lerp(-19f, -10f, Near(e.Range)) - (e.Fixed ? 0f : 3f);
    public static float Pitch(Echo e) => Mathf.Lerp(0.94f, 1.07f, Near(e.Range));

    /// <summary>Did the beam, turning from one angle to the next (radians, as RadarDisplay turns it), pass over this bearing?</summary>
    public static bool Crossed(float from, float to, float bearing)
    {
        float turned = Mathf.PosMod(to - from, Mathf.Tau), at = Mathf.PosMod(Mathf.DegToRad(bearing - 90f) - from, Mathf.Tau);
        return turned > 0f && turned < Mathf.Pi && at > 0f && at <= turned;
    }
}
