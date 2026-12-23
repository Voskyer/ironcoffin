using System;
using System.Collections.Generic;
using Godot;

namespace IronCoffin.Audio;

/// <summary>Every sound in the game, synthesised from oscillators and noise at start-up. No audio files.</summary>
public static class Synth
{
    public const int Rate = 22050;
    public sealed record Sound(AudioStreamWav Stream, string Bus);
    static readonly Random Rng = new(7);

    public static Dictionary<string, Sound> Build()
    {
        var s = new Dictionary<string, Sound>();
        void One(string name, string bus, float seconds, Func<float, float> f, float lowPass = 0f) =>
            s[name] = new Sound(Wav(Render(seconds, f, lowPass), false), bus);
        void Loop(string name, string bus, float seconds, Func<float, float> f, float lowPass = 0f, bool noisy = false)
        {
            var data = Render(seconds + (noisy ? 0.25f : 0f), f, lowPass);
            s[name] = new Sound(Wav(noisy ? CrossFade(data, (int)(seconds * Rate)) : data, true), bus);
        }
        const string Fx = AudioBuses.Sfx, Amb = AudioBuses.Ambience, Ui = AudioBuses.Ui;

        // ---- world ----
        One("thud", Fx, 0.55f, t => (Sin(t, 48 - 30 * t) * 0.9f + Noise() * 0.25f) * Decay(t, 7f));
        One("slam", Fx, 1.1f, t => (Sin(t, 38) * 0.8f + Noise() * 0.6f * Decay(t, 14f)) * Decay(t, 3f));
        One("klaxon", Fx, 0.6f, t => Saw(t, t < 0.3f ? 440 : 330) * 0.35f * Env(t, 0.6f));
        // the radar set (Phase2/Sonar.cs decides when): a struck steel note with a low octave under it, and the same note coming back twice down the hull
        float Bell(float t, float hz) => t < 0f ? 0f : (Sin(t, hz * (1f - 0.012f * Mathf.Min(t, 1f))) * 0.62f * Decay(t, 3.3f) + Sin(t, hz * 0.5f) * 0.26f * Decay(t, 3f)
            + Sin(t, hz * 2.76f) * 0.2f * Decay(t, 9f) + Sin(t, hz * 5.4f) * 0.09f * Decay(t, 24f)) * Mathf.Min(1f, t * 260f);
        One("sonar", Fx, 2.8f, t => (Bell(t, 742f) + Bell(t - 0.34f, 735f) * 0.5f + Bell(t - 0.71f, 728f) * 0.24f) * 0.42f * Mathf.Min(1f, (2.8f - t) * 3f), 3200f);
        One("sonar_out", Fx, 2.4f, t => (Bell(t, 524f) + Noise() * 0.14f * Decay(t, 45f) + Bell(t - 0.43f, 517f) * 0.4f) * 0.44f * Mathf.Min(1f, (2.4f - t) * 3f), 2400f);
        One("pickup", Fx, 0.09f, t => Sq(t, 520 + 2400 * t) * Env(t, 0.09f) * 0.5f);
        One("bank", Fx, 0.25f, t => Sq(t, t < 0.1f ? 660 : 990) * Env(t, 0.25f) * 0.5f);
        One("bark", Fx, 0.18f, t => Saw(t, 180 + 60 * Mathf.Sin(t * 60)) * Env(t, 0.18f) * 0.5f);
        One("fire", Fx, 0.8f, t => (Noise() * Decay(t, 9f) + Sin(t, 55) * Decay(t, 4f)) * 0.9f);
        // Steward cues: a servo whirr when one sets off, a mains-like hum when one is addressed
        One("servo", Fx, 0.42f, t => (Saw(t, 210 + 260 * t + 14 * Mathf.Sin(t * 95)) * 0.3f + Noise() * 0.06f) * Env(t, 0.42f), 2600f);
        One("stewardhum", Fx, 0.7f, t => (Sq(t, 92) * 0.3f + Sin(t, 184) * 0.25f + Sin(t, 276) * 0.1f) * (0.75f + 0.25f * Sin(t, 11)) * Env(t, 0.7f), 900f);

        // ---- ambience: muffled, far away, through a lot of steel ----
        Loop("hum", Amb, 4f, t => Sin(t, 50) * 0.34f + Sin(t, 50.5f) * 0.22f + Sin(t, 100) * 0.16f + Sin(t, 150.25f) * 0.06f
                                  + Noise() * 0.10f, 420f, noisy: true);
        One("groan", Amb, 2.6f, t => (Saw(t, 58 - 16 * t + 5 * Mathf.Sin(t * 7)) * 0.5f + Sin(t, 31) * 0.4f) * Swell(t, 2.6f), 260f);
        One("groan2", Amb, 3.2f, t => (Saw(t, 41 + 9 * Mathf.Sin(t * 2.2f)) * 0.45f + Saw(t, 83 - 6 * t) * 0.2f) * Swell(t, 3.2f), 200f);
        One("farthud", Amb, 1.3f, t => (Sin(t, 44 - 14 * t) * 0.9f + Noise() * 0.3f) * Decay(t, 4.5f), 180f);
        One("creak", Amb, 0.9f, t => Saw(t, 340 + 180 * Mathf.Sin(t * 13) * Decay(t, 2f)) * 0.25f * Swell(t, 0.9f), 700f);

        // ---- the shell lift behind door 1-C: steel, cloth and cable, high and dry, so that nobody takes them for a step ----
        One("hide_tap", Amb, 1.5f, t => { float u = t % 0.42f; return t < 1.26f ? (Sin(t, 610) * 0.5f + Sin(t, 1730) * 0.25f + Noise() * 0.2f * Decay(u, 90f)) * Decay(u, 26f) * (1f - t * 0.25f) : 0f; }, 2400f);
        One("hide_scrape", Amb, 1.9f, t => (Noise() * 0.5f + Saw(t, 520 + 90 * Mathf.Sin(t * 5f)) * 0.14f) * Swell(t, 1.9f) * (0.55f + 0.45f * Mathf.Sin(t * 21f + 3f * Mathf.Sin(t * 4f))), 1500f);
        One("hide_chain", Amb, 2.4f, t => (Saw(t, 196 + 40 * t) * 0.16f + Sin(t, 392 + 80 * t) * 0.2f) * Swell(t, 2.4f) + Sin(t, 1240) * 0.16f * Decay(t % 0.6f, 18f) * Decay(t, 1f), 1800f);

        // ---- inside the Small Mercy: a cutting torch, and one foot of whatever is outside, a long way down and a long time dying ----
        Loop("mercy_torch", Fx, 1.5f, t => Noise() * (0.26f + 0.08f * Mathf.Sin(t * 37f)) + Saw(t, 1900 + 160 * Mathf.Sin(t * 9f)) * 0.03f, 5200f, noisy: true);
        One("mercy_step", Amb, 3.6f, t => (Sin(t, 27f - 4f * t) * 0.9f + Sin(t, 41f) * 0.3f * Decay(t, 2f) + Noise() * 0.5f * Decay(t, 6f)) * Decay(t, 1.1f) * Mathf.Min(1f, t * 40f), 140f);

        // ---- walking: the same foot heard from three decks, and what it sets going (Footfall.cs) ----
        foreach (var v in Footfall.Decks) s[v.Name] = new Sound(Wav(Footfall.Step(v), false), Amb);
        s[Footfall.Sub.Name] = new Sound(Wav(Footfall.Step(Footfall.Sub), false), Amb);
        Footfall.Machinery((name, sec, f, cut) => One(name, Amb, sec, f, cut), (name, sec, f, cut) => Loop(name, Amb, sec, f, cut, noisy: true), Noise);

        // ---- instruments and the core: these run whether she walks or not, and have no beat in them ----
        Loop("console", Amb, 2f, t => Sin(t, 120) * 0.2f + Sin(t, 240) * 0.1f + Sin(t, 1980) * 0.012f + (t % 0.5f < 0.012f ? Noise() * 0.25f : 0f), 2600f);
        Loop("core", Amb, 4f, t => Sin(t, 40) * 0.3f + Sin(t, 40.5f) * 0.2f + Sin(t, 80) * 0.14f + Noise() * 0.14f, 200f, noisy: true);

        // ---- interface hardware ----
        One("beep", Ui, 0.07f, t => Sq(t, 880) * Env(t, 0.07f));
        One("beephi", Ui, 0.06f, t => Sq(t, 1320) * Env(t, 0.06f));
        One("denied", Ui, 0.2f, t => Sq(t, 140) * Env(t, 0.2f) * 0.5f);
        One("click", Ui, 0.05f, t => Noise() * Decay(t, 160f) * 0.55f + Sin(t, 210) * Decay(t, 70f) * 0.5f);         // relay
        One("hover", Ui, 0.02f, t => Noise() * Decay(t, 320f) * 0.22f);
        One("key", Ui, 0.11f, t => Noise() * Decay(t, 190f) * 0.5f + Sin(t, 130 - 300 * t) * Decay(t, 34f) * 0.8f);  // chunky key
        One("toggle", Ui, 0.14f, t => Noise() * Decay(t, 240f) * 0.5f + (t > 0.05f ? Noise() * Decay(t - 0.05f, 150f) * 0.6f
                                      + Sin(t, 170) * Decay(t - 0.05f, 40f) * 0.7f : 0f));
        One("print", Ui, 0.35f, t => PrintHead(t) * Env(t, 0.35f));
        Loop("printloop", Ui, 0.5f, PrintHead);
        One("lock", Ui, 0.32f, t => Sin(t, t < 0.12f ? 880 : 1320) * 0.5f * Env(t, 0.32f));
        One("tune", Ui, 0.22f, t => (Sin(t, 300 + 4200 * t * t) * 0.3f + Noise() * 0.12f) * Env(t, 0.22f));
        One("squelch", Ui, 0.28f, t => (t < 0.05f ? Noise() * 0.7f : Noise() * 0.16f * Decay(t - 0.05f, 9f)) * Env(t, 0.28f) + Sin(t, 1420) * 0.12f * (t is > 0.05f and < 0.11f ? 1f : 0f), 3800f);
        One("squelch_end", Ui, 0.16f, t => Noise() * (t < 0.1f ? 0.3f : 0.6f) * Env(t, 0.16f), 3200f);
        Loop("static", Ui, 3f, t => Noise() * (0.3f + 0.05f * Sin(t, 1f / 3f)) + (Rng.NextDouble() < 0.0004 ? 0.5f : 0f), 2600f, noisy: true); // softer, duller hiss: it is on for minutes at a time
        Loop("carrier", Ui, 1f, t => Sin(t, 620) * (0.32f + 0.06f * Sin(t, 6)) + Sin(t, 1240) * 0.05f);
        RadioVoices.Build((name, sec, f, cut) => Loop(name, Ui, sec, f, cut, noisy: true), Noise);
        return s;
    }

    // dot-matrix head: bursts of pin strikes with a carriage rattle underneath
    static float PrintHead(float t) => (Mathf.Sin(t * Mathf.Tau * 46) > 0.2f ? Sq(t, 2100) * 0.13f + Noise() * 0.1f : 0f) + Sin(t, 92) * 0.05f;

    static float[] Render(float seconds, Func<float, float> f, float lowPass)
    {
        int n = (int)(seconds * Rate);
        var data = new float[n];
        for (int i = 0; i < n; i++) data[i] = f(i / (float)Rate);
        if (lowPass > 0f)
        {
            float a = 1f - Mathf.Exp(-Mathf.Tau * lowPass / Rate), y = 0f, y2 = 0f;
            for (int i = 0; i < n; i++) { y += a * (data[i] - y); y2 += a * (y - y2); data[i] = y2 * 1.6f; }
        }
        return data;
    }

    /// <summary>Fold the tail of a noisy take back over its head so the loop point cannot be heard.</summary>
    static float[] CrossFade(float[] data, int length)
    {
        var loop = new float[length];
        int tail = data.Length - length;
        for (int i = 0; i < length; i++)
        {
            float k = i < tail ? i / (float)tail : 1f;
            loop[i] = data[i] * k + (i < tail ? data[length + i] * (1f - k) : 0f);
        }
        return loop;
    }

    static AudioStreamWav Wav(float[] samples, bool loop)
    {
        var data = new byte[samples.Length * 2];
        for (int i = 0; i < samples.Length; i++)
        {
            short v = (short)(Mathf.Clamp(samples[i], -1f, 1f) * 30000);
            data[i * 2] = (byte)(v & 0xff);
            data[i * 2 + 1] = (byte)((v >> 8) & 0xff);
        }
        return new AudioStreamWav
        {
            Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = Rate, Stereo = false, Data = data,
            LoopMode = loop ? AudioStreamWav.LoopModeEnum.Forward : AudioStreamWav.LoopModeEnum.Disabled,
            LoopBegin = 0, LoopEnd = samples.Length,
        };
    }

    static float Sin(float t, float hz) => Mathf.Sin(Mathf.Tau * hz * t);
    static float Sq(float t, float hz) => Mathf.Sin(Mathf.Tau * hz * t) >= 0 ? 0.6f : -0.6f;
    static float Saw(float t, float hz) => 2f * (t * hz - Mathf.Floor(t * hz + 0.5f));
    static float Noise() => (float)(Rng.NextDouble() * 2 - 1);
    static float Decay(float t, float k) => Mathf.Exp(-k * Mathf.Max(0f, t));
    static float Env(float t, float len) => Mathf.Min(1f, t * 200f) * Mathf.Min(1f, (len - t) * 40f);
    static float Swell(float t, float len) => Mathf.Sin(Mathf.Pi * Mathf.Clamp(t / len, 0f, 1f));
}
