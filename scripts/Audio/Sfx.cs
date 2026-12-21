using System;
using System.Collections.Generic;
using Godot;

namespace IronCoffin.Audio;

/// <summary>Procedurally synthesised placeholder sounds (no audio assets during greybox).</summary>
public partial class Sfx : Node
{
    const int Rate = 22050;
    readonly Dictionary<string, AudioStreamWav> _streams = new();
    readonly List<AudioStreamPlayer> _players = new();
    int _next;
    static readonly Random Rng = new(7);

    public override void _Ready()
    {
        _streams["beep"] = Make(0.07f, t => Sq(t, 880) * Env(t, 0.07f));
        _streams["beephi"] = Make(0.06f, t => Sq(t, 1320) * Env(t, 0.06f));
        _streams["thud"] = Make(0.55f, t => (Sin(t, 48 - 30 * t) * 0.9f + Noise() * 0.25f) * Decay(t, 7f));
        _streams["slam"] = Make(1.1f, t => (Sin(t, 38) * 0.8f + Noise() * 0.6f * Decay(t, 14f)) * Decay(t, 3f));
        _streams["klaxon"] = Make(0.6f, t => Saw(t, t < 0.3f ? 440 : 330) * 0.35f * Env(t, 0.6f));
        _streams["ping"] = Make(0.9f, t => Sin(t, 1150) * Decay(t, 5f) * 0.6f);
        _streams["pickup"] = Make(0.09f, t => Sq(t, 520 + 2400 * t) * Env(t, 0.09f) * 0.5f);
        _streams["bank"] = Make(0.25f, t => Sq(t, t < 0.1f ? 660 : 990) * Env(t, 0.25f) * 0.5f);
        _streams["bark"] = Make(0.18f, t => Saw(t, 180 + 60 * Mathf.Sin(t * 60)) * Env(t, 0.18f) * 0.5f);
        _streams["denied"] = Make(0.2f, t => Sq(t, 140) * Env(t, 0.2f) * 0.5f);
        _streams["click"] = Make(0.03f, t => Noise() * Decay(t, 120f) * 0.6f);
        _streams["fire"] = Make(0.8f, t => (Noise() * Decay(t, 9f) + Sin(t, 55) * Decay(t, 4f)) * 0.9f);
        _streams["print"] = Make(0.35f, t => Sq(t, 2200) * (Mathf.Sin(t * 180) > 0 ? 0.15f : 0f));
        _streams["hum"] = Make(0.4f, t => Sin(t, 60) * 0.25f * Env(t, 0.4f));
        for (int i = 0; i < 10; i++)
        {
            var p = new AudioStreamPlayer();
            AddChild(p);
            _players.Add(p);
        }
    }

    public void Play(string name, float volumeDb = -6f, float pitch = 1f)
    {
        if (!_streams.TryGetValue(name, out var s) || _players.Count == 0) return;
        var p = _players[_next];
        _next = (_next + 1) % _players.Count;
        p.Stream = s;
        p.VolumeDb = volumeDb;
        p.PitchScale = pitch;
        p.Play();
    }

    static AudioStreamWav Make(float seconds, Func<float, float> f)
    {
        int n = (int)(seconds * Rate);
        var data = new byte[n * 2];
        for (int i = 0; i < n; i++)
        {
            float v = Mathf.Clamp(f(i / (float)Rate), -1f, 1f);
            short s = (short)(v * 30000);
            data[i * 2] = (byte)(s & 0xff);
            data[i * 2 + 1] = (byte)((s >> 8) & 0xff);
        }
        return new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = Rate, Stereo = false, Data = data };
    }

    static float Sin(float t, float hz) => Mathf.Sin(Mathf.Tau * hz * t);
    static float Sq(float t, float hz) => Mathf.Sin(Mathf.Tau * hz * t) >= 0 ? 0.6f : -0.6f;
    static float Saw(float t, float hz) => 2f * (t * hz - Mathf.Floor(t * hz + 0.5f));
    static float Noise() => (float)(Rng.NextDouble() * 2 - 1);
    static float Decay(float t, float k) => Mathf.Exp(-k * t);
    static float Env(float t, float len) => Mathf.Min(1f, t * 200f) * Mathf.Min(1f, (len - t) * 40f);
}
