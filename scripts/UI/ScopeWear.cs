using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>What lies on the glass itself (v0.26, rules in Phase2/ScopeMood.cs): ash and smoke driven past the lens when the air is bad, frost
/// when the hull is cold, one crack under 60 hull and a starred glass under 35, and a short arc across it when the hull is hit or while it is
/// that far gone. Pictures from tools/make_scope_wear.py. For show only: no dice, no stats, no saves. An arc is over in a third of a second
/// and is never an alarm (lock 25): it comes seldom and it is dim.</summary>
public sealed class ScopeWear
{
    const float ArcFor = 0.32f;
    float _arc = 9f, _was;
    /// <summary>Hold the arc at this moment of its third of a second (screenshots).</summary>
    public float? Hold;

    public void Jolt() => _arc = 0f;

    static Texture2D Tex(string name) => Art.Tex("scope/fx_" + name);

    public void Draw(CanvasItem c, Periscope scope, TankSim sim, float t, float air)
    {
        var glass = new Rect2(0, 0, PeriscopeView.Res, PeriscopeView.Res);
        _arc += Mathf.Clamp(t - _was, 0f, 0.2f);
        _was = t;
        if (air > 0f)
        {
            var ash = Tex("ash");
            float wide = ash.GetWidth(), turn = scope.Bearing * PeriscopeView.PerDegree;
            c.DrawTextureRectRegion(ash, glass, new Rect2(Mathf.PosMod(turn * 0.7f - t * 16f, wide), 0, PeriscopeView.Res, ash.GetHeight()), new Color(1f, 1f, 1f, 0.16f + 0.34f * air));
            c.DrawTextureRectRegion(ash, glass, new Rect2(Mathf.PosMod(turn * 1.1f - t * 29f + 190f, wide), 0, PeriscopeView.Res * 0.7f, ash.GetHeight() * 0.7f), new Color(1f, 1f, 1f, 0.10f + 0.22f * air));
        }
        float frost = ScopeMood.Frost(sim);
        if (frost > 0f) c.DrawTextureRect(Tex("frost"), glass, false, new Color(1f, 1f, 1f, 0.7f * frost));
        int cracks = ScopeMood.Cracks(sim);
        if (cracks > 0) c.DrawTextureRect(Tex("crack1"), glass, false, new Color(1f, 1f, 1f, 0.6f));
        if (cracks > 1) c.DrawTextureRect(Tex("crack2"), glass, false, new Color(1f, 1f, 1f, 0.42f));
        // a starred glass arcs by itself now and then; a jam does it more rarely
        float every = cracks > 1 ? 9f : air >= 1f ? 23f : 0f;
        if (every > 0f && _arc > ArcFor && t % every < 0.05f) _arc = 0f;
        _arc = Hold ?? _arc;
        if (_arc >= ArcFor) return;
        float lit = Mathf.Sin(_arc / ArcFor * Mathf.Pi) * 0.34f;
        bool flip = Mathf.FloorToInt(t / 3f) % 2 == 0;
        c.DrawTextureRect(Tex("arc"), flip ? new Rect2(0, 0, -PeriscopeView.Res, PeriscopeView.Res) : glass, false, new Color(1f, 1f, 1f, lit));
        c.DrawTextureRect(Tex("embers"), glass, false, new Color(1f, 1f, 1f, lit * 0.9f));
    }

    /// <summary>The same cracks on a radar glass of any size: the pictures are cut to the round of the scope's lens, which is scaled to this one.</summary>
    public static void Cracks(CanvasItem c, Vector2 centre, float radius, TankSim sim)
    {
        int cracks = ScopeMood.Cracks(sim);
        if (cracks == 0) return;
        float half = PeriscopeView.Res / 2f * radius / 104f;
        c.DrawTextureRect(Tex("crack1"), new Rect2(centre.X - half, centre.Y - half, -half * 2f, half * 2f), false, new Color(1f, 1f, 1f, 0.5f)); // mirrored: not the scope's crack again
        if (cracks > 1) c.DrawTextureRect(Tex("crack2"), new Rect2(centre.X - half, centre.Y - half, half * 2f, -half * 2f), false, new Color(1f, 1f, 1f, 0.22f));
    }
}
