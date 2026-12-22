using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>The sector map itself, drawn on a tube: places, the roads between them with the ground each one crosses, the road that has been
/// set, and the hologram of the hull walking along it (HoloTrack says where, HoloWalker draws it). An instrument, not a window: everything on it comes from old surveys.</summary>
public partial class RouteView : Control
{
    public March March;
    public Action<int> Picked;
    /// <summary>What the hull is doing, how much of the present watch has gone by, and her walking rhythm: all the hologram goes by.</summary>
    public HullState Motion;
    public float Into;
    public WalkCycle Walk;
    public readonly HoloTrack Track = new();
    int _over = -1;
    float _t;
    const float Reach = 24f;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        ClipContents = true;
        GuiInput += e =>
        {
            if (e is InputEventMouseMotion m) _over = Under(m.Position);
            else if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } b && Under(b.Position) is var n and >= 0) Picked?.Invoke(n);
        };
        MouseExited += () => _over = -1;
    }

    public Vector2 At(RouteNode n) => new(Mathf.Lerp(64f, Size.X - 84f, n.X), Mathf.Lerp(52f, Size.Y - 62f, n.Y));
    /// <summary>The place under the pointer, or -1.</summary>
    public int Under(Vector2 p) => March?.Map?.Nodes.Where(n => At(n).DistanceTo(p) < Reach).OrderBy(n => At(n).DistanceTo(p)).Select(n => n.Id).DefaultIfEmpty(-1).First() ?? -1;
    public int Over => _over;

    public override void _Process(double delta) { if (!IsVisibleInTree()) return; _t += (float)delta; Track.Tick(March, Motion, Into, Walk); QueueRedraw(); }

    public static Color RiskColour(float risk) => risk < 0.14f ? CrtSkin.Crt3 : risk < 0.26f ? CrtSkin.Amber3 : risk < 0.38f ? CrtSkin.Amber1.Lightened(0.15f) : CrtSkin.BloodLit;

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(0.010f, 0.035f, 0.020f));
        for (float x = 0; x < Size.X; x += 40f) DrawLine(new Vector2(x, 0), new Vector2(x, Size.Y), new Color(CrtSkin.Crt1, 0.22f));
        for (float y = 0; y < Size.Y; y += 40f) DrawLine(new Vector2(0, y), new Vector2(Size.X, y), new Color(CrtSkin.Crt1, 0.22f));
        if (March?.Map is not { } map) return;
        Contours(map);
        var plan = March.Plan;
        var next = March.Complete ? new HashSet<int>() : March.Next.ToHashSet();
        bool OnRoad(RouteLeg l) => plan.Zip(plan.Skip(1)).Any(p => p.First == l.From && p.Second == l.To);
        // roads: the ones nobody is asking about stay dim, the road and its next steps carry their figures
        var loud = map.Legs.Where(l => OnRoad(l) || l.From == plan[^1] && next.Contains(l.To) || _over >= 0 && (l.To == _over || l.From == _over)).ToHashSet();
        Behind(map);
        foreach (var l in map.Legs.OrderBy(l => loud.Contains(l))) Road(map, l, OnRoad(l), loud.Contains(l));
        var used = new List<Rect2>(map.Nodes.Select(n => new Rect2(At(n) - new Vector2(42, March.Halts.Contains(n.Id) ? 34 : 18), new Vector2(84, March.Halts.Contains(n.Id) ? 68 : 52))));
        var her = Walker(map);
        used.Add(her.body); used.Add(her.plate);
        foreach (var l in map.Legs.Where(loud.Contains).OrderByDescending(OnRoad)) Figures(map, l, used, OnRoad(l));
        foreach (var n in map.Nodes) Place(n, plan.Contains(n.Id), next.Contains(n.Id));
        Hull(map);
        float sweep = _t * 90f % (Size.X + 200f) - 100f;
        DrawRect(new Rect2(sweep, 0, 46, Size.Y), new Color(CrtSkin.Crt3, 0.025f));
        DrawRect(new Rect2(Vector2.Zero, Size), CrtSkin.Crt1, false, 2f);
    }

    /// <summary>Faint height lines, the same every time for the same sector.</summary>
    void Contours(RouteMap map)
    {
        for (int i = 0; i < 7; i++)
        {
            var c = new Vector2((March.Mix(map.Legs.Count * 31 + map.Legs[0].Km, "x", i) % 1000) / 1000f * Size.X, (March.Mix(map.Legs[0].Km * 7, "y", i) % 1000) / 1000f * Size.Y);
            for (int r = 1; r <= 3; r++)
            {
                var ring = Enumerable.Range(0, 25).Select(k => { float a = k * Mathf.Tau / 24f; return c + new Vector2(Mathf.Cos(a) * 1.5f, Mathf.Sin(a)) * (r * 24f + 8f * Mathf.Sin(a * 3f + i)); }).ToArray();
                DrawPolyline(ring, new Color(CrtSkin.Crt1, 0.28f), 1f);
            }
        }
    }

    /// <summary>The road already walked: a plain worn line.</summary>
    void Behind(RouteMap map)
    {
        var walked = March.Trail.Append(March.At).Select(n => At(map.Node(n))).ToList();
        for (int i = 1; i < walked.Count; i++) DrawLine(walked[i - 1], walked[i], new Color(CrtSkin.Amber1, 0.55f), 5f);
        if (March.Leg is { } leg && Track.On(March) is var (from, _, along) && from == leg.From && along > 0f) DrawLine(At(map.Node(leg.From)), At(map.Node(leg.From)).Lerp(At(map.Node(leg.To)), along), new Color(CrtSkin.Amber1, 0.55f), 5f);
    }

    void Road(RouteMap map, RouteLeg l, bool on, bool loud)
    {
        Vector2 a = At(map.Node(l.From)), b = At(map.Node(l.To)), dir = (b - a).Normalized();
        a += dir * 17f; b -= dir * 17f;
        var c = RiskColour(l.Terrain.Risk);
        if (on) DrawLine(a, b, new Color(c, 0.22f), 11f);
        float len = a.DistanceTo(b), run = on ? _t * 22f % 16f : 0f;
        for (float d = run; d < len; d += 16f) DrawLine(a + dir * d, a + dir * Mathf.Min(len, d + (on ? 11f : 7f)), new Color(c, on ? 1f : loud ? 0.8f : 0.28f), on ? 3f : 2f);
        for (int i = 1; i <= 3; i++) Mark(a.Lerp(b, i / 4f) + dir.Orthogonal() * (i % 2 == 0 ? 15f : -15f), l.Terrain.Look, new Color(CrtSkin.Crt2, loud ? 0.75f : 0.3f));
    }

    /// <summary>A small sign for the kind of ground beside the road.</summary>
    void Mark(Vector2 p, string look, Color c)
    {
        void L(float x0, float y0, float x1, float y1) => DrawLine(p + new Vector2(x0, y0), p + new Vector2(x1, y1), c, 1.5f);
        switch (look)
        {
            case "dots": foreach (var d in new[] { new Vector2(-5, -2), new Vector2(0, 3), new Vector2(5, -3) }) DrawCircle(p + d, 1.4f, c); break;
            case "blocks": DrawRect(new Rect2(p + new Vector2(-6, -5), new Vector2(5, 9)), c, false, 1.5f); DrawRect(new Rect2(p + new Vector2(1, -2), new Vector2(5, 6)), c, false, 1.5f); break;
            case "ridges": L(-7, 4, -3, -5); L(-3, -5, 1, 4); L(0, 1, 3, -3); L(3, -3, 7, 4); break;
            case "waves": L(-7, 0, -3, -4); L(-3, -4, 1, 0); L(1, 0, 5, -4); L(-5, 5, -1, 1); L(-1, 1, 3, 5); break;
            case "cracks": L(-6, -4, -1, 0); L(-1, 0, 1, 5); L(-1, 0, 6, -3); break;
            case "cross": L(-4, -5, 4, 5); L(4, -5, -4, 5); break;
            case "masts": L(-4, 5, -4, -6); L(-7, -3, -1, -3); L(4, 5, 4, -3); L(1, 0, 7, 0); break;
            default: L(-7, -2, 7, -2); L(-4, 3, 4, 3); break;
        }
    }

    /// <summary>Ground, distance and time beside a road, moved aside until it covers nothing.</summary>
    void Figures(RouteMap map, RouteLeg l, List<Rect2> used, bool on)
    {
        string a = l.Terrain.Name, b = $"{l.Km} km  {l.Watches} watch{(l.Watches == 1 ? "" : "es")}", c = $"DIFF {l.Terrain.Difficulty}/5  RISK {l.Terrain.RiskWord}";
        float w = Mathf.Max(CrtSkin.Mono.GetStringSize(a, fontSize: 12).X, CrtSkin.Mono.GetStringSize(c, fontSize: 11).X) + 10f;
        var size = new Vector2(Mathf.Max(w, CrtSkin.Mono.GetStringSize(b, fontSize: 11).X + 10f), 43f);
        Vector2 p0 = At(map.Node(l.From)), p1 = At(map.Node(l.To));
        var best = new Rect2(p0.Lerp(p1, 0.5f) - size / 2f, size);
        float least = float.MaxValue;
        foreach (float k in new[] { 0.5f, 0.42f, 0.58f, 0.34f, 0.66f })
            foreach (float dy in new[] { 0f, -30f, 30f, -42f, 42f, -56f, 56f, -70f, 70f, -84f, 84f })
            {
                var r = new Rect2(p0.Lerp(p1, k) + new Vector2(0, dy) - size / 2f, size);
                r.Position = r.Position.Clamp(new Vector2(4, 4), Size - size - new Vector2(4, 4));
                float bad = used.Sum(u => u.Grow(1f).Intersection(r).Area) * 10f + Mathf.Abs(dy) * 4f;
                if (bad < least) (least, best) = (bad, r);
            }
        used.Add(best);
        DrawRect(best, new Color(0.01f, 0.03f, 0.018f, 0.9f));
        DrawRect(best, new Color(RiskColour(l.Terrain.Risk), on ? 0.9f : 0.4f), false, 1f);
        Text(best.Position + new Vector2(5, 13), a, 12, on ? CrtSkin.Amber3 : CrtSkin.Crt3);
        Text(best.Position + new Vector2(5, 26), b, 11, CrtSkin.Crt3);
        Text(best.Position + new Vector2(5, 38), c, 11, RiskColour(l.Terrain.Risk));
    }

    void Text(Vector2 at, string s, int size, Color c) => DrawString(CrtSkin.Mono, at, s, fontSize: size, modulate: c);

    void Place(RouteNode n, bool on, bool next)
    {
        var p = At(n);
        bool target = n.Id == March.Map.Target.Id, stop = March.Halts.Contains(n.Id), must = March.Must.Contains(n.Id);
        var c = on ? CrtSkin.Amber3 : next ? CrtSkin.Crt3 : CrtSkin.Crt2;
        if (next && !on) DrawArc(p, 17f + 2f * Mathf.Sin(_t * 5f), 0f, Mathf.Tau, 28, new Color(CrtSkin.Crt3, 0.7f), 1.5f);
        if (_over == n.Id) DrawCircle(p, 18f, new Color(c, 0.16f));
        DrawCircle(p, 12f, new Color(0.01f, 0.03f, 0.018f));
        DrawArc(p, 12f, 0f, Mathf.Tau, 24, c, 2f);
        if (stop) DrawArc(p, 16f, 0f, Mathf.Tau, 8, must ? CrtSkin.Amber3 : CrtSkin.Crt3, 2.5f);
        void L(float x0, float y0, float x1, float y1) => DrawLine(p + new Vector2(x0, y0), p + new Vector2(x1, y1), c, 2f);
        if (target) { L(-8, 0, 8, 0); L(0, -8, 0, 8); DrawArc(p, 5f, 0f, Mathf.Tau, 16, CrtSkin.BloodLit, 2f); }
        else switch (n.Halt)
        {
            case "shelter": L(-6, 5, 0, -6); L(0, -6, 6, 5); break;
            case "bunker": L(-6, 4, -6, -2); L(-6, -2, 6, -2); L(6, -2, 6, 4); L(-6, 4, 6, 4); break;
            case "wreck": L(-5, -5, 5, 5); L(5, -5, -5, 5); break;
            case "market": L(-6, -3, 6, -3); L(-4, -3, -4, 5); L(4, -3, 4, 5); L(-6, -3, 0, -7); L(0, -7, 6, -3); break;
            case "spring": L(0, -7, -4, 1); L(0, -7, 4, 1); DrawArc(p + new Vector2(0, 1), 4f, 0f, Mathf.Pi, 10, c, 2f); break;
        }
        float w = CrtSkin.Mono.GetStringSize(n.Name, fontSize: 12).X;
        float x = Mathf.Clamp(p.X - w / 2f, 4f, Size.X - w - 4f);
        Text(new Vector2(x, p.Y + 30f), n.Name, 12, target ? CrtSkin.BloodLit : c);
        if (stop) { string s = must ? "HALT REQUIRED" : "HALT"; Text(new Vector2(p.X - CrtSkin.Mono.GetStringSize(s, fontSize: 10).X / 2f, p.Y - 21f), s, 10, must ? CrtSkin.Amber3 : CrtSkin.Crt3); }
    }

    /// <summary>The walker's own ground on the map, and the plate with her name: above her, or beside her where the glass ends.</summary>
    (Vector2 at, Vector2 dir, Rect2 body, Rect2 plate) Walker(RouteMap map)
    {
        var (from, to, along) = Track.On(March);
        Vector2 a = At(map.Node(from)), b = At(map.Node(to));
        if (from == to && March.Leg is { } ahead) b = At(map.Node(ahead.To)); // standing: she faces the road she will take
        else if (from == to && March.Trail.Count > 0) a = b - (b - At(map.Node(March.Trail[^1])));
        var dir = b.IsEqualApprox(a) ? Vector2.Right : (b - a).Normalized();
        var at = from == to ? At(map.Node(from)) : a.Lerp(b, along);
        var body = new Rect2(at - new Vector2(HoloWalker.Reach, HoloWalker.Height), new Vector2(2f * HoloWalker.Reach, HoloWalker.Height + 10f));
        var size = new Vector2(CrtSkin.Mono.GetStringSize(Lore.Designation, fontSize: 11).X + 10f, 29f);
        var plate = new Rect2(at.X - size.X / 2f, body.Position.Y - size.Y - 3f, size);
        if (plate.Position.Y < 4f) plate.Position = new Vector2(body.End.X + 4f, Mathf.Max(4f, body.Position.Y));
        plate.Position = plate.Position.Clamp(new Vector2(4f, 4f), Size - size - new Vector2(4f, 4f));
        return (at, dir, body, plate);
    }

    void Hull(RouteMap map)
    {
        var (at, dir, _, plate) = Walker(map);
        bool lit = Track.State != HoloState.Silent;
        HoloWalker.Draw(this, at, dir, Track.Gait, Track.Step, _t, lit);
        DrawRect(plate, new Color(0.01f, 0.03f, 0.018f, 0.9f));
        DrawRect(plate, new Color(CrtSkin.Crt3, 0.55f), false, 1f);
        Text(plate.Position + new Vector2(5, 12), Lore.Designation, 11, CrtSkin.Crt3);
        Text(plate.Position + new Vector2(5, 24), Track.Label, 10, Track.State == HoloState.Silent ? CrtSkin.BloodLit : Track.State is HoloState.Walking ? CrtSkin.Crt3 : CrtSkin.Amber3);
    }
}
