using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace IronCoffin.Audio;

/// <summary>What each kind of transmission sounds like once the dial is near it, and how loud the set plays it against its own
/// static. Every loop is synthesised. A transmission uses the sound of its `kind` unless its data names another with `sound`.</summary>
public static class RadioVoices
{
    /// <summary>Loops called rx_[name]. The words after each are what the radio log would call it.</summary>
    public static readonly string[] Names =
    {
        "voice",    // one person, muffled, no words to be made out
        "voices",   // several people talking over each other a long way off
        "music",    // a dance band on a warped record
        "choir",    // slow unaccompanied voices
        "numbers",  // two flat tones and a clipped, regular voice
        "beacon",   // three pips and a gap
        "command",  // a machine talking in blocks
        "distress", // a falling two-note call with a heartbeat under it
        "tone",     // slow sweeps that never quite land on a note
        "burst",    // fast data, a shriek with a stutter in it
        "knock",    // somebody hitting steel in threes
        "open",     // an open microphone: wind, and one click
    };
    public static readonly string[] Loops = Names.Select(n => "rx_" + n).ToArray();
    /// <summary>Everything the set can be playing, for switching it off.</summary>
    public static readonly string[] Everything = Loops.Append("static").Append("carrier").ToArray();

    /// <summary>The kinds data may use, each with a sound of its own.</summary>
    public static readonly string[] Kinds = { "voice", "numbers", "beacon", "command", "distress", "music", "tone" };

    // ---- the mix: pure sums ----
    /// <summary>The hiss between stations. It used to run at 0.45 of a much hotter loop.</summary>
    public static float Static(float signal) => 0.03f + 0.13f * (1f - Mathf.Clamp(signal, 0f, 1f));
    public static float Carrier(float signal, bool locked) => signal * (locked ? 0.02f : 0.09f);
    /// <summary>The transmission itself bleeds through as the needle comes up and stands clear once it is held.</summary>
    public static float Voice(float signal, bool locked) => locked ? 0.42f : signal < 0.12f ? 0f : 0.3f * signal * signal;
    /// <summary>Off the centre of a station everything plays a little slow and sour.</summary>
    public static float Pitch(float signal, bool locked) => locked ? 1f : 0.9f + 0.1f * signal;

    public static void Build(Action<string, float, Func<float, float>, float> loop, Func<float> noise)
    {
        loop("rx_voice", 6f, t => Talk(t, 112f, 0f) * 0.75f + noise() * 0.03f, 900f);
        loop("rx_voices", 7f, t => Talk(t, 98f, 0.4f) * 0.4f + Talk(t * 1.13f, 171f, 2.1f) * 0.32f + Talk(t * 0.91f, 131f, 4.7f) * 0.34f + noise() * 0.05f, 620f);
        loop("rx_music", 8f, Band, 1900f);
        loop("rx_choir", 8f, Choir, 1200f);
        loop("rx_numbers", 6f, Numbers, 1700f);
        loop("rx_beacon", 3f, t => (t % 3f) is var p && p < 1.05f && p % 0.35f < 0.16f ? Sin(t, 1046f) * 0.4f : Sin(t, 60f) * 0.03f, 3200f);
        loop("rx_command", 4f, t =>
        {
            float block = t % 0.25f, on = Hash((int)(t / 0.25f)) > 0.28f && block < 0.21f ? 1f : 0f;
            return on * (Saw(t, 74f + 18f * Mathf.Floor(Hash((int)(t / 0.25f) + 40) * 4f)) * 0.3f + Mathf.Sign(Sin(t, 410f + 90f * Hash((int)(t / 0.125f)))) * 0.09f);
        }, 1500f);
        loop("rx_distress", 4f, t =>
        {
            float p = t % 2f, call = p < 0.45f ? 880f - 90f * p : p is > 0.55f and < 1.1f ? 622f - 70f * (p - 0.55f) : 0f;
            float beat = Mathf.Exp(-9f * (t % 1f)) + 0.6f * Mathf.Exp(-9f * Mathf.Max(0f, t % 1f - 0.28f)) * (t % 1f > 0.28f ? 1f : 0f);
            return (call > 0f ? Sin(t, call) * 0.3f + Sin(t, call * 1.007f) * 0.15f : 0f) + Sin(t, 66f) * beat * 0.34f;
        }, 2200f);
        loop("rx_tone", 8f, t => Phase(t, x => 420f + 260f * Mathf.Sin(x * Mathf.Tau / 8f) + 6f * Mathf.Sin(x * 31f)) * 0.26f
                               + Phase(t, x => 431f - 180f * Mathf.Sin(x * Mathf.Tau / 8f + 0.6f)) * 0.2f + (t % 2.7f < 0.05f ? Sin(t, 1870f) * 0.22f : 0f), 2600f);
        loop("rx_burst", 3f, t =>
        {
            bool on = t < 1.5f || t is > 1.75f and < 2.1f;
            return on ? Sin(t, Hash((int)(t * 75f)) > 0.5f ? 2300f : 1450f) * 0.24f + Sin(t, 2750f) * 0.05f : t % 0.5f < 0.03f ? Sin(t, 700f) * 0.2f : 0f;
        }, 4800f);
        loop("rx_knock", 5f, t =>
        {
            float hit = 0f;
            foreach (float at in new[] { 0.3f, 0.75f, 1.2f, 3.1f, 3.5f, 3.95f })
                if (t >= at) hit += Mathf.Exp(-11f * (t - at)) * (Sin(t - at, 143f) * 0.5f + Sin(t - at, 367f) * 0.24f + Sin(t - at, 911f) * 0.1f);
            return hit + noise() * 0.035f;
        }, 1800f);
        loop("rx_open", 8f, t => noise() * (0.3f + 0.22f * Mathf.Sin(t * Mathf.Tau / 8f) + 0.1f * Mathf.Sin(t * Mathf.Tau * 3f / 8f)) + (t is > 5f and < 5.02f ? 0.6f : 0f), 340f);
    }

    /// <summary>A voice with the words taken out: a pitch that rises and falls, broken into syllables, pushed through two moving vowels.</summary>
    static float Talk(float t, float pitch, float seed)
    {
        float syll = t * 4.3f + seed * 3f;
        int n = (int)syll;
        float x = syll - n, breath = Hash(n / 7 + (int)(seed * 10f)) > 0.25f || n % 7 < 4 ? 1f : 0f;
        float open = breath * (Hash(n) > 0.18f ? 1f : 0.1f) * Mathf.Sin(Mathf.Pi * Mathf.Min(1f, x * 1.25f));
        float hz = pitch * (1f + 0.05f * Mathf.Sin(t * 1.9f + seed)), vowel = 330f + 420f * Hash(n + 11), second = 900f + 700f * Hash(n + 23);
        float buzz = 0f;
        for (int h = 1; h <= 9; h++)
        {
            float f = hz * h, gain = 0.25f / h + Mathf.Exp(-Sq((f - vowel) / 130f)) + 0.5f * Mathf.Exp(-Sq((f - second) / 220f));
            buzz += Mathf.Sin(Mathf.Tau * (pitch * h * t) + 0.05f * pitch * h * Mathf.Tau / 1.9f * -Mathf.Cos(t * 1.9f + seed)) * gain;
        }
        return Mathf.Max(0f, open) * buzz * 0.34f;
    }

    /// <summary>Two bars of a slow foxtrot, melody and bass, on a record that has been left in the sun: the pitch sags once a turn.</summary>
    static float Band(float t)
    {
        int[] tune = { 67, 71, 74, 72, 71, 67, 64, -1, 65, 69, 72, 71, 69, 65, 62, -1 }, bass = { 43, 50, 48, 55, 41, 48, 43, 50 };
        float wow = t + 0.011f * Mathf.Sin(t * Mathf.Tau / 1.6f) + 0.0016f * Mathf.Sin(t * Mathf.Tau * 6.5f);
        int i = (int)(t * 2f) % 16, b = (int)t % 8;
        float x = t * 2f % 1f, y = t % 1f, s = 0f;
        if (tune[i] > 0) { float hz = Hz(tune[i]); s += (Sin(wow, hz) * 0.5f + Sin(wow, hz * 2f) * 0.22f + Sin(wow, hz * 3f) * 0.16f) * Mathf.Min(1f, x * 14f) * Mathf.Exp(-1.6f * x); }
        s += (Sin(wow, Hz(bass[b])) + 0.4f * Sin(wow, Hz(bass[b]) * 2f)) * 0.42f * Mathf.Exp(-3f * y);
        s += (t % 1.6f < 0.006f ? 0.5f : 0f);                       // the scratch, once a turn
        return (float)Math.Tanh(s * 1.5) * 0.5f;
    }

    static float Choir(float t)
    {
        int[][] chords = { new[] { 45, 52, 57, 60 }, new[] { 43, 50, 55, 58 }, new[] { 41, 48, 57, 60 }, new[] { 40, 52, 56, 59 } };
        float s = 0f, x = t % 2f / 2f;
        foreach (int note in chords[(int)(t / 2f) % 4])
            for (int v = -1; v <= 1; v++) { float hz = Hz(note) * (1f + v * 0.006f); s += Sin(t, hz) * 0.1f + Sin(t, hz * 2f) * 0.06f + Sin(t, hz * 3f) * 0.03f; }
        return s * (0.25f + 0.75f * Mathf.Sin(Mathf.Pi * x)) * 0.7f;
    }

    static float Numbers(float t)
    {
        float p = t % 6f;
        if (p < 0.9f) return Sin(t, p < 0.45f ? 784f : 988f) * 0.3f * (p % 0.45f < 0.4f ? 1f : 0f);
        float q = (p - 1.1f) % 0.8f;
        return p > 1.1f && q < 0.34f ? Talk(q * 0.7f + (int)((p - 1.1f) / 0.8f) * 0.233f, 196f, 0f) * 1.1f + Sin(t, 196f) * 0.08f : 0f;
    }

    /// <summary>A sine whose pitch moves: the frequency is summed up properly so that a sweep does not chirp.</summary>
    static float Phase(float t, Func<float, float> hz)
    {
        const int steps = 24;
        float sum = 0f, d = t / steps;
        for (int i = 0; i < steps; i++) sum += hz((i + 0.5f) * d) * d;
        return Mathf.Sin(Mathf.Tau * sum);
    }

    static float Hz(int note) => 440f * Mathf.Pow(2f, (note - 69) / 12f);
    static float Sin(float t, float hz) => Mathf.Sin(Mathf.Tau * hz * t);
    static float Saw(float t, float hz) => 2f * (t * hz - Mathf.Floor(t * hz + 0.5f));
    static float Sq(float x) => x * x;
    static float Hash(int n) { float x = Mathf.Sin(n * 127.1f + 3.7f) * 43758.547f; return x - Mathf.Floor(x); }
}
