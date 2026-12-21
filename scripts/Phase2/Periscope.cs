using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>Something that can be seen through the periscope. Loaded from res://data/scope/*.json.</summary>
public sealed class Sighting : StoryEntry
{
    /// <summary>The silhouette PeriscopeView paints.</summary>
    public string Shape = "";
    /// <summary>What sits at the bearing of the current radar contact, which is rarely what radar calls it.</summary>
    public bool Contact;
    /// <summary>What sits where a false radar return is. Always nothing good.</summary>
    public bool Ghost;

    public static Sighting From(string file, Dict d) =>
        new Sighting { Shape = Sv.S(d, "shape"), Contact = Sv.B(d, "contact"), Ghost = Sv.B(d, "ghost") }.Read<Sighting>(file, d);
}

/// <summary>The Deck 1 periscope: the only eye outside the hull short of opening the hatch. It runs on its own small battery and the
/// mast is not quiet. Turn it, hold a shape in the reticle until it resolves, and it is filed next to what A.E.G.I.S. claims.</summary>
public sealed partial class Periscope
{
    public const string Dir = "res://data/scope/";
    public const float RaiseCharge = 8f, TurnCharge = 0.04f, FixCharge = 16f, RaiseNoise = 4f, FixNoise = 2f, Recharge = 60f, SilentRecharge = 15f;
    public const float FieldOfView = 44f, OnTarget = 6f, FixSeconds = 1.5f;
    public const int ShapesPerDay = 3;

    public sealed class Fix { public Sighting What; public float Bearing; }

    public static readonly List<string> Errors = new();
    static List<Sighting> _all;
    public static List<Sighting> All => _all ??= DataFile.List(Dir, "sightings", Errors).Select(e => Sighting.From(e.file, e.entry)).ToList();

    public float Bearing { get; private set; }
    public float Charge { get; private set; } = 100f;
    public float NoiseToday { get; private set; }
    public float Focus { get; private set; }
    public bool Raised { get; private set; }
    /// <summary>What is out there today.</summary>
    public readonly List<Fix> Field = new();

    readonly TankSim _sim;
    public Periscope(TankSim sim) { _sim = sim; }

    public bool Manned => _sim.Staffed("scope");
    public string Refusal => Charge < RaiseCharge ? "PERISCOPE BATTERY FLAT. It recharges overnight, slower in Silent Running." : "";
    public static bool Seen(TankSim s, string id) => s.Story.Has("saw_" + id);

    /// <summary>New day: recharge, and scatter a few shapes nobody has identified yet around the horizon.</summary>
    public void NewDay()
    {
        Lower();
        if (_sim.Day > 1) Charge = Mathf.Min(100f, Charge + (_sim.SilentRunning ? SilentRecharge : Recharge));
        NoiseToday = 0f;
        Field.Clear();
        for (int i = 0; i < ShapesPerDay; i++)
        {
            var what = StoryData.Pick(_sim, All.Where(s => !s.Contact && !s.Ghost && !Seen(_sim, s.Id) && s.Fits(_sim) && Field.All(f => f.What != s)));
            if (what != null) Field.Add(new Fix { What = what, Bearing = Free((float)_sim.Roll() * 360f) });
        }
        if (StoryData.Pick(_sim, All.Where(s => s.Contact && !Seen(_sim, s.Id) && s.Fits(_sim))) is { } contact) Field.Add(new Fix { What = contact });
        if (All.FirstOrDefault(s => s.Ghost && !Seen(_sim, s.Id)) is { } ghost) Field.Add(new Fix { What = ghost });
    }

    /// <summary>Keep shapes far enough apart that only one can be in the reticle.</summary>
    float Free(float at)
    {
        for (int i = 0; i < 24 && Field.Any(f => Mathf.Abs(Off(f.Bearing, at)) < 30f); i++) at = Mathf.PosMod(at + 17f, 360f);
        return Mathf.Round(at);
    }

    public static float Off(float target, float from) => Mathf.PosMod(target - from + 180f, 360f) - 180f;

    /// <summary>Everything that can be seen right now. The radar contact and the ghost only while they are on the radar.</summary>
    public IEnumerable<Fix> Visible()
    {
        foreach (var f in Field)
        {
            if (f.What.Contact) { if (_sim.Threat.Active) yield return new Fix { What = f.What, Bearing = _sim.Threat.Bearing }; }
            else if (f.What.Ghost) { if (_sim.Story.GhostDay == _sim.Day) yield return new Fix { What = f.What, Bearing = _sim.Story.GhostBearing }; }
            else yield return f;
        }
    }

    public Fix InReticle => !Raised ? null : Visible().Where(f => Mathf.Abs(Off(f.Bearing, Bearing)) <= OnTarget).MinBy(f => Mathf.Abs(Off(f.Bearing, Bearing)));

    public bool Raise()
    {
        if (Raised) return true;
        if (Refusal != "") return false;
        Charge -= RaiseCharge;
        Noise(RaiseNoise);
        Focus = 0f;
        return Raised = true;
    }

    public void Lower() { Raised = false; Focus = 0f; }

    void Noise(float n) { NoiseToday += n; _sim.NoiseSpike += n; }

    void Drain(float d)
    {
        Charge = Mathf.Max(0f, Charge - d);
        if (Charge <= 0f) Lower();
    }

    public void Turn(float degrees)
    {
        if (!Raised || degrees == 0f) return;
        var before = InReticle?.What;
        Bearing = Mathf.PosMod(Bearing + degrees, 360f);
        Drain(Mathf.Abs(degrees) * TurnCharge);
        if (InReticle?.What != before) Focus = 0f;
    }

    public void Point(float bearing) { if (Raised) { Bearing = Mathf.PosMod(bearing, 360f); Focus = 0f; } }

    /// <summary>Hold a shape in the reticle: it resolves faster with someone posted at the scope. Returns the new dossier page once.</summary>
    public Record Tick(float dt)
    {
        var fix = InReticle;
        if (fix == null) { Focus = Mathf.Max(0f, Focus - dt * 2f); return null; }
        if (Focus >= 1f) return null;
        Focus = Mathf.Min(1f, Focus + dt / FixSeconds * (Manned ? 1.6f : 1f));
        if (Focus < 1f || Seen(_sim, fix.What.Id)) return null;
        var s = fix.What;
        _sim.FileRecord("SCOPE", s.Id, $"PERISCOPE, BEARING {fix.Bearing:000}", s.Title, s.Text, s.Claim, s.Note);
        _sim.Story.Flags.Add("saw_" + s.Id);
        _sim.Story.Flags.Add("used_scope");
        Effects.Apply(_sim, s.Effects);
        _sim.Overnight.Add("scope");
        _sim.Say($"PERISCOPE: {_sim.Fill(s.Title)}, bearing {fix.Bearing:000}. Filed in the dossier.", false);
        Noise(FixNoise);
        Drain(FixCharge);
        return _sim.Story.Dossier.LastOrDefault(r => r.Kind == "SCOPE" && r.Id == s.Id);
    }
}
