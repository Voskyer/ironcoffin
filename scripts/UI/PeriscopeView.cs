using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>What the scope sees, painted at low resolution (the panel shows it at double size): the country the hull is standing in, running all
/// the way round the horizon, whatever stands in it at its true bearing and range, then fog, ash, the lens, the reticle and the grain.</summary>
public partial class PeriscopeView : Control
{
    public const int Res = 230;
    /// <summary>The landscapes are 6 pixels to a degree, so the glass and the horizon turn together.</summary>
    public const float PerDegree = Res / Periscope.FieldOfView, Horizon = 150f;
    const float Mid = Res / 2f;
    public Periscope Scope;
    public TankSim Sim;
    /// <summary>How far the walk of the hull lifts the glass at this moment, in pixels.</summary>
    public float Bob;
    /// <summary>Stand the clock of the picture at this second (screenshots).</summary>
    public float? Clock;
    static readonly Color Fog = new("6b705c"), Line = CrtSkin.Crt3, Warm = new("f2c45a"), Blood = new("c0392b");
    readonly RandomNumberGenerator _rng = new();
    readonly ScopeDread _dread = new();
    readonly ScopeWear _wear = new();
    /// <summary>The hull has been hit: the glass arcs for a moment.</summary>
    public void Jolt() => _wear.Jolt();
    public ScopeWear Wear => _wear;

    public override void _Ready() { Size = new Vector2(Res, Res); MouseFilter = MouseFilterEnum.Ignore; TextureFilter = TextureFilterEnum.Nearest; TextureRepeat = TextureRepeatEnum.Enabled; }
    public override void _Process(double delta) => QueueRedraw();

    /// <summary>Where a bearing falls in the glass, in pixels from the left.</summary>
    public static float XOf(float bearing, float lens) => Mid + Periscope.Off(bearing, lens) * PerDegree;

    public override void _Draw()
    {
        float t = Clock ?? Time.GetTicksMsec() / 1000f;
        DrawRect(new Rect2(0, 0, Res, Res), CrtSkin.Ink);
        if (Scope == null || !Scope.Raised) { Lens(t, false); return; }
        DrawSetTransform(new Vector2(0, Mathf.Round(Bob))); // the mast stands on a walking hull
        string vista = Outside.Of(Sim);
        var soil = new Soil();
        if (vista != "")
        {
            float left = Mathf.PosMod(Mathf.Round(Scope.Bearing * PerDegree - Mid), 360f * PerDegree);
            soil = new Soil(Art.Tex("scope/" + vista), left);
            DrawTextureRectRegion(soil.Picture, new Rect2(0, 0, Res, Res), new Rect2(left, 0, Res, Res));
        }
        Glimpse(t, soil);
        float air = ScopeMood.Interference(Sim);
        _dread.Draw(this, Scope, Sim, t, soil, air);
        foreach (var f in Scope.Visible())
        {
            float x = XOf(f.Bearing, Scope.Bearing);
            if (x < -120 || x > Res + 120) continue;
            var foot = new Vector2(Mathf.Round(x), ScopeArt.Foot(f.Range));
            (ScopeArt.Tear, ScopeArt.TearTime) = (f.Target ? air * 0.8f : 0f, t); // a contact seen through interference will not hold still
            ScopeArt.Draw(this, f.What.Shape, foot, f.Range, t, soil);
            ScopeArt.Tear = 0f;
            // out of focus it is a shape in the fog; held steady the fog thins
            float sharp = f == Scope.InReticle || Scope.InReticle is { } r && r.What == f.What ? Scope.Focus : 0f;
            for (int i = 0; i < 7; i++) DrawCircle(foot + new Vector2(i * 21 - 63 + Mathf.Sin(t * 0.5f + i) * 6f, -20 - i * 29 % 60), 26f, new Color(Fog, 0.10f * (1f - sharp) + 0.012f));
            if (f.Target && Sim.Sights.Marked) Bracket(foot, t);
        }
        ScopeDread.Nothing(this, Scope, Sim);
        if (!ScopeAir.Draw(this, vista, t, Scope.Bearing)) Weather(t);
        DrawSetTransform(Vector2.Zero);
        _wear.Draw(this, Scope, Sim, t, air);
        Lens(t, true);
    }

    /// <summary>Every so often, somewhere, something walks along the far edge of the ground. Nothing keeps a record of it.</summary>
    void Glimpse(float t, Soil soil)
    {
        const float every = 47f, lasts = 9f;
        int n = Mathf.FloorToInt(t / every);
        float into = t - n * every;
        if (into > lasts || soil.Picture == null) return;
        float x = XOf(n * 137.5f % 360f + into * 1.1f, Scope.Bearing);
        if (x < -60 || x > Res + 60) return;
        ScopeArt.Ghostly(this, (n % 3) switch { 0 => "s_stilt", 1 => "s_enemy", _ => "s_hunter" }, new Vector2(Mathf.Round(x), ScopeArt.FootFar), 0.38f, 0.45f * Mathf.Sin(into / lasts * Mathf.Pi), soil);
    }

    void Weather(float t)
    {
        for (int i = 0; i < 5; i++) // banks of fog lying along the ground, sliding past at their own pace
        {
            float drift = Mathf.PosMod(i * 97f + t * (3f + i) - Scope.Bearing * PerDegree * 0.8f, Res + 160f) - 80f;
            for (int k = 0; k < 4; k++) DrawCircle(new Vector2(drift + k * 26, Horizon + 6 + i * 9 % 27), 24f + k * 5 % 11, new Color(Fog, 0.055f));
        }
        for (int i = 0; i < 70; i++) // falling ash, the near flakes bigger and faster
        {
            float near = 1f + i % 3;
            float x = Mathf.PosMod(i * 53.7f - Scope.Bearing * PerDegree * (0.4f + near * 0.3f) + t * (5 + i % 5) * near, Res), y = Mathf.PosMod(i * 31.3f + t * (7 + i % 7 * 2) * near, Res);
            DrawRect(new Rect2(Mathf.Floor(x), Mathf.Floor(y), i % 9 == 0 ? 2 : 1, 1 + i % 2), new Color(0.75f, 0.74f, 0.66f, 0.12f + near * 0.09f));
        }
    }

    /// <summary>The mark: four corners round the target, on the glass.</summary>
    void Bracket(Vector2 foot, float t)
    {
        var c = foot + new Vector2(0, -46);
        float r = 40f + Mathf.Sin(t * 3f) * 1.5f;
        foreach (var (x, y) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) })
        {
            var q = c + new Vector2(x * r, y * r);
            DrawLine(q, q - new Vector2(x * 12, 0), Blood, 2f);
            DrawLine(q, q - new Vector2(0, y * 12), Blood, 2f);
        }
    }

    void Lens(float t, bool live)
    {
        var c = new Vector2(Mid, Mid);
        const float r = 104f;
        if (live)
        {
            for (int i = 0; i < 330; i++) DrawRect(new Rect2(_rng.RandiRange(0, Res), _rng.RandiRange(0, Res), 1, 1), new Color(0.7f, 0.9f, 0.6f, _rng.RandfRange(0.02f, 0.15f)));
            float band = Mathf.PosMod(t * 40f, Res);
            DrawRect(new Rect2(0, band, Res, 10), new Color(0.6f, 0.9f, 0.6f, 0.04f));
            // cracks and dirt that never come off
            foreach (var (a, b) in new[] { (new Vector2(38, 60), new Vector2(66, 82)), (new Vector2(66, 82), new Vector2(70, 104)), (new Vector2(66, 82), new Vector2(92, 86)) }) DrawLine(a, b, new Color(0.85f, 0.9f, 0.8f, 0.16f), 1f);
            var line = new Color(Line, 0.6f);
            foreach (var (a, b) in new[] { (-r, -14f), (14f, r) })
            {
                DrawLine(c + new Vector2(a, 0), c + new Vector2(b, 0), line, 1f);
                DrawLine(c + new Vector2(0, a), c + new Vector2(0, b), line, 1f);
            }
            for (int d = -15; d <= 15; d += 5) if (d != 0) DrawLine(c + new Vector2(d * PerDegree, -4), c + new Vector2(d * PerDegree, 4), line, 1f);
            BearingTape(line);
            DrawArc(c, Periscope.OnTarget * PerDegree, 0, Mathf.Tau, 40, new Color(line, 0.35f), 1f);
            if (Scope.Focus > 0f) DrawArc(c, Periscope.OnTarget * PerDegree, -Mathf.Pi / 2f, -Mathf.Pi / 2f + Mathf.Tau * Scope.Focus, 40, Warm, 2f);
        }
        else DrawCircle(c, r, new Color("070a07"));
        for (int i = 0; i < 4; i++) DrawArc(c, r - 4f - i * 7f, 0, Mathf.Tau, 72, new Color(0, 0, 0, 0.42f - i * 0.1f), 8f);
        DrawArc(c, r + 62f, 0, Mathf.Tau, 96, CrtSkin.Ink, 124f);
        DrawArc(c, r + 3f, 0, Mathf.Tau, 96, CrtSkin.Steel3, 5f);
        DrawArc(c, r + 6f, 0, Mathf.Tau, 96, CrtSkin.Steel1, 2f);
        for (int i = 0; i < 12; i++) DrawCircle(c + Vector2.FromAngle(i * Mathf.Tau / 12f) * (r + 4f), 1.6f, CrtSkin.Steel6);
    }

    /// <summary>The same bearings as the ring of the radar, along the top of the glass.</summary>
    void BearingTape(Color line)
    {
        const float y = 34f;
        for (int d = Mathf.CeilToInt((Scope.Bearing - 13f) / 5f) * 5; d <= Scope.Bearing + 13f; d += 5)
        {
            float x = Mid + (d - Scope.Bearing) * PerDegree;
            DrawLine(new Vector2(x, y), new Vector2(x, y + (d % 10 == 0 ? 7 : 4)), line, 1f);
            if (d % 10 == 0) DrawString(CrtSkin.Mono, new Vector2(x - 8, y - 2), $"{Mathf.PosMod(d, 360):000}", HorizontalAlignment.Left, -1, 9, line);
        }
    }
}
