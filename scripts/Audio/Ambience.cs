using Godot;

namespace IronCoffin.Audio;

public enum AmbienceMood { Menu, Ship, Tank }

/// <summary>The bed under everything: reactor hum plus, now and then, the hull settling somewhere far off.
/// These are mood only. A real hull impact is the loud "thud" with camera shake, raised by the simulation.</summary>
public partial class Ambience : Node
{
    public AmbienceMood Mood = AmbienceMood.Menu;
    /// <summary>Silent Running: the reactor is throttled right down, so the hum nearly goes.</summary>
    public bool Throttled;
    float _hum, _next = 6f;
    AmbienceMood _was = AmbienceMood.Tank;
    readonly RandomNumberGenerator _rng = new();

    public override void _Ready() => ProcessMode = ProcessModeEnum.Always;

    public override void _Process(double delta)
    {
        var sfx = Sfx.I;
        if (sfx == null) return;
        float target = Mood switch { AmbienceMood.Menu => 0.5f, AmbienceMood.Ship => 0.3f, _ => Throttled ? 0.1f : 0.6f };
        _hum = Mathf.MoveToward(_hum, target, (float)delta * 0.5f);
        sfx.Loop("hum", _hum, Throttled && Mood == AmbienceMood.Tank ? 0.8f : 1f);
        if (Mood == AmbienceMood.Menu) sfx.Loop("static", 0.035f);
        else if (_was == AmbienceMood.Menu) sfx.Loop("static", 0f);
        _was = Mood;

        _next -= (float)delta;
        if (_next > 0f) return;
        _next = _rng.RandfRange(9f, 26f);
        if (Mood == AmbienceMood.Ship) return; // the klaxon owns the scramble
        // aboard the hull a far-off thud would be taken for a footfall, and those belong to the march alone
        string[] pool = Mood == AmbienceMood.Tank ? new[] { "groan", "groan2", "creak" } : new[] { "groan", "groan2", "farthud", "creak" };
        sfx.Play(pool[_rng.RandiRange(0, pool.Length - 1)], _rng.RandfRange(-16f, -9f), _rng.RandfRange(0.8f, 1.1f));
    }
}
