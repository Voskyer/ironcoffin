using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>What is being cut up, or what came of it. In = what went on the scale. Pucks = food out of it. Missing = kilograms nobody can account for:
/// written down only when somebody checks Rook's figures.</summary>
public sealed class Batch
{
    public string Species = "";
    public float In, Pucks, Waste, Missing, Taint;
    public bool Fast, ByRook, Tested;
    public int Worked;
    public Species Kind => LabData.Of(Species);
    public int Watches => Fast ? Lab.FastWatches : Lab.SlowWatches;

    public Dict Capture() => new()
    {
        ["species"] = Species, ["in"] = In, ["pucks"] = Pucks, ["waste"] = Waste, ["missing"] = Missing, ["taint"] = Taint, ["fast"] = Fast, ["rook"] = ByRook, ["tested"] = Tested, ["worked"] = Worked,
    };
    public static Batch From(Dict d) => d.Count == 0 || LabData.Of(Sv.S(d, "species")) == null ? null : new Batch
    {
        Species = Sv.S(d, "species"), In = Sv.F(d, "in"), Pucks = Sv.F(d, "pucks"), Waste = Sv.F(d, "waste"), Missing = Sv.F(d, "missing"), Taint = Sv.F(d, "taint"),
        Fast = Sv.B(d, "fast"), ByRook = Sv.B(d, "rook"), Tested = Sv.B(d, "tested"), Worked = Sv.I(d, "worked"),
    };
}

/// <summary>The science bench on Deck 2 (v0.31): what grows outside is weighed, cut up and turned into pucks. Slowly it is safe and there is less of it;
/// fast there is more, and more of what it was. A finished batch is on HOLD until the Commander releases, tests or burns it, but Rook can sign for it at
/// night when nobody reads his scales. Everything is worked out from what went in: the four figures on the sheet always add up, once they are all shown.</summary>
public sealed class Lab
{
    public const string Bench = "lab";
    public const int SlowWatches = 3, FastWatches = 1, ScrapeEvery = 2, Shelf = 4;
    /// <summary>Kilograms to a puck.</summary>
    public const float PuckMass = 0.5f;
    const float SlowTaint = 0.35f, SlowShare = 0.75f, HiddenShare = 0.12f, SignsAlone = 0.4f;

    readonly TankSim _s;
    public Lab(TankSim s) => _s = s;

    /// <summary>Samples in the freezer: which, and how many kilograms.</summary>
    public readonly List<(string id, float kg)> Freezer = new();
    public Batch OnBench, OnHold;
    public int ScrapedDay { get; private set; } = -9;
    /// <summary>Pucks made here since the hull was boarded.</summary>
    public float Made { get; private set; }

    CrewMember Alive(string id) => _s.Living.FirstOrDefault(c => c.Id == id);
    public bool RookAboard => Alive("rook") != null && !_s.Story.Has("rook_confined");
    /// <summary>Somebody reads the scales after Rook: what is missing is on the sheet, and nothing leaves the shelf without a signature.</summary>
    public bool Watched => _s.Story.Has("lab_watched") && Alive("ashdown") != null || !RookAboard;
    public bool Open => !_s.AtStations && !_s.StandingDown;
    public bool Fits => Freezer.Count < Shelf;

    /// <summary>How badly the bench needs somebody: only while something lies on it, and never before the food in the galley.</summary>
    public float Need => !Open || _s.SilentRunning || _s.Threat.Active || OnBench == null ? 0f : 46f;

    // ---------- samples ----------
    public void Store(string id, float kg = 0f)
    {
        if (LabData.Of(id) is not { } kind) return;
        if (!Fits) { _s.Say("The specimen freezer is full. The new sample went over the side."); return; }
        Freezer.Add((id, kg > 0f ? kg : kind.Mass));
        _s.Story.Flags.Add("lab_sample");
    }

    /// <summary>What grows on the hull itself can be had from inside, through the drain traps: it needs no lift and nobody goes out.</summary>
    public string NoScrape => !Open ? LabData.Line("shut") : _s.Day - ScrapedDay < ScrapeEvery ? LabData.Line("scraped") : !Fits ? LabData.Line("full") : "";
    public bool Scrape()
    {
        if (NoScrape != "") return false;
        ScrapedDay = _s.Day;
        Store("plate_moss");
        _s.Say(LabData.Line("scrape_done"));
        return true;
    }

    // ---------- the bench ----------
    public string NoStart => !Open ? LabData.Line("shut") : OnBench != null ? LabData.Line("busy") : OnHold != null ? LabData.Line("held") : Freezer.Count == 0 ? LabData.Line("empty") : "";
    public bool Start(int n, bool fast)
    {
        if (NoStart != "" || n < 0 || n >= Freezer.Count) return false;
        var (id, kg) = Freezer[n];
        Freezer.RemoveAt(n);
        OnBench = new Batch { Species = id, In = kg, Fast = fast };
        _s.Say(LabData.Line(fast ? "start_fast" : "start_slow").Replace("%NAME%", LabData.Of(id).Name));
        return true;
    }

    /// <summary>One watch goes by with somebody at the bench, or nobody.</summary>
    public void Watch()
    {
        if (OnBench == null || _s.SilentRunning || !_s.Staffed(Bench)) return;
        OnBench.ByRook |= Alive("rook")?.AssignedStation == Bench;
        if (++OnBench.Worked < OnBench.Watches) return;
        Weigh(OnBench);
        (OnHold, OnBench) = (OnBench, null);
        _s.Say(LabData.Line("done").Replace("%NAME%", OnHold.Kind.Name).Replace("%N%", $"{OnHold.Pucks:0}"));
    }

    /// <summary>In = pucks + waste + missing, to the gram. The slow way boils most of the taint off and some of the food with it.</summary>
    void Weigh(Batch b)
    {
        var k = b.Kind;
        b.Missing = b.ByRook && !Watched && !Turned ? Snap(b.In * HiddenShare) : 0f;
        b.Pucks = Mathf.Floor((b.In - b.Missing) * k.Yield * (b.Fast ? 1f : SlowShare));
        b.Waste = b.In - b.Missing - b.Pucks * PuckMass;
        b.Taint = k.Taint * (b.Fast ? 1f : SlowTaint);
    }
    static float Snap(float kg) => Mathf.Round(kg * 10f) / 10f;

    /// <summary>What the sheet admits to: with nobody checking, the missing kilograms are written down as waste.</summary>
    public (float input, float output, float waste, float missing) Balance(Batch b) =>
        Watched || b.Tested ? (b.In, b.Pucks * PuckMass, b.Waste, b.Missing) : (b.In, b.Pucks * PuckMass, b.Waste + b.Missing, 0f);

    /// <summary>What the bench says about it. Rook's own finding is always that it is clean.</summary>
    public string Finding(Batch b) => b.Tested ? (b.Taint >= 20f ? b.Kind.Bad : b.Kind.Clean) : LabData.Line(b.ByRook && !Watched && !Turned ? "rook_says" : "untested");

    // ---------- on hold ----------
    public void Release(string line = "released")
    {
        if (OnHold is not { } b) return;
        _s.Galley.Take(b.Pucks, b.Taint);
        Made += b.Pucks;
        if (b.Fast) foreach (var c in _s.Living.Where(c => c.Belief == "Every life counts")) TankSim.Mood(c, trust: -1f);
        _s.Say(LabData.Line(line).Replace("%NAME%", b.Kind.Name).Replace("%N%", $"{b.Pucks:0}"));
        OnHold = null;
    }

    /// <summary>A third of a puck in ten goes under the glass, and it is known what it is. Ashdown's scale or Tanaka's: one of them has to be alive.</summary>
    public string NoTest => OnHold == null ? " " : OnHold.Tested ? LabData.Line("tested") : Alive("ashdown") == null && Alive("tanaka") == null ? LabData.Line("no_tester") : "";
    public bool Test()
    {
        if (NoTest != "") return false;
        OnHold.Tested = true;
        float used = Mathf.Min(1f, OnHold.Pucks);
        OnHold.Pucks -= used;
        OnHold.Waste += used * PuckMass;
        if (OnHold.Missing > 0f) { _s.Story.Flags.Add("lab_missing"); if (Alive("ashdown") != null && Alive("rook") != null) _s.Story.AddFriction("ashdown", "rook", 6f); }
        return true;
    }

    public void Burn()
    {
        if (OnHold is not { } b) return;
        if (Alive("rook") is { } rook) TankSim.Mood(rook, trust: -4f, resentment: 5f);
        _s.Say(LabData.Line("burned").Replace("%NAME%", b.Kind.Name));
        OnHold = null;
    }

    /// <summary>What the science section eats: it grows its own supper on trays under the bench and drinks what drips off the freezer, a plate and a cup each,
    /// so that the first ten days are no hungrier for having them aboard (lock 45). A Rook who is locked out of the bench eats out of the stores.</summary>
    public int OwnPlates => (Alive("ashdown") != null ? 1 : 0) + (RookAboard ? 1 : 0);

    public void Trays() { _s.Rations += OwnPlates + Crop; _s.Water += OwnPlates; }

    /// <summary>The loaf from the SECOND SPRING (v0.32): what the trays give in a night, for everybody who eats aboard, however many that is.
    /// It is a good half of what they need; the rest still has to be found. Nobody cuts it while the shelves are full (v0.35): it keeps better growing.</summary>
    public const float CropShare = 0.55f;
    public float Crop => _s.Story.Has("rig_spawn") ? Mathf.Min(Supply.Room(_s), Mathf.Round(CropShare * (_s.Living.Count() + _s.GuestPlates) * 2f) / 2f) : 0f;
    /// <summary>Rook has read out every gram he kept back: he holds nothing back and signs for nothing alone.</summary>
    bool Turned => _s.Story.Has("rook_turned");

    /// <summary>Lights out: the section's own trays; and a held batch that nobody is watching may be in the hopper by the morning.</summary>
    public void Night()
    {
        Trays();
        if (OnHold == null || Watched || Turned || _s.Roll() >= SignsAlone) return;
        _s.Story.Flags.Add("lab_signed_alone");
        Release("signed_alone");
    }

    public Dict Capture() => new()
    {
        ["freezer"] = new Godot.Collections.Array(Freezer.Select(f => (Variant)new Dict { ["id"] = f.id, ["kg"] = f.kg })), ["bench"] = OnBench?.Capture() ?? new Dict(), ["hold"] = OnHold?.Capture() ?? new Dict(),
        ["scraped"] = ScrapedDay, ["made"] = Made, ["galley"] = _s.Galley.Capture(), ["vetting"] = _s.Vetting.Capture(),
    };

    /// <summary>A save from before v0.31 has none of this: an empty freezer, clean pucks and nobody at the door.</summary>
    public void Restore(Dict d)
    {
        Freezer.Clear();
        foreach (var f in DataFile.Objects(d, "freezer")) if (LabData.Of(Sv.S(f, "id")) != null) Freezer.Add((Sv.S(f, "id"), Sv.F(f, "kg")));
        OnBench = Batch.From(Sv.D(d, "bench")); OnHold = Batch.From(Sv.D(d, "hold"));
        ScrapedDay = Sv.I(d, "scraped", -9); Made = Sv.F(d, "made");
        _s.Galley.Restore(Sv.D(d, "galley")); _s.Vetting.Restore(Sv.D(d, "vetting"));
    }
}

public sealed partial class TankSim
{
    Lab _lab;
    Galley _galley;
    Vetting _vetting;
    public Lab Lab => _lab ??= new Lab(this);
    public Galley Galley => _galley ??= new Galley(this);
    public Vetting Vetting => _vetting ??= new Vetting(this);
}
