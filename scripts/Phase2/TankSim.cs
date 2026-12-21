using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

public enum RationLevel { None, Half, Full }

/// <summary>Turn-based tank simulation. A day is resolved as 4 discrete watches; nothing runs on a live clock.
/// The scene supplies station staffing; interruptions are queued as GameEvents for the player to decide.</summary>
public sealed partial class TankSim
{
    public static readonly string[] WatchNames = { "0600 MORNING WATCH", "1200 AFTERNOON WATCH", "1800 DOG WATCH", "0000 NIGHT WATCH" };
    public int WatchesPerDay => WatchNames.Length;

    // Vital stats (0-100)
    public float Power = 100f, Noise = 25f, Heat = 35f, Hull = 100f, Compliance = 60f, Cold;
    // Stores
    public float Rations = 6, Water = 6, Pucks = 4, Coolant = 30, Shells = 2, Medkits = 1, Batteries, Tapes, Ammo, Rifles, SpareParts;
    public bool SilentRunning { get; private set; }
    public RationLevel Rationing = RationLevel.Full;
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

    readonly Random _rng;
    bool _sabotagedToday;

    public TankSim(int seed = 1337) { _rng = new Random(seed); }

    public bool Staffed(string id) => StaffCount(id) > 0;
    public bool RadarOnline => Staffed("radar") && !SilentRunning;
    public bool CanFire => Staffed("scope") && !SilentRunning && Shells > 0;
    public float ReactorStability => Mathf.Clamp(100f - Mathf.Max(0f, Heat - 30f) * 1.25f, 0f, 100f);
    public float Morale => Humans.Count == 0 ? 0f : 100f - Humans.Average(h => h.Stress);
    public string StewardState => Compliance >= 40f ? "DOCILE" : Compliance >= 20f ? "WATCHFUL" : "ROGUE";
    public bool StewardsObeyCommander => StewardState != "ROGUE";
    public string DayLabel => $"DAY {Day}";
    public double Roll() => _rng.NextDouble();

    public static TankSim FromRun(GameState st)
    {
        var s = new TankSim();
        s.Rations += st.BankedCount("ration") * 4;
        s.Water += st.BankedCount("water") * 4;
        s.Medkits += st.BankedCount("medstrip") + st.BankedCount("traumakit") * 3;
        s.Ammo += st.BankedCount("ammo") * 2;
        s.Tapes += st.BankedCount("tape");
        s.Rifles += st.BankedCount("rifle");
        s.Coolant += st.BankedCount("coolant") * 25;
        s.Pucks += st.BankedCount("pucks") * 6 + st.BankedCount("puckcrate") * 20;
        s.Batteries += st.BankedCount("battery");
        s.Shells += st.BankedCount("shells") * 6;
        s.SpareParts += st.BankedCount("radarcoil");
        return s;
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
        ResolveReactor();
        ResolvePowerNoise();
        ResolveStations();
        ResolveCrew();
        ResolveStewards();
        ResolveThreat();
        if (heatBefore < 85f && Heat >= 85f) Events.Enqueue(ReactorSpikeEvent());
        Watch++;
    }

    void ResolveReactor()
    {
        float d = Staffed("reactor") ? -12f : SilentRunning ? 5f : 12f;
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
            : 25f + (Staffed("replicator") ? 8f : 0f) + (Staffed("entertainment") ? 10f : 0f) + (Heat > 85f ? 10f : 0f);
        Noise = Mathf.Clamp(target + NoiseSpike, 0f, 100f);
        NoiseSpike = Mathf.Max(0f, NoiseSpike * 0.4f - 5f);
        Cold = Mathf.Clamp(Cold + (SilentRunning ? 25f : -40f), 0f, 100f);
    }

    void ResolveStations()
    {
        if (Staffed("replicator") && !SilentRunning && Pucks >= 1f)
        {
            Pucks -= 1f;
            Rations += 2f;
        }
        if (Staffed("hullhatch") && Hull < 100f) Hull = Mathf.Min(100f, Hull + 5f);
    }

    void ResolveCrew()
    {
        foreach (var h in Humans)
        {
            float ds = 1f;
            if (SilentRunning) ds += 5f;
            if (Cold > 50f) ds += 4f;
            if (Heat > 85f && h.Deck == 2) { ds += 8f; h.Health -= 15f; }
            if (h.OnStation && h.AssignedStation == "bunks") { ds -= 15f; h.Health += 6f; }
            if (h.OnStation && h.AssignedStation == "entertainment") ds -= Tapes > 0 ? 20f : 12f;
            if (h.Deck == 1 && Staffed("medbay") && h.Health < 100f && Medkits > 0f)
            {
                h.Health += 15f;
                Medkits = Mathf.Max(0f, Medkits - 0.25f);
            }
            h.Stress = Mathf.Clamp(h.Stress + ds, 0f, 100f);
            h.Health = Mathf.Clamp(h.Health, 0f, 100f);
        }
    }

    void ResolveStewards()
    {
        foreach (var s in Stewards)
        {
            bool docked = s.OnStation && s.AssignedStation is "bay1" or "bay2";
            if (docked && !SilentRunning) { s.Battery += 35f; s.Oil += 10f; }
            else { s.Battery -= s.OnStation ? 6f : 3f; s.Oil -= 2f; }
            s.Battery = Mathf.Clamp(s.Battery, 0f, 100f);
            s.Oil = Mathf.Clamp(s.Oil, 0f, 100f);
            bool was = s.Dormant;
            s.Dormant = s.Battery <= 0f;
            if (s.Dormant && !was) { s.Stop(); s.OnStation = false; }
            if (!was && (s.Dormant || (s.Battery < 15f && s.Battery + 6f >= 15f)))
                Events.Enqueue(StewardAnomalyEvent(s));
        }
        if (StewardState == "ROGUE" && !_sabotagedToday && Roll() < 0.5)
        {
            _sabotagedToday = true;
            var actor = Stewards.FirstOrDefault(s => !s.Dormant);
            if (actor != null) Events.Enqueue(SabotageEvent(actor));
        }
    }

    public bool SwapStewardBattery(CrewMember s)
    {
        if (Batteries < 1f || !s.IsSteward) return false;
        Batteries -= 1f;
        s.Battery = 100f;
        s.Oil = Mathf.Min(100f, s.Oil + 30f);
        s.Dormant = false;
        Say($"Fresh battery slotted into {s.Name}. Its optics flicker back on.");
        return true;
    }

    /// <summary>End of the day: issue rations/water by the chosen level, then roll the calendar.</summary>
    public void CloseDay()
    {
        int mouths = Humans.Count;
        float per = Rationing switch { RationLevel.Full => 1f, RationLevel.Half => 0.5f, _ => 0f };
        float need = mouths * per;
        bool hungry = Rations < need, thirsty = Water < need;
        Rations = Mathf.Max(0f, Rations - need);
        Water = Mathf.Max(0f, Water - need);
        float stress = Rationing switch { RationLevel.Half => 6f, RationLevel.None => 12f, _ => 0f };
        float hurt = Rationing == RationLevel.None ? 10f : 0f;
        if (hungry || thirsty) { stress += 12f; hurt += 8f; }
        foreach (var h in Humans) { h.Stress = Mathf.Clamp(h.Stress + stress, 0f, 100f); h.Health = Mathf.Clamp(h.Health - hurt, 0f, 100f); }
        Say($"Rations issued: {Rationing.ToString().ToUpper()} ({need:0.#} each of food/water)." +
            $"{(hungry ? " NOT ENOUGH FOOD." : "")}{(thirsty ? " NOT ENOUGH WATER." : "")}");
        Day++;
        Watch = 0;
        _sabotagedToday = false;
    }
}
