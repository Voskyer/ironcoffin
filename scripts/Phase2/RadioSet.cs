using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>A transmission the crew has locked onto. Kept in the dossier for the rest of the run.</summary>
public sealed class Intercept
{
    public Transmission Tx;
    public int Day;
    public float Freq;
}

/// <summary>The Deck 1 radio. During planning the Commander sweeps 88.0-148.0 MHz; holding a strong enough carrier for a
/// moment locks it and files the transmission in the dossier. The set is a high-power receiver: sweeping and locking add a
/// little noise and reactor heat, and it is dead during Silent Running.</summary>
public sealed partial class RadioSet
{
    public const float Min = 88f, Max = 148f, LockThreshold = 0.7f, LockSeconds = 1.1f;
    public const float NoiseCap = 15f, SweepNoise = 0.5f, SweepHeat = 0.2f, LockNoise = 3f, LockHeat = 1f, MannedGain = 1.25f;

    public float Frequency { get; private set; } = 100f;
    public readonly List<Intercept> Log = new();
    public float LockProgress { get; private set; }
    /// <summary>Emission cost run up today (shown on the console).</summary>
    public float NoiseToday, HeatToday;
    public float Swept; // MHz covered since the last emission tick

    readonly TankSim _sim;
    readonly IReadOnlyList<Transmission> _all;

    public RadioSet(TankSim sim, IReadOnlyList<Transmission> all = null)
    {
        _sim = sim; _all = all ?? RadioData.All;
    }

    public bool Powered => !_sim.SilentRunning;
    public bool Manned => _sim.Staffed("radio");
    public string Refusal => Powered ? "" : "SILENT RUNNING: the set is dark. Restore power to tune.";

    public IEnumerable<Transmission> OnAir => _all.Where(t => t.Alone == _sim.Alone && t.Fits(_sim) && (t.Cast == "" || _sim.Lost.Any(c => c.Id == t.Cast)));

    public float StrengthOf(Transmission t, float mhz)
    {
        float off = Mathf.Abs(mhz - t.Freq) / t.Width;
        return off >= 1f ? 0f : Mathf.Clamp(t.Strength * (Manned ? MannedGain : 1f), 0f, 1f) * (1f - off * off);
    }

    /// <summary>The strongest thing audible at the dial position, if any.</summary>
    public (Transmission tx, float strength) Best()
    {
        Transmission best = null;
        float s = 0f;
        if (!Powered) return (null, 0f);
        foreach (var t in OnAir)
        {
            float v = StrengthOf(t, Frequency);
            if (v > s) { s = v; best = t; }
        }
        return (best, s);
    }

    public float Signal => Best().strength;
    public Transmission Locked => LockProgress >= 1f ? Best().tx : null;
    public bool Heard(string id) => Log.Any(i => i.Tx.Id == id);

    /// <summary>Turn the dial. Refused without power. Every 10 MHz swept costs a little noise and heat.</summary>
    public bool Tune(float mhz)
    {
        if (!Powered) return false;
        mhz = Mathf.Snapped(Mathf.Clamp(mhz, Min, Max), 0.05f);
        float moved = Mathf.Abs(mhz - Frequency);
        if (moved < 0.001f) return true;
        Frequency = mhz;
        LockProgress = 0f;
        Swept += moved;
        while (Swept >= 10f) { Swept -= 10f; Emit(SweepNoise, SweepHeat); }
        return true;
    }

    public void SetFrequency(float mhz) { Frequency = Mathf.Clamp(mhz, Min, Max); LockProgress = 0f; }

    void Emit(float noise, float heat)
    {
        if (NoiseToday >= NoiseCap) return;
        NoiseToday += noise; HeatToday += heat;
        _sim.NoiseSpike += noise;
        _sim.Heat = Mathf.Min(120f, _sim.Heat + heat);
    }

    /// <summary>Hold on a carrier: the lock builds while the signal stays above the threshold. Returns the new intercept
    /// on the frame a transmission is logged for the first time.</summary>
    public Intercept Tick(float dt)
    {
        var (tx, s) = Best();
        if (tx == null || s < LockThreshold) { LockProgress = Mathf.Max(0f, LockProgress - dt * 2f); return null; }
        if (LockProgress >= 1f) return null;
        LockProgress = Mathf.Min(1f, LockProgress + dt / LockSeconds);
        if (LockProgress < 1f || Heard(tx.Id)) return null;
        var hit = new Intercept { Tx = tx, Day = _sim.Day, Freq = tx.Freq };
        Log.Add(hit);
        Emit(LockNoise, LockHeat);
        foreach (var h in _sim.Living) TankSim.Mood(h, stress: tx.Stress);
        _sim.Compliance = Mathf.Clamp(_sim.Compliance + tx.Compliance, 0f, 100f);
        _sim.Story.File(new Record
        {
            Kind = "RADIO", Id = tx.Id, Day = _sim.Day, Source = $"{Fill(tx, tx.Source)}, {tx.Freq:0.0} MHz", Title = Fill(tx, tx.Title),
            Text = $"\"{Fill(tx, tx.Text)}\"", Claim = Fill(tx, tx.Claim), Note = Fill(tx, tx.Clue),
        });
        _sim.Story.Flags.Add("heard_" + tx.Id.Split('@')[0]);
        Effects.Apply(_sim, tx.Effects);
        _sim.Overnight.Add("radio");
        _sim.Say($"RADIO: {Fill(tx, tx.Source)} intercepted on {tx.Freq:0.0} MHz. Filed in the dossier.", false);
        return hit;
    }

    public void NewDay() { NoiseToday = HeatToday = 0f; Swept = 0f; LockProgress = 0f; }

    /// <summary>Names filled in; a suit radio always speaks as the crewmate who is wearing it.</summary>
    public string Fill(Transmission t, string text)
    {
        if (t.Cast == "" || !text.Contains('{')) return _sim.Fill(text);
        string keep = _sim.Story.LostId;
        _sim.Story.LostId = t.Cast;
        string said = _sim.Fill(text, null, CrewVoices.Abandoned(t.Cast, _sim.Day, t.DayFrom));
        _sim.Story.LostId = keep;
        return said;
    }

    /// <summary>What comes out of the speaker: the more static, the more of the text is eaten.</summary>
    public static string Garble(string text, float clarity, int seed)
    {
        if (clarity >= 0.999f) return text;
        var chars = text.ToCharArray();
        const string fuzz = ".:-#*~";
        for (int i = 0; i < chars.Length; i++)
        {
            if (chars[i] == ' ') continue;
            uint h = (uint)(i * 2654435761u) ^ (uint)(seed * 40503);
            h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
            if ((h % 1000) / 1000f > clarity) chars[i] = fuzz[(int)(h % fuzz.Length)];
        }
        return new string(chars);
    }
}
