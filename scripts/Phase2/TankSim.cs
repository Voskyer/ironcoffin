using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>Turn-based tank simulation. A day is resolved as 4 discrete watches; nothing runs on a live clock.
/// The scene supplies station staffing; interruptions are queued as GameEvents for the player to decide.</summary>
public sealed partial class TankSim
{
    public static readonly string[] WatchNames = { "0600 MORNING WATCH", "1200 AFTERNOON WATCH", "1800 DOG WATCH", "0000 NIGHT WATCH" };
    public int WatchesPerDay => WatchNames.Length;

    // Vital stats (0-100)
    public float Power = 100f, Noise = 25f, Heat = 35f, Hull = 100f, Cold;
    // Stores
    public float Rations = 9, Water = 9, Pucks = 4, Coolant = 30, Shells = 2, Medkits = 1, Batteries, Tapes, Ammo, Rifles, SpareParts;
    /// <summary>Cutting fuel: bottles for the torch that opens sealed doors.</summary>
    public float Fuel = 1;
    public bool SilentRunning { get; private set; }
    public int Day = 1, Watch;
    public float NoiseSpike;
    public readonly Threat Threat = new();

    public readonly List<CrewMember> Humans = new();
    public readonly List<CrewMember> Stewards = new();
    public Func<string, int> StaffCount = _ => 0;
    public event Action<string> Logged;
    public event Action Thud, Ping;
    public readonly List<string> Log = new();
    public readonly List<string> DayReport = new();   // everything that happened since the last morning
    public readonly Queue<GameEvent> Events = new();  // pending decisions for the resolution phase

    Random _rng;
    bool _sabotagedToday, _resolving;
    /// <summary>The watch that is being lived through: cards opened after a watch has resolved still belong to it.</summary>
    string WatchName => WatchNames[Mathf.Clamp(_resolving ? Watch : Watch - 1, 0, WatchNames.Length - 1)];

    /// <summary>Things the crew will talk about tomorrow morning (impact, spike, steward, broadcast, theft).</summary>
    public readonly HashSet<string> Overnight = new();
    /// <summary>What Overnight held at breakfast: still on everybody's mind today (MoodSense).</summary>
    public readonly HashSet<string> Recent = new();

    public TankSim(int seed = 1337) { _rng = new Random(seed); Sights = new Sights(this); }

    /// <summary>Restart the dice from a known seed. A save stores the seed, so a loaded day rolls exactly as it would have.</summary>
    public void Reseed(int seed) => _rng = new Random(seed);
    public int NextSeed() => _rng.Next();

    public bool Staffed(string id) => StaffCount(id) > 0;
    public bool RadarOnline => Staffed("radar") && !SilentRunning && !RadarJammed;
    public float ReactorStability => Mathf.Clamp(100f - Mathf.Max(0f, Heat - 30f) * 1.25f, 0f, 100f);
    public float Morale => !Living.Any() ? 0f : 100f - Living.Average(h => h.Stress);
    public string DayLabel => $"DAY {Day}";
    public double Roll() => _rng.NextDouble();

    /// <summary>Set by the smoke tests and the screenshot tool. Players get a different run every time.</summary>
    public static int? FixedSeed;

    public static TankSim FromRun(GameState st)
    {
        var s = new TankSim(FixedSeed ?? (int)(GD.Randi() & 0x7fffffff)) { Run = st };
        s.March.RunSeed = FixedSeed ?? (int)(GD.Randi() & 0x7fffffff);
        s.Story.AddFriction("okafor", "volkova", 25f);
        s.Story.AddFriction("brandt", "tanaka", 20f);
        s.Story.AddFriction("pereira", "volkova", 20f);
        s.Story.AddFriction("kessler", "okafor", 22f);
        s.Story.AddFriction("ashdown", "rook", 34f);
        foreach (var (item, n) in st.Banked) s.Stow(item, n);
        return s;
    }

    /// <summary>What a thing that was carried aboard is worth in the stores: the scramble on the ship and the Small Mercy use the same table.</summary>
    public void Stow(string item, int n = 1)
    {
        switch (item)
        {
            case "ration": Rations += n * 6; break;
            case "water": Water += n * 6; break;
            case "medstrip": Medkits += n; break;
            case "traumakit": Medkits += n * 3; break;
            case "ammo": Ammo += n * 2; break;
            case "tape": Tapes += n; break;
            case "rifle": Rifles += n; break;
            case "coolant": Coolant += n * 25; break;
            case "pucks": Pucks += n * 6; break;
            case "puckcrate": Pucks += n * 20; break;
            case "battery": Batteries += n; break;
            case "shells": Shells += n * 6; break;
            case "radarcoil": SpareParts += n; break;
            case "spares": SpareParts += n * 2; break;
            case "fuel": Fuel += n * 2; break;
        }
    }

    public void Say(string msg, bool report = true)
    {
        Log.Add(msg);
        if (Log.Count > 80) Log.RemoveAt(0);
        if (report) DayReport.Add(msg);
        Logged?.Invoke(msg);
    }

    public void SetSilentRunning(bool on)
    {
        if (SilentRunning == on) return;
        SilentRunning = on;
        Power = on ? 15f : Heat > 90f ? 60f : 100f;
        Noise = on ? 5f : Mathf.Max(Noise, 25f);
        Say(on ? "SILENT RUNNING: power, lights and engines cut. Radar dark. It's getting cold."
               : "Power restored. Engines turning. Radar warming up.", false);
    }

    public void ToggleSilentRunning() => SetSilentRunning(!SilentRunning);

    /// <summary>Resolve one watch of the current day. May queue events; the caller pauses on them.</summary>
    public void ResolveWatch()
    {
        float heatBefore = Heat;
        _resolving = true;
        ResolveReactor();
        ResolvePowerNoise();
        ResolveStations();
        ResolveArmoury();
        DoorQuests.Watch(this);
        Lift.Watch();
        Lab.Watch();
        Vetting.Watch();
        ResolveCrew();
        ResolveMarch();
        ResolveStewards();
        ResolveMinds();
        ResolveThreat();
        if (Watch == WatchesPerDay - 1) MindsLog();
        if (heatBefore < 85f && Heat >= 85f) { Events.Enqueue(ReactorSpikeEvent()); Overnight.Add("spike"); }
        Watch++;
        _resolving = false;
    }

    void ResolveReactor()
    {
        float d = Staffed("reactor") || StandingDown ? -12f : ((SilentRunning ? 5f : 12f) + ManualDrift) * (RoundsIn(Zone.Engineering) ? 0.5f : 1f); // rounds halve the drift
        if (Staffed("coolant") && Coolant > 0f) { d -= 12f; Coolant = Mathf.Max(0f, Coolant - 5f); }
        Heat = Mathf.Clamp(Heat + d, 20f, 120f);
        if (Heat >= 100f)
        {
            Hull = Mathf.Max(0f, Hull - 10f);
            Say($"CONTAINMENT BREACH during the {WatchNames[Watch]}. Hull cooking: {Hull:0}%.");
        }
    }

    void ResolvePowerNoise()
    {
        Power = SilentRunning ? 15f : Heat > 90f ? 60f : 100f;
        float target = SilentRunning ? 5f
            : 25f + WalkNoise + (Staffed("replicator") ? 8f : 0f) + (Staffed("entertainment") ? 10f : 0f) + (Heat > 85f ? 10f : 0f);
        Noise = Mathf.Clamp(target + NoiseSpike, 0f, 100f);
        NoiseSpike = Mathf.Max(0f, NoiseSpike * 0.4f - 5f);
        Cold = Mathf.Clamp(Cold + (SilentRunning ? 25f : -40f), 0f, 100f);
    }

    void ResolveStations()
    {
        if (Staffed("replicator") && !SilentRunning && Pucks >= 1f)
        {
            float fed = Mathf.Floor(Supply.Hopper(this)); // the second hopper, when there are enough of them to need it
            Pucks -= fed;
            Rations += 2f * fed;
            Water += fed; // the condenser runs off the same heat
        }
        if (Staffed("hullhatch") && Hull < 100f) Hull = Mathf.Min(100f, Hull + 5f);
    }
}
