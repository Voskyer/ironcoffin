using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>How well the guns know where to point: into the dark, on one instrument, or on both.</summary>
public enum Aim { Blind, Radar, Marked }

/// <summary>Whatever there is to shoot at, exactly where the radar and the scope both show it.</summary>
public sealed record Target(string Kind, float Bearing, float Range, bool Still);

/// <summary>The radar plot and the scope mark on the present target. The player makes both by hand at the gunnery station, and both are lost the
/// moment the target moves. Odds and shots are in FireControl.cs; what the radar and the scope draw comes from here too, so they cannot disagree.</summary>
public sealed class Sights
{
    public const float PingNoise = 2f;
    /// <summary>How wide the smear is that an echo leaves on the radar before anybody has pinged it, in degrees.</summary>
    public const float Smear = 50f;

    readonly TankSim _s;
    readonly HashSet<string> _fired = new();
    public Sights(TankSim s) { _s = s; }

    /// <summary>The radar has a fix / the scope has a mark.</summary>
    public bool Plotted { get; private set; }
    public bool Marked { get; private set; }
    /// <summary>The set has been pinged since the hull last moved: ground and wreckage show on the radar as well.</summary>
    public bool Swept { get; private set; }
    /// <summary>The last thing the station had to say: a fix, a mark, the result of a shot.</summary>
    public string Report = "";
    /// <summary>Counts pings, so that the radar can draw the ring going out.</summary>
    public int Pings { get; private set; }
    bool _fresh, _stopped;

    public Target Now => _s.Threat.Active ? new Target(_s.Threat.Kind, _s.Threat.Bearing, _s.Threat.Distance, false) : _s.OnRange ? RangeTarget : null;
    Target RangeTarget { get { var at = _s.March.Mission.D("arrival"); return new Target(Sv.S(at, "target", "TARGET"), March.Mix(_s.March.RunSeed, "range", 0) % 360, Sv.F(at, "range", 60f), true); } }
    public Aim Aim => Now == null ? Aim.Blind : Plotted && Marked ? Aim.Marked : Plotted || Marked ? Aim.Radar : Aim.Blind;
    public static string Word(Aim aim) => aim switch { Aim.Marked => "PLOTTED AND MARKED", Aim.Radar => "ONE INSTRUMENT ONLY", _ => "FIRING BLIND" };

    /// <summary>The target is somewhere else, or it is a new one: every fix is worthless. The clock stops for it unless the hull is hiding.</summary>
    public void Moved(bool stop = true)
    {
        Plotted = Marked = false;
        _fired.Clear();
        if (stop && !_s.SilentRunning) _fresh = true;
        if (_s.Threat.Active) Report = _s.RadarOnline ? $"ECHO, ROUGHLY {Rough(_s.Threat.Bearing)}. PING IT FOR A FIX." : "SOMETHING IS OUT THERE. THE RADAR IS DARK: SEARCH WITH THE SCOPE.";
    }

    /// <summary>The hull walks on: the picture is out of date.</summary>
    public void Walked() { Swept = _stopped = false; if (!_s.Threat.Active) { Plotted = Marked = false; Report = ""; } }

    /// <summary>The hull has stopped somewhere worth a look.</summary>
    public void Stopped(string where) { _fresh = _stopped = true; Swept = false; Report = $"{where}. PING THE RADAR, SWEEP THE SCOPE."; }

    /// <summary>The guns wait for the word again (each watch at the range).</summary>
    public void Wait() => _fresh = true;

    /// <summary>Should the clock stop now? Asked once for each new thing.</summary>
    public bool Take()
    {
        if (!_fresh) return false;
        _fresh = false;
        return Now != null || _stopped;
    }

    /// <summary>One pulse of the radar: an exact fix, for a little noise. False = the set is dark.</summary>
    public bool Ping()
    {
        if (!_s.RadarOnline) { Report = _s.SilentRunning ? "NO POWER TO THE RADAR." : _s.RadarJammed ? "NOTHING BUT SNOW. THE RADAR IS JAMMED." : "NOBODY IS AT THE RADAR."; return false; }
        _s.NoiseSpike += PingNoise;
        Swept = true;
        Pings++;
        _s.PingNow();
        if (Now is not { } t) { Report = "PING: GROUND CLUTTER ONLY. NOTHING THAT MOVES."; return true; }
        Plotted = true;
        Report = $"FIX: {t.Kind}, BEARING {t.Bearing:000}, RANGE {t.Range:0}.";
        return true;
    }

    /// <summary>The gunner calls the mark. The scope decides whether the target really is in the ring (Periscope.MarkReady).</summary>
    public bool Mark()
    {
        if (Now is not { } t || Marked) return false;
        Marked = true;
        Report = $"MARKED: BEARING {t.Bearing:000}. {(Plotted ? "RADAR AND SCOPE AGREE. GUNS LAID." : "NO RADAR FIX YET.")}";
        if (t.Still && _s.LookOver() is { Length: > 0 } seen) Report = seen + "\n" + Report;
        return true;
    }

    /// <summary>One shot from each weapon a watch at something that moves; a range target gives you time to reload.</summary>
    public bool Loaded(string gun) => Now is { Still: true } || !_fired.Contains(gun);
    public void Fired(string gun) => _fired.Add(gun);

    static readonly string[] Points = { "NORTH", "NORTH-EAST", "EAST", "SOUTH-EAST", "SOUTH", "SOUTH-WEST", "WEST", "NORTH-WEST" };
    public static string Rough(float bearing) => Points[Mathf.PosMod(Mathf.RoundToInt(bearing / 45f), 8)];

    public Dict Capture() => new() { ["plotted"] = Plotted, ["marked"] = Marked, ["swept"] = Swept, ["report"] = Report, ["fired"] = Sv.Strings(_fired.OrderBy(f => f, System.StringComparer.Ordinal)) };
    public void Restore(Dict d)
    {
        Plotted = Sv.B(d, "plotted"); Marked = Sv.B(d, "marked"); Swept = Sv.B(d, "swept"); Report = Sv.S(d, "report");
        _fired.Clear(); _fired.UnionWith(Sv.Strings(d, "fired"));
        _fresh = _stopped = false;
    }
}
