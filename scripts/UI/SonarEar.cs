using System;
using Godot;
using IronCoffin.Audio;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>Listens to the big radar on the gunnery station and sounds a note each time its beam passes a contact (Sonar.cs has the rules).
/// It runs while the game is paused only so that it can fall silent at once: station shut, Esc, a card, an empty glass or a dead set all
/// cut the ring off. Nothing is ever heard from the small radar on the HUD.</summary>
public partial class SonarEar : Node
{
    public Func<bool> Open;
    public RadarDisplay Radar;
    public TankSim Sim;
    float _was;
    bool _live, _ringing;

    public override void _Ready() => ProcessMode = ProcessModeEnum.Always;

    public override void _Process(double delta)
    {
        bool live = Open() && !GetTree().Paused;
        var echoes = live ? Sonar.Echoes(Sim) : null;
        if (echoes is not { Count: > 0 })
        {
            if (_ringing) Sfx.I?.Hush(live ? 0.35f : 0.12f, Sonar.Return, Sonar.Out);
            _ringing = false;
            _live = live;
            _was = Radar.Sweep;
            return;
        }
        float now = Radar.Sweep;
        if (_live) foreach (var e in echoes)
        {
            if (!Sonar.Crossed(_was, now, e.Bearing)) continue;
            Sfx.I?.Play(Sonar.Return, Sonar.Db(e), Sonar.Pitch(e));
            _ringing = true;
        }
        _was = now;
        _live = true;
    }

    /// <summary>The pulse going out when the player pings: only ever at the station.</summary>
    public void Pulse()
    {
        if (!Open() || GetTree().Paused) return;
        Sfx.I?.Play(Sonar.Out, -11f);
        _ringing = true;
    }
}
