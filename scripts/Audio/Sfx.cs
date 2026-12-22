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
    int _next;

    public override void _Ready()
    {
        I = this;
        ProcessMode = ProcessModeEnum.Always; // menus click while the game is paused
        AudioBuses.Ensure();
        _sounds = Synth.Build();
        for (int i = 0; i < 12; i++)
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
        p.Stream = s.Stream;
        p.Bus = s.Bus;
        p.VolumeDb = volumeDb;
        p.PitchScale = pitch;
        p.Play();
    }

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
