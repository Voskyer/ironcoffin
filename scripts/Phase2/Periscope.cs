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
    /// <summary>The countries it may stand in (empty = any), and whether it only makes sense far away, on the horizon.</summary>
    public string[] Grounds = System.Array.Empty<string>();
    public bool Far;

    /// <summary>Something that may stand anywhere stands anywhere up top. Down in the descent only what was written for a country stands in it.</summary>
    public bool Belongs(string vista) => Grounds.Length == 0 ? !Outside.Deep(vista) : Grounds.Contains(vista);

    public static Sighting From(string file, Dict d) =>
        new Sighting { Shape = Sv.S(d, "shape"), Contact = Sv.B(d, "contact"), Ghost = Sv.B(d, "ghost"), Grounds = DataFile.Strings(d, "grounds"), Far = Sv.B(d, "far") }.Read<Sighting>(file, d);
}

/// <summary>The Deck 1 periscope: the only eye outside the hull short of opening the hatch. It runs on its own small battery and the
/// mast is not quiet. Turn it, hold a shape in the reticle until it resolves, and it is filed next to what A.E.G.I.S. claims.</summary>
public sealed partial class Periscope
{
    public const string Dir = "res://data/scope/";
    public const float RaiseCharge = 8f, TurnCharge = 0.04f, FixCharge = 16f, RaiseNoise = 4f, FixNoise = 2f, Recharge = 60f, SilentRecharge = 15f;
    public const float FieldOfView = 230f / 6f, OnTarget = 6f, FixSeconds = 1.5f;
    public const int ShapesPerDay = 3;
    /// <summary>What a halt puts back into the mast battery.</summary>
    public const float HaltCharge = 40f;

    /// <summary>`Target` = the thing the guns can be laid on.</summary>
    public sealed class Fix
    {
        public Sighting What;
        public float Bearing, Range;
        public bool Target;
    }

    public static readonly List<string> Errors = new();
    static List<Sighting> _all;
    public static List<Sighting> All => _all ??= DataFile.List(Dir, "sightings", Errors).Select(e => Sighting.From(e.file, e.entry)).ToList();

    static List<Sighting> _targets;
    /// <summary>What each kind of target looks like when nothing special has been written for it. The id is the kind.</summary>
    public static List<Sighting> Targets => _targets ??= DataFile.List(Dir, "targets", Errors).Select(e => Sighting.From(e.file, e.entry)).ToList();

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
    /// <summary>The guns have a line of their own to the mast: with a target out there it never costs battery.</summary>
    bool OnGunPower => _sim.Sights.Now != null;
    public string Refusal => Charge < RaiseCharge && !OnGunPower ? "PERISCOPE BATTERY FLAT. It recharges overnight, slower in Silent Running." : "";
    public static bool Seen(TankSim s, string id) => s.Story.Has("saw_" + id);

    /// <summary>New day: recharge, and scatter a few shapes nobody has identified yet around the horizon.</summary>
    public void NewDay()
    {
        Lower();
        if (_sim.Day > 1) Charge = Mathf.Min(100f, Charge + (_sim.SilentRunning ? SilentRecharge : Recharge));
        NoiseToday = 0f;
        Scatter();
    }

    /// <summary>The hull has stopped somewhere new: other shapes on the horizon, and a little more in the battery.</summary>
    public void NewGround()
    {
        Lower();
        Charge = Mathf.Min(100f, Charge + HaltCharge);
        Scatter();
    }

    void Scatter()
    {
        Field.Clear();
        Fill();
        if (_sim.Alone) return;
        if (StoryData.Pick(_sim, All.Where(s => s.Contact && !Seen(_sim, s.Id) && s.Fits(_sim))) is { } contact) Field.Add(new Fix { What = contact });
        if (All.FirstOrDefault(s => s.Ghost && !Seen(_sim, s.Id)) is { } ghost) Field.Add(new Fix { What = ghost });
    }

    void Fill()
    {
        string here = Outside.Of(_sim);
        for (int i = Field.Count(f => !f.What.Contact && !f.What.Ghost); i < ShapesPerDay; i++)
        {
            var what = StoryData.Pick(_sim, All.Where(s => s.Alone == _sim.Alone && !s.Contact && !s.Ghost && s.Belongs(here) && !Seen(_sim, s.Id) && s.Fits(_sim) && Field.All(f => f.What != s)));
            if (what != null) Place(what, (float)_sim.Roll() * 360f);
        }
    }

    /// <summary>The road has led into other country: what cannot stand here is left behind, and something that can takes its place.</summary>
    public void Crossed()
    {
        string here = Outside.Of(_sim);
        if (Field.RemoveAll(f => !f.What.Contact && !f.What.Ghost && !f.What.Belongs(here)) > 0) Fill();
    }

    /// <summary>How far off a shape stands follows from its bearing, so radar and scope never have to be told twice.</summary>
    public static float RangeAt(float bearing) => 28f + bearing * 7.3f % 62f;
    void Place(Sighting what, float at) { at = Free(at, what.Far); Field.Add(new Fix { What = what, Bearing = at, Range = RangeAt(at) }); }

    /// <summary>Keep shapes far enough apart that only one can be in the reticle, and a whole town out on the horizon.</summary>
    float Free(float at, bool far)
    {
        for (int i = 0; i < 48 && (far && RangeAt(Mathf.Round(at)) < 78f || Field.Any(f => !f.What.Contact && !f.What.Ghost && Mathf.Abs(Off(f.Bearing, at)) < 30f) || _sim.Sights.Now is { } t && Mathf.Abs(Off(t.Bearing, at)) < 30f); i++) at = Mathf.PosMod(at + 17f, 360f);
        return Mathf.Round(at);
    }

    public static float Off(float target, float from) => Mathf.PosMod(target - from + 180f, 360f) - 180f;

    /// <summary>What the guns are after, as the glass shows it: a written sighting for a contact nobody has looked at yet, else the plain silhouette of its kind.</summary>
    Fix TargetFix()
    {
        if (_sim.Sights.Now is not { } t) return null;
        var what = _sim.Threat is { Active: true, Scene: "" } && Threat.Kinds.Contains(t.Kind) ? Field.FirstOrDefault(f => f.What.Contact)?.What : null;
        what ??= Targets.FirstOrDefault(s => s.Id == t.Kind) ?? Targets.FirstOrDefault();
        return what == null ? null : new Fix { What = what, Bearing = t.Bearing, Range = t.Range, Target = true };
    }

    /// <summary>Everything that can be seen right now. The ghost only while it is on the radar.</summary>
    public IEnumerable<Fix> Visible()
    {
        foreach (var f in Field)
        {
            if (f.What.Contact) continue;
            else if (f.What.Ghost) { if (_sim.Story.GhostDay == _sim.Day) yield return new Fix { What = f.What, Bearing = _sim.Story.GhostBearing, Range = 45f }; }
            else yield return f;
        }
        if (TargetFix() is { } target) yield return target;
    }

    public Fix InReticle => !Raised ? null : Visible().Where(f => Mathf.Abs(Off(f.Bearing, Bearing)) <= OnTarget).MinBy(f => Mathf.Abs(Off(f.Bearing, Bearing)));

    public bool Raise()
    {
        if (Raised) return true;
        if (Refusal != "") return false;
        if (!OnGunPower) Charge -= RaiseCharge;
        Noise(RaiseNoise);
        Focus = 0f;
        return Raised = true;
    }

    public void Lower() { Raised = false; Focus = 0f; }

    void Noise(float n) { NoiseToday += n; _sim.NoiseSpike += n; }

    void Drain(float d)
    {
        if (OnGunPower) return;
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

    /// <summary>The target stands still and sharp in the ring: the mark can be called.</summary>
    public bool MarkReady => Focus >= 1f && InReticle is { Target: true } && !_sim.Sights.Marked;
    public bool Mark() => MarkReady && _sim.Sights.Mark();

    /// <summary>Hold a shape in the reticle: it resolves faster with someone posted at the scope. Returns the new dossier page once.</summary>
    public Record Tick(float dt)
    {
        var fix = InReticle;
        if (fix == null) { Focus = Mathf.Max(0f, Focus - dt * 2f); return null; }
        if (Focus >= 1f) return null;
        Focus = Mathf.Min(1f, Focus + dt / FixSeconds * (Manned ? 1.6f : 1f));
        if (Focus < 1f || Seen(_sim, fix.What.Id) || Targets.Contains(fix.What)) return null;
        var s = fix.What;
        Drain(FixCharge); // before its effects: what it stirs up may bring the guns' own line in
        _sim.FileRecord("SCOPE", s.Id, $"PERISCOPE, BEARING {fix.Bearing:000}", s.Title, s.Text, s.Claim, s.Note);
        _sim.Story.Flags.Add("saw_" + s.Id);
        _sim.Story.Flags.Add("used_scope");
        Effects.Apply(_sim, s.Effects);
        _sim.Overnight.Add("scope");
        _sim.Say($"PERISCOPE: {_sim.Fill(s.Title)}, bearing {fix.Bearing:000}. Filed in the dossier.", false);
        Noise(FixNoise);
        return _sim.Story.Dossier.LastOrDefault(r => r.Kind == "SCOPE" && r.Id == s.Id);
    }
}
