using System.Collections.Generic;
using System.Linq;
using Godot;

namespace IronCoffin.Audio;

/// <summary>Plays the synthesised sounds. One-shots share a pool of players; loops (hum, static, carrier, printer) each keep
/// their own player so their level can be faded. Every sound goes to the bus named in Synth, so the Options sliders reach it.</summary>
public partial class Sfx : Node
{
    public static Sfx I { get; private set; }
    Dictionary<string, Synth.Sound> _sounds = new();
    readonly List<AudioStreamPlayer> _players = new();
    readonly Dictionary<string, AudioStreamPlayer> _loops = new();
    /// <summary>Players being faded out, with the decibels each loses a second.</summary>
    readonly Dictionary<AudioStreamPlayer, float> _fading = new();
    const float Gone = -60f;
    int _next;
    /// <summary>Raised for every one-shot, by name (the checks listen here).</summary>
    public event System.Action<string> Played;

    public override void _Ready()
    {
        I = this;
        ProcessMode = ProcessModeEnum.Always; // menus click while the game is paused
        AudioBuses.Ensure();
        _sounds = Synth.Build();
        for (int i = 0; i < 16; i++)
        {
            var p = new AudioStreamPlayer();
            AddChild(p);
            _players.Add(p);
        }
    }

    /// <summary>Stop everything for good: the program is closing.</summary>
    public void Silence()
    {
        foreach (var p in FindChildren("*", nameof(AudioStreamPlayer), true, false).Cast<AudioStreamPlayer>()) { p.Stop(); p.Stream = null; p.QueueFree(); }
        _players.Clear();
        _loops.Clear();
        _fading.Clear();
        _sounds.Clear();
    }

    public override void _ExitTree() { if (I == this) I = null; }

    public bool Has(string name) => _sounds.ContainsKey(name);
    public string BusOf(string name) => _sounds.TryGetValue(name, out var s) ? s.Bus : "";
    public IEnumerable<string> Names => _sounds.Keys;

    public void Play(string name, float volumeDb = -6f, float pitch = 1f)
    {
        if (!_sounds.TryGetValue(name, out var s) || _players.Count == 0) return;
        var p = _players[_next];
        _next = (_next + 1) % _players.Count;
        _fading.Remove(p);
        p.Stream = s.Stream;
        p.Bus = s.Bus;
        p.VolumeDb = volumeDb;
        p.PitchScale = pitch;
        p.Play();
        Played?.Invoke(name);
    }

    /// <summary>Fade these sounds out over a moment, loops and one-shots alike, wherever in them they are. Works while the game is paused.</summary>
    public void Hush(float seconds, params string[] names)
    {
        var streams = names.Where(_sounds.ContainsKey).Select(n => _sounds[n].Stream).ToHashSet();
        foreach (var p in _players.Concat(_loops.Values))
            if (p.Playing && p.Stream is AudioStreamWav w && streams.Contains(w)) _fading[p] = (p.VolumeDb - Gone) / Mathf.Max(0.01f, seconds);
    }

    public override void _Process(double delta)
    {
        foreach (var (p, rate) in _fading.ToList())
        {
            p.VolumeDb -= rate * (float)delta;
            if (p.VolumeDb > Gone && p.Playing) continue;
            p.Stop();
            _fading.Remove(p);
        }
    }

    /// <summary>Is this sound to be heard, as a loop or a one-shot? One that is fading out does not count.</summary>
    public bool Sounding(string name) => _sounds.TryGetValue(name, out var s) && _players.Concat(_loops.Values).Any(p => p.Playing && p.Stream == s.Stream && !_fading.ContainsKey(p));

    /// <summary>Set the level (0-1) of a looping sound; 0 stops it. Safe to call every frame.</summary>
    public void Loop(string name, float level, float pitch = 1f)
    {
        if (!_sounds.TryGetValue(name, out var s)) return;
        if (!_loops.TryGetValue(name, out var p))
        {
            if (level <= 0.001f) return;
            p = new AudioStreamPlayer { Stream = s.Stream, Bus = s.Bus };
            AddChild(p);
            _loops[name] = p;
        }
        if (level <= 0.001f) { if (p.Playing) p.Stop(); return; }
        _fading.Remove(p);
        p.VolumeDb = Mathf.LinearToDb(level);
        p.PitchScale = pitch;
        if (!p.Playing) p.Play();
    }

    public bool LoopPlaying(string name) => _loops.TryGetValue(name, out var p) && p.Playing;

    public void StopLoops(params string[] names)
    {
        foreach (var n in names) Loop(n, 0f);
    }
}
