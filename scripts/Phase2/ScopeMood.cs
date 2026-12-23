using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>A shape that only bad air shows (data/scope/dread.json). Never a target, never filed, never on the radar.</summary>
public sealed record DreadShape(string Id, string File, float Scale, float Sunk, string[] Grounds)
{
    public bool Belongs(string vista) => Grounds.Length == 0 || Grounds.Contains(vista);
}

/// <summary>What state the glass and the air in front of it are in (v0.26): interference, cracks, frost, and the part of the sky that is simply
/// not there on the march to the Small Mercy. Worked out from numbers that already exist. It changes nothing, rolls no dice and is not saved;
/// UI/ScopeDread.cs and UI/ScopeWear.cs paint what it says.</summary>
public static class ScopeMood
{
    /// <summary>Hull under these: one crack in the glass, then the glass starred right across and arcing.</summary>
    public const float CrackAt = 60f, ShatterAt = 35f;

    static List<DreadShape> _shapes;
    public static List<DreadShape> Shapes => _shapes ??= DataFile.List(Periscope.Dir, "dread", Periscope.Errors)
        .Select(e => new DreadShape(Sv.S(e.entry, "id"), Sv.S(e.entry, "file"), Sv.F(e.entry, "scale", 0.45f), Sv.F(e.entry, "sunk", 5f), DataFile.Strings(e.entry, "grounds"))).ToList();
    static string[] _fog;
    public static string[] Fog => _fog ??= DataFile.Files(Periscope.Dir, new List<string>()).Select(f => f.root).Where(r => r.ContainsKey("fog")).SelectMany(r => DataFile.Strings(r, "fog")).ToArray();

    /// <summary>How much the air is in the way, 0 to 1: a jammed radar, the Blind Zone between jams, or country that is fog by nature.
    /// Nothing on Mission 1 (nobody else exists yet) and nothing on the march to the Small Mercy (nothing else comes near).</summary>
    public static float Interference(TankSim s) =>
        s.Alone || Blocked(s) != null ? 0f : s.RadarJammed ? 1f : s.March.Mission is { Blind: > 0 } ? 0.55f : Fog.Contains(Outside.Of(s)) ? 0.35f : 0f;

    public static int Cracks(TankSim s) => s.Hull < ShatterAt ? 2 : s.Hull < CrackAt ? 1 : 0;

    /// <summary>Ice on the lens once the hull has gone cold (Silent Running, an open hatch).</summary>
    public static float Frost(TankSim s) => Mathf.Clamp((s.Cold - 35f) / 45f, 0f, 1f);

    /// <summary>On the way to the dry lock there is a stretch of horizon with nothing in it: no ridge, no sky, no lamp. Wider every watch.
    /// That is all that is ever seen of what is out there (lock 31): never a shape, never an edge that could be one.</summary>
    public static (float Bearing, float Width)? Blocked(TankSim s)
    {
        var m = s.March;
        if (m.Detour <= 0 || !m.DetourThen.StartsWith("mercy")) return null;
        return (March.Mix(m.RunSeed, "dark", 0) % 360, Mathf.Clamp(150f - 45f * m.Detour, 50f, 130f));
    }

    /// <summary>Which shape the bad air shows for the n-th time in this country, if any may stand here.</summary>
    public static DreadShape Pick(string vista, int n)
    {
        var fits = Shapes.Where(d => d.Belongs(vista)).ToList();
        return fits.Count == 0 ? null : fits[Mathf.PosMod(n, fits.Count)];
    }
}
