using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>Where the Commander's choices are leading: with the system, against it, or still on the fence.</summary>
public enum Track { System, Undecided, Defiant }

/// <summary>One page of the COMMS LOG / DOSSIER. Claim is what A.E.G.I.S. says; Text is what was heard, seen or ordered.</summary>
public sealed class Record
{
    public string Kind = "", Id = "", Source = "", Title = "", Text = "", Claim = "", Note = "";
    public int Day;
}

/// <summary>The run's memory: flags, alignment, delayed consequences, the dossier, grudges between crew, sealed stations.
/// Pure state. Conditions.cs reads it, Effects.cs writes it, and all of it is saved.</summary>
public sealed class StoryState
{
    public const float TrackAt = 25f;

    /// <summary>-100 = defies the system, +100 = trusts the system.</summary>
    public float Alignment;
    public readonly HashSet<string> Flags = new();
    public readonly List<(string id, int day)> Due = new();
    public readonly List<Record> Dossier = new();
    public readonly Dictionary<string, float> Friction = new();
    /// <summary>Stations a Steward has sealed for the day.</summary>
    public readonly HashSet<string> Locked = new();
    public StewardStage Stage = StewardStage.Offline;
    /// <summary>Extra Steward hostility on top of low compliance. Fades a little every day.</summary>
    public float Pressure;
    public string LostId = "", RescuedId = "";
    /// <summary>Who forced the galley lockers last night.</summary>
    public string ThiefId = "";
    /// <summary>How many stages WARDEN is ahead of what anyone was told, today (0 or 1).</summary>
    public int WardenDrift;
    /// <summary>The day a false radar return is on the screen, and where.</summary>
    public int GhostDay;
    public float GhostBearing;

    public Track Track => Alignment >= TrackAt ? Track.System : Alignment <= -TrackAt ? Track.Defiant : Track.Undecided;
    public string TrackLabel => Track switch { Track.System => "WITH THE SYSTEM", Track.Defiant => "DEFIANT", _ => "UNDECIDED" };
    public bool Has(string flag) => Flags.Contains(flag);
    /// <summary>How many separate proofs that A.E.G.I.S. lies have been collected.</summary>
    public int Proofs => Flags.Count(f => f.StartsWith("proof_"));

    public void Schedule(string id, int day) { if (Due.All(d => d.id != id)) Due.Add((id, day)); }

    public void File(Record r)
    {
        if (Dossier.Any(o => o.Kind == r.Kind && o.Id == r.Id)) return;
        Dossier.Add(r);
    }

    public string LastTitle(string kind) => Dossier.LastOrDefault(r => r.Kind == kind)?.Title ?? "it";

    // ---------- grudges between two crewmates ----------
    public static string Pair(string a, string b) => string.CompareOrdinal(a, b) < 0 ? a + "|" + b : b + "|" + a;
    public float FrictionOf(string a, string b) => Friction.GetValueOrDefault(Pair(a, b));
    public void AddFriction(string a, string b, float d) => Friction[Pair(a, b)] = Mathf.Clamp(FrictionOf(a, b) + d, 0f, 100f);

    // ---------- save ----------
    public Dict Capture()
    {
        var friction = new Dict();
        foreach (var (pair, v) in Friction.OrderBy(p => p.Key, StringComparer.Ordinal)) friction[pair] = v;
        return new Dict
        {
            ["alignment"] = Alignment, ["flags"] = Sv.Strings(Flags.OrderBy(f => f, StringComparer.Ordinal)),
            ["due"] = new Godot.Collections.Array(Due.Select(d => (Variant)new Dict { ["id"] = d.id, ["day"] = d.day })),
            ["friction"] = friction, ["locked"] = Sv.Strings(Locked.OrderBy(f => f, StringComparer.Ordinal)),
            ["stage"] = (int)Stage, ["pressure"] = Pressure, ["lost"] = LostId, ["thief"] = ThiefId, ["warden_drift"] = WardenDrift, ["rescued"] = RescuedId,
            ["ghost_day"] = GhostDay, ["ghost_bearing"] = GhostBearing,
            ["dossier"] = new Godot.Collections.Array(Dossier.Select(r => (Variant)new Dict
            {
                ["kind"] = r.Kind, ["id"] = r.Id, ["day"] = r.Day, ["source"] = r.Source, ["title"] = r.Title,
                ["text"] = r.Text, ["claim"] = r.Claim, ["note"] = r.Note,
            })),
        };
    }

    public void Restore(Dict d)
    {
        Alignment = Sv.F(d, "alignment");
        Flags.Clear(); Flags.UnionWith(Sv.Strings(d, "flags"));
        Due.Clear(); Due.AddRange(DataFile.Objects(d, "due").Select(x => (Sv.S(x, "id"), Sv.I(x, "day"))));
        Friction.Clear();
        foreach (var (pair, v) in Sv.D(d, "friction")) Friction[pair.AsString()] = v.AsSingle();
        Locked.Clear(); Locked.UnionWith(Sv.Strings(d, "locked"));
        Stage = (StewardStage)Sv.I(d, "stage"); Pressure = Sv.F(d, "pressure"); LostId = Sv.S(d, "lost"); ThiefId = Sv.S(d, "thief"); WardenDrift = Sv.I(d, "warden_drift"); RescuedId = Sv.S(d, "rescued");
        GhostDay = Sv.I(d, "ghost_day"); GhostBearing = Sv.F(d, "ghost_bearing");
        Dossier.Clear();
        Dossier.AddRange(DataFile.Objects(d, "dossier").Select(r => new Record
        {
            Kind = Sv.S(r, "kind"), Id = Sv.S(r, "id"), Day = Sv.I(r, "day"), Source = Sv.S(r, "source"), Title = Sv.S(r, "title"),
            Text = Sv.S(r, "text"), Claim = Sv.S(r, "claim"), Note = Sv.S(r, "note"),
        }));
    }
}
