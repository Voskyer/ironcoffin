using System;
using Godot;

namespace IronCoffin.Audio;

/// <summary>COLOSSUS-IV putting a foot down, built in layers: a pitch that falls into the sub-bass, a little saturation (so the weight can
/// also be heard on speakers that stop at 80 Hz), dull ground noise, a gear groan as the leg takes the load, and the ring of the steel room
/// one stands in. Every layer is low-passed: there is no click, hiss or ringing metal in it. Also the machinery that runs while she walks.</summary>
public static class Footfall
{
    const int Rate = Synth.Rate;
    /// <summary>One foot as one deck hears it. Hertz and seconds; `Soft` = attack time, `Cut` = where the steel between swallows the rest,
    /// `Knock` = the blunt blow on top of the weight, `Room` = how long the deck rings on, `Wet` = how much of what arrives is only echo.</summary>
    public readonly record struct Voice(string Name, float Length, float From, float To, float Fall, float Decay, float Soft, float Cut, float Knock, float Ground, float Groan, float Room, float Wet, float Peak);

    /// <summary>Deck 1 is far above the feet: soft, slow and mostly echo. Deck 2 is nearer. Deck 3 hangs on the hips.</summary>
    public static readonly Voice[] Decks =
    {
        new("step_far", 1.7f, 64f, 40f, 9f, 4.6f, 0.045f, 120f, 0.10f, 0.10f, 0.05f, 0.55f, 0.60f, 0.42f),
        new("step_mid", 2.0f, 82f, 40f, 11f, 4.0f, 0.018f, 210f, 0.45f, 0.18f, 0.10f, 0.85f, 0.42f, 0.44f),
        new("step_deep", 2.5f, 104f, 44f, 13f, 3.2f, 0.008f, 300f, 0.80f, 0.26f, 0.16f, 1.30f, 0.34f, 0.46f),
    };
    /// <summary>The push in the chest: almost a pure tone. Its level follows the HULL RUMBLE / SHAKE slider (DeckMix.Sub).</summary>
    public static readonly Voice Sub = new("step_sub", 1.3f, 84f, 44f, 10f, 3.4f, 0.012f, 90f, 0f, 0f, 0f, 0f, 0f, 0.54f);

    public static float[] Step(Voice v)
    {
        var rng = new Random(v.Name.Length * 31 + (int)v.Cut);
        int n = (int)(v.Length * Rate);
        var dry = new float[n];
        float phase = 0f, gear = 0f, blow = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            phase += (v.To + (v.From - v.To) * Mathf.Exp(-v.Fall * t)) / Rate;
            blow += (95f + 110f * Mathf.Exp(-22f * t)) / Rate;
            gear += (47f - 9f * t) / Rate;
            float hit = Mathf.Min(1f, t / v.Soft) * Mathf.Exp(-v.Decay * t);
            float body = MathF.Tanh(2.6f * Mathf.Sin(Mathf.Tau * phase) * hit);
            float knock = Mathf.Sin(Mathf.Tau * blow) * Mathf.Min(1f, t / v.Soft) * Mathf.Exp(-13f * t) * v.Knock;
            float ground = (float)(rng.NextDouble() * 2 - 1) * Mathf.Min(1f, t / v.Soft) * Mathf.Exp(-6f * t) * v.Ground * 4f;
            // the leg takes the load a moment after the foot is down
            float load = Mathf.Clamp((t - 0.22f) / 0.9f, 0f, 1f);
            float groan = (2f * (gear - Mathf.Floor(gear + 0.5f))) * Mathf.Sin(Mathf.Pi * load) * (0.8f + 0.2f * Mathf.Sin(Mathf.Tau * 6.5f * t)) * v.Groan;
            dry[i] = body + knock + ground + groan;
        }
        LowPass(dry, v.Cut); LowPass(dry, v.Cut * 1.6f);
        if (v.Room > 0f) dry = Ring(dry, v.Room, v.Wet, v.Cut);
        return Finish(dry, v.Peak);
    }

    /// <summary>A small steel room: four echoes of different lengths feeding themselves, duller each time round, smeared by two all-passes.</summary>
    static float[] Ring(float[] dry, float seconds, float wet, float cut)
    {
        var sum = new float[dry.Length];
        foreach (float ms in new[] { 41.3f, 53.9f, 67.1f, 79.7f })
        {
            int d = (int)(ms * 0.001f * Rate);
            float back = Mathf.Pow(0.001f, ms * 0.001f / seconds), dull = 1f - Mathf.Exp(-Mathf.Tau * cut * 1.5f / Rate), y = 0f;
            var line = new float[dry.Length];
            for (int i = 0; i < dry.Length; i++)
            {
                y += dull * ((i >= d ? line[i - d] : 0f) - y);
                line[i] = dry[i] + y * back;
                sum[i] += (line[i] - dry[i]) * 0.5f;
            }
        }
        foreach (float ms in new[] { 11.7f, 5.3f })
        {
            int d = (int)(ms * 0.001f * Rate);
            var past = new float[sum.Length];
            for (int i = 0; i < sum.Length; i++)
            {
                float old = i >= d ? past[i - d] : 0f;
                past[i] = sum[i] + 0.5f * old;
                sum[i] = old - 0.5f * past[i];
            }
        }
        for (int i = 0; i < sum.Length; i++) sum[i] = dry[i] * (1f - wet) + sum[i] * wet;
        return sum;
    }

    static void LowPass(float[] data, float hz)
    {
        float a = 1f - Mathf.Exp(-Mathf.Tau * hz / Rate), y = 0f, z = 0f;
        for (int i = 0; i < data.Length; i++) { y += a * (data[i] - y); z += a * (y - z); data[i] = z; }
    }

    /// <summary>Take out what no speaker can play, bring it to its level without ever clipping, and let the end run out to nothing.</summary>
    static float[] Finish(float[] data, float peak)
    {
        float a = 1f - Mathf.Exp(-Mathf.Tau * 18f / Rate), slow = 0f, top = 0f;
        int tail = Rate / 5;
        for (int i = 0; i < data.Length; i++)
        {
            slow += a * (data[i] - slow);
            data[i] = (data[i] - slow) * Mathf.Min(1f, (data.Length - 1 - i) / (float)tail);
            top = Mathf.Max(top, Mathf.Abs(data[i]));
        }
        for (int i = 0; i < data.Length; i++) data[i] *= peak / Mathf.Max(top, 0.0001f);
        return data;
    }

    // ---------- the machinery that runs only while she walks ----------
    /// <summary>All of it well under the feet. Legs, gears and hip pistons (seamless loops), the hydraulics after every few steps, and the mugs on Deck 2.</summary>
    public static void Machinery(Action<string, float, Func<float, float>, float> one, Action<string, float, Func<float, float>, float> loop, Func<float> noise)
    {
        static float Sin(float t, float hz) => Mathf.Sin(Mathf.Tau * hz * t);
        static float Saw(float t, float hz) => 2f * (t * hz - Mathf.Floor(t * hz + 0.5f));
        loop("march", 4f, t => (Saw(t, 27) * 0.2f + Sin(t, 54) * 0.26f + noise() * 0.2f) * (0.75f + 0.25f * Sin(t, 0.5f)), 150f);
        loop("pistons", 1.9f, t => (noise() * 0.2f + Saw(t, 40) * 0.2f) * (0.35f + 0.65f * Mathf.Pow(Mathf.Abs(Sin(t, 1f / 1.9f)), 3f)) + Sin(t, 40) * 0.12f, 210f);
        one("hydraulic", 2.1f, t => (Saw(t, 46f + 9f * Mathf.Sin(t * 1.7f)) * 0.5f + Sin(t, 31f) * 0.3f + noise() * 0.22f) * 0.8f * Mathf.Sin(Mathf.Pi * Mathf.Clamp(t / 2.1f, 0f, 1f)), 230f);
        one("rattle", 0.8f, t => (Sin(t, 1240) + Sin(t, 1710) * 0.6f + Sin(t, 930) * 0.6f) * 0.2f * Mathf.Pow(Mathf.Abs(Sin(t, 9.5f)), 10f) * Mathf.Min(1f, t * 40f) * Mathf.Exp(-4.5f * t), 1500f);
    }
}
