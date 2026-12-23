using Godot;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>What bad air puts in the scope (v0.26, rules in Phase2/ScopeMood.cs). In fog, in the Blind Zone and while the radar is jammed,
/// something stands at the far edge of the ground just off to one side of where the glass is pointing, torn by the interference and half in
/// the haze, and is gone a few seconds later. It is not on the radar, it is never a target and nothing keeps a record of it. For show only:
/// no dice, no stats, no saves. On the march to the Small Mercy it paints the opposite: a stretch of horizon with nothing in it.</summary>
public sealed class ScopeDread
{
    const float Lasts = 11f;
    static readonly Color Fog = new("6b705c"), Dark = new("050605");
    int _turn = -1;
    float _at;

    /// <summary>How long between two of them: seldom in plain fog, often in a jam.</summary>
    public static float Every(float air) => Mathf.Lerp(44f, 17f, Mathf.Clamp(air, 0f, 1f));

    public void Draw(CanvasItem c, Periscope scope, TankSim sim, float t, Soil soil, float air)
    {
        if (air <= 0f || soil.Picture == null) { _turn = -1; return; }
        float every = Every(air);
        int n = Mathf.FloorToInt(t / every);
        float into = t - n * every;
        if (into > Lasts) return;
        if (n != _turn) { _turn = n; _at = scope.Bearing + (n % 2 == 0 ? 1f : -1f) * (4f + n * 3 % 5); } // where the eye is not quite looking
        if (ScopeMood.Pick(Outside.Of(sim), n) is not { } what) return;
        float x = PeriscopeView.XOf(_at, scope.Bearing);
        if (x < -80f || x > PeriscopeView.Res + 80f) return;
        float there = Mathf.Sin(into / Lasts * Mathf.Pi);
        var foot = new Vector2(Mathf.Round(x), ScopeArt.FootFar + n % 3 * 3);
        ScopeArt.Dread(c, what, foot, what.Scale, there * (0.75f + 0.25f * air), 0.3f + 0.4f * air, t, soil);
        // the haze keeps the top of it
        var box = ScopeArt.Box(what.File, foot, what.Scale, what.Sunk);
        for (int i = 0; i < 6; i++) c.DrawCircle(new Vector2(box.Position.X + box.Size.X * (i * 37 % 100) / 100f + Mathf.Sin(t * 0.4f + i) * 5f, box.Position.Y + box.Size.Y * (0.12f + i % 3 * 0.14f)), 17f + i * 3 % 8, new Color(Fog, 0.09f * there));
    }

    /// <summary>The stretch of horizon that is not there. Whole columns of the picture are left out from the top of the glass down to the
    /// ground, ragged at both ends of the stretch and where it meets the earth, so that it has no outline to read a shape from.</summary>
    public static void Nothing(CanvasItem c, Periscope scope, TankSim sim)
    {
        if (ScopeMood.Blocked(sim) is not { } gone) return;
        const int step = 2, cell = 3;
        const float edge = 9f; // degrees over which it thins out to nothing, speck by speck
        for (int x = 0; x < PeriscopeView.Res; x += step)
        {
            float bearing = scope.Bearing + (x - PeriscopeView.Res / 2f) / PeriscopeView.PerDegree;
            float inside = gone.Width / 2f - Mathf.Abs(Periscope.Off(bearing, gone.Bearing));
            if (inside <= 0f) continue;
            int place = Mathf.FloorToInt(Mathf.PosMod(bearing, 360f) * PeriscopeView.PerDegree / step); // tied to the horizon, so it does not crawl as the glass turns
            uint h = (uint)place * 2654435761u; h ^= h >> 15;
            float low = PeriscopeView.Horizon + 6f + h % 11;
            if (inside >= edge) { c.DrawRect(new Rect2(x, -8, step, low + 8f), Dark); continue; }
            float full = inside / edge;
            for (int y = -8; y < low; y += cell)
            {
                uint k = (uint)(place * 73856093 ^ y * 19349663); k ^= k >> 13; k *= 0x5bd1e995; k ^= k >> 15;
                if (k % 1000 < full * full * 1000f) c.DrawRect(new Rect2(x, y, step, cell), Dark);
            }
        }
    }
}
