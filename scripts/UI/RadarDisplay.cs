using Godot;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>CRT radar scope, north up. Bearings, ranges and ground clutter are the very numbers the periscope draws from (Sights, Periscope,
/// Outside), so what stands at 213 here stands at 213 in the glass. Until somebody pings, a contact is only a smear; unmanned or silent = blind.
/// `Detailed` is the big one on the gunnery station.</summary>
public partial class RadarDisplay : Control
{
    public TankSim Sim;
    public Periscope Scope;
    public bool Detailed;
    /// <summary>The range at the edge of the glass.</summary>
    public const float Edge = 120f;
    float _sweep, _pingFor = 99f;
    /// <summary>Where the beam points, in radians (SonarEar listens to the big one).</summary>
    public float Sweep => _sweep;
    int _pings;
    readonly RandomNumberGenerator _rng = new();
    static readonly Color Green = UiKit.Phosphor, Dim = UiKit.PhosphorDim, Red = UiKit.Alarm;

    public override void _Ready() { if (CustomMinimumSize == Vector2.Zero) CustomMinimumSize = new Vector2(180, 180); }

    public override void _Process(double delta)
    {
        _sweep = Mathf.PosMod(_sweep + (float)delta * 2.1f, Mathf.Tau);
        _pingFor += (float)delta;
        if (Sim != null && _pings != Sim.Sights.Pings) { _pings = Sim.Sights.Pings; _pingFor = 0f; }
        QueueRedraw();
    }

    /// <summary>Where something at a bearing and range is drawn, from the middle of a glass with this radius.</summary>
    public static Vector2 Spot(float bearing, float range, float radius) => Vector2.FromAngle(Mathf.DegToRad(bearing - 90f)) * (radius * Mathf.Clamp(range / Edge, 0.05f, 1f));

    /// <summary>1 just after the beam has passed a bearing, fading to a glow before it comes round again.</summary>
    float Lit(float bearing) => 0.35f + 0.65f * Mathf.Pow(1f - Mathf.PosMod(_sweep - Mathf.DegToRad(bearing - 90f), Mathf.Tau) / Mathf.Tau, 2f);

    void Text(Vector2 at, string text, int size, Color c) => DrawString(CrtSkin.Mono, at, text, HorizontalAlignment.Left, -1, size, c);

    public override void _Draw()
    {
        if (Sim == null) return;
        var c = Size / 2f;
        float r = Mathf.Min(Size.X, Size.Y) / 2f - (Detailed ? 20f : 6f);
        DrawCircle(c, r + 2f, new Color(0.01f, 0.04f, 0.02f));
        DrawCircle(c, r, new Color(0.02f, 0.075f, 0.035f));
        Ring(c, r);
        if (!Sim.RadarOnline) { Snow(c, r); if (Detailed) Glass(c, r); ScopeWear.Cracks(this, c, r, Sim); return; }

        if (Sim.Sights.Swept) Ground(c, r);
        for (int i = 0; i < 26; i++) DrawLine(c, c + Vector2.FromAngle(_sweep - i * 0.03f) * r, new Color(Green, 0.16f * (1f - i / 26f)), 3f);
        DrawLine(c, c + Vector2.FromAngle(_sweep) * r, new Color(Green, 0.8f), 1.5f);
        if (_pingFor < 1.4f) DrawArc(c, r * _pingFor / 1.4f, 0, Mathf.Tau, 72, new Color(Green, 0.9f * (1f - _pingFor / 1.4f)), 2f);
        if (Sim.Sights.Swept && Scope != null) Wreckage(c, r);
        Contact(c, r);
        if (Sim.Story.GhostDay == Sim.Day && Time.GetTicksMsec() % 2600 < 1500)
        {
            // a return with a bearing and no range: somebody outside is feeding the set
            var g = c + Spot(Sim.Story.GhostBearing, 45f, r);
            DrawArc(g, 6f, 0, Mathf.Tau, 16, UiKit.Amber, 1f);
            Text(g + new Vector2(8, -6), "?", 12, UiKit.Amber);
        }
        if (Detailed) Glass(c, r);
        ScopeWear.Cracks(this, c, r, Sim);
        // the hull itself, bow up
        DrawColoredPolygon(new[] { c + new Vector2(0, -6), c + new Vector2(4, -1), c + new Vector2(3, 6), c + new Vector2(-3, 6), c + new Vector2(-4, -1) }, Green);
    }

    /// <summary>Range rings every 30 and a tick for every 10 degrees, with figures round the big one.</summary>
    void Ring(Vector2 c, float r)
    {
        for (int i = 1; i <= 4; i++) DrawArc(c, r * i / 4f, 0, Mathf.Tau, 72, new Color(Dim, i == 4 ? 1f : 0.55f), 1f);
        DrawLine(c - new Vector2(r, 0), c + new Vector2(r, 0), new Color(Dim, 0.4f), 1f);
        DrawLine(c - new Vector2(0, r), c + new Vector2(0, r), new Color(Dim, 0.4f), 1f);
        for (int d = 0; d < 360; d += Detailed ? 5 : 30)
        {
            var dir = Vector2.FromAngle(Mathf.DegToRad(d - 90f));
            DrawLine(c + dir * r, c + dir * (r - (d % 30 == 0 ? 9f : d % 10 == 0 ? 6f : 3f)), Dim, 1f);
            if (Detailed && d % 30 == 0) Text(c + dir * (r + 11f) + new Vector2(-9, 4), $"{d:000}", 10, Dim);
        }
        if (!Detailed) return;
        for (int i = 1; i <= 3; i++) Text(c + new Vector2(3, -r * i / 4f + 10), $"{i * 30}", 9, new Color(Dim, 0.9f));
    }

    /// <summary>Echoes off the ground itself: thick where the skyline in the scope stands high, nothing where it is open.</summary>
    void Ground(Vector2 c, float r)
    {
        string vista = Outside.Of(Sim);
        for (int i = 0; i < 120; i++)
        {
            float b = i * Outside.Step, h = Outside.Height(vista, b);
            if (h < 0.12f) continue;
            float lit = Lit(b), a0 = Mathf.DegToRad(b - 90f), a1 = Mathf.DegToRad(b + Outside.Step - 90f);
            float at = 96f - h * 22f + (i * 37 % 11 - 5); // tall ground is close ground
            DrawArc(c, r * at / Edge, a0, a1, 3, new Color(0.25f, 0.62f, 0.32f, 0.5f * lit), 2f + h * (Detailed ? 7f : 3f));
            for (int k = 0; k < (Detailed ? 3 : 1); k++)
            {
                float far = at + 5f + (i * 13 + k * 29) % 17;
                if (far < Edge - 2f) DrawRect(new Rect2(c + Vector2.FromAngle(Mathf.Lerp(a0, a1, (i * 7 + k * 3) % 10 / 10f)) * (r * far / Edge), new Vector2(2, 1)), new Color(0.3f, 0.7f, 0.35f, 0.45f * lit));
            }
        }
    }

    /// <summary>What stands about out there. Some of the things in the scope send nothing back.</summary>
    void Wreckage(Vector2 c, float r)
    {
        foreach (var f in Scope.Visible())
        {
            if (f.Target || f.What.Ghost || !ScopeArt.Shapes.TryGetValue(f.What.Shape, out var shape) || !shape.Echo) continue;
            var p = c + Spot(f.Bearing, f.Range, r);
            var col = new Color(Green, 0.8f * Lit(f.Bearing));
            DrawRect(new Rect2(p - new Vector2(3, 2), new Vector2(6, 4)), col);
            if (Detailed) Text(p + new Vector2(7, 4), Periscope.Seen(Sim, f.What.Id) ? "SEEN" : $"{f.Bearing:000}", 9, col);
        }
    }

    void Contact(Vector2 c, float r)
    {
        if (Sim.Sights.Now is not { } t) return;
        float lit = Lit(t.Bearing);
        if (!Sim.Sights.Plotted)
        {
            // raw return: the right side of the sky, and no more than that
            float mid = Mathf.DegToRad(Sonar.SmearAt(t) - 90f), half = Mathf.DegToRad(Sights.Smear / 2f);
            for (int i = 0; i < 4; i++) DrawArc(c, r * (0.5f + i * 0.1f), mid - half, mid + half, 18, new Color(Red, 0.16f + 0.14f * lit), 5f);
            Text(c + Vector2.FromAngle(mid) * r * 0.62f + new Vector2(-14, 4), Detailed ? "UNFIXED" : "?", Detailed ? 10 : 13, new Color(Red, 0.6f + 0.4f * lit));
            return;
        }
        var p = c + Spot(t.Bearing, t.Range, r);
        DrawCircle(p, 5f + 2f * lit, new Color(Red, 0.35f));
        DrawCircle(p, 3f, new Color(1f, 0.45f, 0.3f, 0.6f + 0.4f * lit));
        if (Sim.Sights.Marked) foreach (var (x, y) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) })
        {
            var q = p + new Vector2(x, y) * 10f;
            DrawLine(q, q - new Vector2(x * 5, 0), UiKit.Amber, 1.5f);
            DrawLine(q, q - new Vector2(0, y * 5), UiKit.Amber, 1.5f);
        }
        Text(p + new Vector2(12, -4), Detailed ? $"{t.Bearing:000} / {t.Range:0}" : $"{t.Range:0}", Detailed ? 11 : 10, Red);
        if (Detailed) Text(p + new Vector2(12, 8), t.Kind, 9, Red);
    }

    /// <summary>The slice of the horizon that is in the scope at this moment.</summary>
    void Glass(Vector2 c, float r)
    {
        if (Scope is not { Raised: true }) return;
        float half = Periscope.FieldOfView / 2f, a0 = Mathf.DegToRad(Scope.Bearing - half - 90f), a1 = Mathf.DegToRad(Scope.Bearing + half - 90f);
        var amber = new Color(UiKit.Amber, 0.55f);
        DrawLine(c + Vector2.FromAngle(a0) * 12f, c + Vector2.FromAngle(a0) * r, amber, 1f);
        DrawLine(c + Vector2.FromAngle(a1) * 12f, c + Vector2.FromAngle(a1) * r, amber, 1f);
        DrawArc(c, r - 2f, a0, a1, 16, amber, 3f);
        DrawDashedLine(c, c + Vector2.FromAngle(Mathf.DegToRad(Scope.Bearing - 90f)) * r, new Color(UiKit.Amber, 0.35f), 1f, 6f);
    }

    void Snow(Vector2 c, float r)
    {
        for (int i = 0; i < (Detailed ? 260 : 90); i++)
        {
            var p = c + new Vector2(_rng.RandfRange(-r, r), _rng.RandfRange(-r, r));
            if (p.DistanceTo(c) < r) DrawRect(new Rect2(p, new Vector2(2, 2)), new Color(0.3f, 0.6f, 0.35f, _rng.RandfRange(0.1f, 0.5f)));
        }
        Text(c + new Vector2(-48, -6), "RADAR BLIND", 14, Red);
        Text(c + new Vector2(-48, 12), Sim.SilentRunning ? "SILENT RUNNING" : Sim.RadarJammed ? "INTERFERENCE" : "UNMANNED", 11, UiKit.Amber);
    }
}
