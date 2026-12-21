using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>Resource / shift simulation for the tank. Pure logic: the scene supplies station staffing.</summary>
public sealed partial class TankSim
{
    public const float ShiftLength = 90f;
    public static readonly string[] ShiftNames = { "ALPHA", "BETA", "GAMMA" };

    // Vital stats (0-100 unless noted)
    public float Power = 100f, Noise = 25f, Heat = 35f, Hull = 100f, Compliance = 60f, Cold;
    // Stores (counts)
    public float Rations = 6, Water = 6, Pucks = 4, Coolant = 30, Shells = 2, Medkits = 1, Batteries, Tapes, Ammo, Rifles, SpareParts;
    public bool SilentRunning { get; private set; }
    public int Day = 1, Shift;
    public float ShiftClock, NoiseSpike;
    public readonly Threat Threat = new();

    public readonly List<CrewMember> Humans = new();
    public readonly List<CrewMember> Stewards = new();
    public Func<string, int> StaffCount = _ => 0;
    public event Action<string> Logged;
    public event Action Thud, Ping;
    public readonly List<string> Log = new();

    readonly Random _rng = new(1337);
    float _replicatorProgress, _pingTimer, _sabotageTimer = 20f;

    public bool Staffed(string id) => StaffCount(id) > 0;
    public bool RadarOnline => Staffed("radar") && !SilentRunning;
    public bool CanFire => Staffed("scope") && !SilentRunning && Shells > 0;
    public float ReactorStability => Mathf.Clamp(100f - Mathf.Max(0f, Heat - 30f) * 1.25f, 0f, 100f);
    public float Morale => Humans.Count == 0 ? 0f : 100f - Humans.Average(h => h.Stress);
    public string StewardState => Compliance >= 40f ? "DOCILE" : Compliance >= 20f ? "WATCHFUL" : "ROGUE";
    public bool StewardsObeyCommander => StewardState != "ROGUE";
    public string ShiftLabel => $"DAY {Day} - SHIFT {ShiftNames[Shift]}";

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

    public void Say(string msg)
    {
        Log.Add(msg);
        if (Log.Count > 60) Log.RemoveAt(0);
        Logged?.Invoke(msg);
    }

    public void SetSilentRunning(bool on)
    {
        if (SilentRunning == on) return;
        SilentRunning = on;
        Say(on ? "SILENT RUNNING: power, lights and engines cut. Radar dark. It's getting cold."
               : "Power restored. Engines turning. Radar warming up.");
    }

    public void ToggleSilentRunning() => SetSilentRunning(!SilentRunning);

    public void Tick(float dt)
    {
        TickReactor(dt);
        TickPowerNoise(dt);
        TickStations(dt);
        TickCrew(dt);
        TickStewards(dt);
        TickThreat(dt);
        TickShift(dt);
    }

    void TickReactor(float dt)
    {
        float rate = Staffed("reactor") ? -0.5f : SilentRunning ? 0.2f : 0.5f;
        if (Staffed("coolant") && Coolant > 0f)
        {
            rate -= 0.5f;
            Coolant = Mathf.Max(0f, Coolant - 0.25f * dt);
        }
        float before = Heat;
        Heat = Mathf.Clamp(Heat + rate * dt, 20f, 120f);
        if (before < 85f && Heat >= 85f) Say("WARNING: CONTAINMENT CORE OVERHEATING. Radiation leaking on Deck 3.");
        if (Heat >= 100f)
        {
            Hull = Mathf.Max(0f, Hull - 0.6f * dt);
            if (before < 100f) Say("CONTAINMENT BREACH. The hull is cooking from the inside.");
        }
    }

    void TickPowerNoise(float dt)
    {
        float powerTarget = SilentRunning ? 15f : Heat > 90f ? 60f : 100f;
        Power = Mathf.MoveToward(Power, powerTarget, 30f * dt);
        float noiseTarget = SilentRunning ? 5f
            : 25f + (Staffed("replicator") ? 8f : 0f) + (Staffed("entertainment") ? 10f : 0f) + (Heat > 85f ? 10f : 0f);
        NoiseSpike = Mathf.Max(0f, NoiseSpike - 6f * dt);
        Noise = Mathf.MoveToward(Noise, Mathf.Min(100f, noiseTarget + NoiseSpike), 25f * dt);
        Cold = Mathf.Clamp(Cold + (SilentRunning ? 1.2f : -2f) * dt, 0f, 100f);
    }

    void TickStations(float dt)
    {
        if (Staffed("replicator") && !SilentRunning && Pucks > 0)
        {
            _replicatorProgress += dt;
            if (_replicatorProgress >= 6f)
            {
                _replicatorProgress = 0f;
                Pucks -= 1;
                Rations += 2;
            }
        }
        if (Staffed("hullhatch") && Hull < 100f) Hull = Mathf.Min(100f, Hull + 0.25f * dt);
    }

    void TickCrew(float dt)
    {
        foreach (var h in Humans)
        {
            float ds = 0.05f;
            if (SilentRunning) ds += 0.25f;
            if (Cold > 50f) ds += 0.2f;
            if (Heat > 85f && h.Deck == 2) { ds += 0.4f; h.Health -= 0.8f * dt; }
            if (h.OnStation && h.AssignedStation == "bunks") { ds -= 1f; h.Health += 0.3f * dt; }
            if (h.OnStation && h.AssignedStation == "entertainment") ds -= Tapes > 0 ? 1.8f : 1f;
            if (h.Deck == 1 && Staffed("medbay") && h.Health < 100f && Medkits > 0)
            {
                h.Health += 1f * dt;
                Medkits = Mathf.Max(0f, Medkits - 0.02f * dt);
            }
            h.Stress = Mathf.Clamp(h.Stress + ds * dt, 0f, 100f);
            h.Health = Mathf.Clamp(h.Health, 0f, 100f);
        }
    }

    void TickStewards(float dt)
    {
        foreach (var s in Stewards)
        {
            bool docked = s.OnStation && s.AssignedStation is "bay1" or "bay2";
            if (docked && !SilentRunning) { s.Battery += 2f * dt; s.Oil += 0.5f * dt; }
            else { s.Battery -= (s.IsMoving || s.OnStation ? 0.15f : 0.06f) * dt; s.Oil -= 0.04f * dt; }
            s.Battery = Mathf.Clamp(s.Battery, 0f, 100f);
            s.Oil = Mathf.Clamp(s.Oil, 0f, 100f);
            bool wasDormant = s.Dormant;
            s.Dormant = s.Battery <= 0f;
            if (s.Dormant && !wasDormant) { s.Stop(); Say($"{s.Name} has gone DORMANT. Battery flat."); }
        }
        if (StewardState != "ROGUE") return;
        _sabotageTimer -= dt;
        if (_sabotageTimer > 0f) return;
        _sabotageTimer = 25f;
        var actor = Stewards.FirstOrDefault(s => !s.Dormant);
        if (actor == null) return;
        if (_rng.NextDouble() < 0.5) { Heat += 10f; Say($"{actor.Name} opened a coolant bleed valve. 'Compliance correction in progress.'"); }
        else { Hull -= 6f; Say($"{actor.Name} is hammering a bulkhead seal. 'Insubordination logged.'"); }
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

    void TickShift(float dt)
    {
        ShiftClock += dt;
        if (ShiftClock < ShiftLength) return;
        ShiftClock -= ShiftLength;
        int mouths = Humans.Count;
        bool hungry = Rations < mouths, thirsty = Water < mouths;
        Rations = Mathf.Max(0f, Rations - mouths);
        Water = Mathf.Max(0f, Water - mouths);
        if (hungry || thirsty)
            foreach (var h in Humans) { h.Stress += 12f; h.Health -= 8f; }
        Shift++;
        if (Shift >= ShiftNames.Length) { Shift = 0; Day++; }
        Say($"--- {ShiftLabel} --- Rations issued ({mouths}).{(hungry ? " NOT ENOUGH FOOD." : "")}{(thirsty ? " NOT ENOUGH WATER." : "")}");
    }

    public double Roll() => _rng.NextDouble();
}
