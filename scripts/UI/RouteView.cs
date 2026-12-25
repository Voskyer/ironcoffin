using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>The sector map itself, drawn on a tube: the country (RouteTerrain), the places, the winding roads between them (RoadShape), the
/// road that has been set, and the hologram of the hull walking along it (HoloTrack says where, HoloWalker draws it). An instrument, not a window: everything on it comes from old surveys.</summary>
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
    readonly RouteTerrain _land = new();
    RouteMap _laid;
    Vector2 _for;
    /// <summary>The bends of the roads on this map, and the country under them.</summary>
    public RoadShape Shape { get; private set; }
    public RouteTerrain Land => _land;
    /// <summary>Something found beside the road, drawn on it for as long as this gives a place (0-1 along the first road out) and a name.</summary>
    public Func<(float along, string picture, string name)?> Beside;

    public override void _Ready()
    {
        AddChild(_land);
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

    /// <summary>Lay the bends and the country once for a map; again only when the map or the glass changes.</summary>
    public void Survey()
    {
        if (March?.Map is not { } map || map == _laid && _for == Size) return;
        (_laid, _for) = (map, Size);
        _land.Size = Size;
        Shape = new RoadShape(map, At);
        _land.Lay(map, Shape, March.Mission.Layer, Size, map.Nodes.Select(At).ToList());
    }

    /// <summary>The place under the pointer, or -1.</summary>
    public int Under(Vector2 p) => March?.Map?.Nodes.Where(n => At(n).DistanceTo(p) < Reach).OrderBy(n => At(n).DistanceTo(p)).Select(n => n.Id).DefaultIfEmpty(-1).First() ?? -1;
    public int Over => _over;

    public override void _Process(double delta) { if (!IsVisibleInTree()) return; _t += (float)delta; Track.Tick(March, Motion, Into, Walk); QueueRedraw(); }

    public static Color RiskColour(float risk) => risk < 0.14f ? CrtSkin.Crt3 : risk < 0.26f ? CrtSkin.Amber3 : risk < 0.38f ? CrtSkin.Amber1.Lightened(0.15f) : CrtSkin.BloodLit;

    public override void _Draw()
    {
        if (March?.Map is not { } map) return;
        Survey();
        var plan = March.Plan;
        var next = March.Complete ? new HashSet<int>() : March.Next.ToHashSet();
        bool OnRoad(RouteLeg l) => plan.Zip(plan.Skip(1)).Any(p => p.First == l.From && p.Second == l.To);
        // roads: the ones nobody is asking about stay dim, the road and its next steps carry their figures
        var loud = map.Legs.Where(l => OnRoad(l) || l.From == plan[^1] && next.Contains(l.To) || _over >= 0 && (l.To == _over || l.From == _over)).ToHashSet();
        Behind(map);
        foreach (var l in map.Legs.OrderBy(l => loud.Contains(l))) Road(l, OnRoad(l), loud.Contains(l));
        var used = new List<Rect2>(map.Nodes.Select(n => new Rect2(At(n) - new Vector2(42, March.Halts.Contains(n.Id) ? 34 : 18), new Vector2(84, March.Halts.Contains(n.Id) ? 68 : 52))));
        var her = Walker(map);
        used.Add(her.body); used.Add(her.plate);
        Found(map, used);
        Cartouche(used);
        foreach (var l in map.Legs.Where(loud.Contains).OrderByDescending(OnRoad)) Figures(map, l, used, OnRoad(l));
        foreach (var n in map.Nodes) Place(n, plan.Contains(n.Id), next.Contains(n.Id));
        Hull(map);
        float sweep = _t * 90f % (Size.X + 200f) - 100f;
        DrawRect(new Rect2(sweep, 0, 46, Size.Y), new Color(CrtSkin.Crt3, 0.025f));
        DrawRect(new Rect2(Vector2.Zero, Size), _land.Look.Tint.Darkened(0.4f), false, 2f);
    }

    /// <summary>The road already walked: a plain worn line.</summary>
    void Behind(RouteMap map)
    {
        var worn = new Color(CrtSkin.Amber1, 0.75f);
        var walked = March.Trail.Append(March.At).ToList();
        for (int i = 1; i < walked.Count; i++) if (Shape.Line(walked[i - 1], walked[i]) is { } line) DrawPolyline(line, worn, 6f);
        if (March.Leg is { } leg && Track.On(March) is var (from, _, along) && from == leg.From && along > 0f && Shape.Part(leg.From, leg.To, 0f, along) is { Length: > 1 } part) DrawPolyline(part, worn, 6f);
    }

    void Road(RouteLeg l, bool on, bool loud)
    {
        float len = Shape.Length(l.From, l.To), edge = Mathf.Min(17f, len / 3f);
        var c = RiskColour(l.Terrain.Risk);
        Vector2[] Part(float a, float b) => Shape.Part(l.From, l.To, a / len, b / len);
        // a dark bed first, so that a road reads over any ground
        DrawPolyline(Part(edge, len - edge), new Color(0.02f, 0.02f, 0.02f, on ? 0.85f : loud ? 0.75f : 0.5f), on ? 9f : 7f);
        if (on) DrawPolyline(Part(edge, len - edge), new Color(c, 0.22f), 13f);
        for (float d = edge + (on ? _t * 22f % 16f : 0f); d < len - edge; d += 16f)
            if (Part(d, Mathf.Min(len - edge, d + (on ? 11f : 7f))) is { Length: > 1 } dash) DrawPolyline(dash, new Color(c, on ? 1f : loud ? 0.9f : 0.5f), on ? 3f : 2f);
    }

    /// <summary>The number and name of the circle, in the corner the roads leave free, and whatever stands beside the road.</summary>
    void Cartouche(List<Rect2> used)
    {
        var m = March.Mission;
        string a = m.Layer > 0 ? $"CIRCLE {March.Roman(m.Layer)}" : "STANDING ORDER", b = m.Layer > 0 ? $"{m.Circle}: {m.LayerName}" : m.Title;
        var size = new Vector2(Mathf.Max(CrtSkin.Display.GetStringSize(a, fontSize: 13).X, CrtSkin.Mono.GetStringSize(b, fontSize: 11).X) + 16f, 38f);
        var r = new[] { new Vector2(24, 24), new Vector2(24, Size.Y - size.Y - 24) }.Select(p => new Rect2(p, size)).OrderBy(q => used.Sum(u => u.Intersection(q).Area)).First();
        used.Add(r);
        DrawRect(r, new Color(0.02f, 0.02f, 0.02f, 0.88f));
        DrawRect(r, _land.Look.Tint, false, 1.5f);
        DrawRect(r.Grow(-3f), new Color(_land.Look.Tint, 0.4f), false, 1f);
        DrawString(CrtSkin.Display, r.Position + new Vector2(8, 17), a, fontSize: 13, modulate: _land.Look.Tint);
        Text(r.Position + new Vector2(8, 31), b, 11, _land.Look.Tint);
    }

    /// <summary>What has been found beside the road.</summary>
    void Found(RouteMap map, List<Rect2> used)
    {
        if (Beside?.Invoke() is not var (along, picture, name) || March.Trail.Append(March.At).Concat(March.Plan.Skip(1)).Take(2).ToList() is not { Count: 2 } first || Shape.Line(first[0], first[1]) == null) return;
        var (at, _) = Shape.On(first[0], first[1], along);
        var t = Art.Tex(picture);
        at += new Vector2(0, at.Y > Size.Y / 2f ? 62f : -14f);
        DrawTexture(t, at - new Vector2(t.GetWidth() / 2f, t.GetHeight()));
        float w = CrtSkin.Mono.GetStringSize(name, fontSize: 11).X;
        var r = new Rect2(at + new Vector2(-w / 2f - 4f, 1f), new Vector2(w + 8f, 14f));
        DrawRect(r, new Color(0.02f, 0.02f, 0.02f, 0.85f));
        Text(r.Position + new Vector2(4, 11), name, 11, CrtSkin.Amber3);
        used.Add(r); used.Add(new Rect2(at - new Vector2(t.GetWidth() / 2f, t.GetHeight()), t.GetSize()));
    }

    /// <summary>Ground, distance and time beside a road, moved aside until it covers nothing.</summary>
    void Figures(RouteMap map, RouteLeg l, List<Rect2> used, bool on)
    {
        string a = l.Terrain.Name, b = $"{l.Km} km  {l.Watches} watch{(l.Watches == 1 ? "" : "es")}", c = $"DIFF {l.Terrain.Difficulty}/5  RISK {l.Terrain.RiskWord}";
        float w = Mathf.Max(CrtSkin.Mono.GetStringSize(a, fontSize: 12).X, CrtSkin.Mono.GetStringSize(c, fontSize: 11).X) + 10f;
        var size = new Vector2(Mathf.Max(w, CrtSkin.Mono.GetStringSize(b, fontSize: 11).X + 10f), 43f);
        Vector2 On(float k) => Shape.On(l.From, l.To, k).at;
        var best = new Rect2(On(0.5f) - size / 2f, size);
        float least = float.MaxValue;
        foreach (float k in new[] { 0.5f, 0.42f, 0.58f, 0.34f, 0.66f })
            foreach (float dy in new[] { 0f, -30f, 30f, -42f, 42f, -56f, 56f, -70f, 70f, -84f, 84f })
            {
                var r = new Rect2(On(k) + new Vector2(0, dy) - size / 2f, size);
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
            case not ("" or "spring"): L(-5, 5, -5, -1); L(-5, -1, 0, -6); L(0, -6, 5, -1); L(5, -1, 5, 5); L(-1, 5, -1, 1); break; // the halts below: a door in something
            case "spring": L(0, -7, -4, 1); L(0, -7, 4, 1); DrawArc(p + new Vector2(0, 1), 4f, 0f, Mathf.Pi, 10, c, 2f); break;
        }
        float w = CrtSkin.Mono.GetStringSize(n.Name, fontSize: 12).X;
        float x = Mathf.Clamp(p.X - w / 2f, 4f, Size.X - w - 4f);
        DrawRect(new Rect2(x - 3f, p.Y + 19f, w + 6f, 15f), new Color(0.02f, 0.02f, 0.02f, 0.72f));
        Text(new Vector2(x, p.Y + 30f), n.Name, 12, target ? CrtSkin.BloodLit : c);
        if (stop) { string s = must ? "HALT REQUIRED" : "HALT"; Text(new Vector2(p.X - CrtSkin.Mono.GetStringSize(s, fontSize: 10).X / 2f, p.Y - 21f), s, 10, must ? CrtSkin.Amber3 : CrtSkin.Crt3); }
    }

    /// <summary>Where she is drawn and the way she faces (for the tests too).</summary>
    public (Vector2 at, Vector2 dir) Walker() { var w = Walker(March.Map); return (w.at, w.dir); }

    /// <summary>The walker's own ground on the map, and the plate with her name: above her, or beside her where the glass ends.</summary>
    (Vector2 at, Vector2 dir, Rect2 body, Rect2 plate) Walker(RouteMap map)
    {
        var (from, to, along) = Track.On(March);
        var (at, dir) = from != to ? Shape.On(from, to, along)
            : March.Leg is { } ahead ? Shape.On(ahead.From, ahead.To, 0f)             // standing: she faces the road she will take
            : March.Trail.Count > 0 ? Shape.On(March.Trail[^1], from, 1f) : (At(map.Node(from)), Vector2.Right);
        if (dir == Vector2.Zero) (at, dir) = (At(map.Node(from)), Vector2.Right);
        var body = new Rect2(at - new Vector2(HoloWalker.Reach, HoloWalker.Height), new Vector2(2f * HoloWalker.Reach, HoloWalker.Height + 10f));
        var size = new Vector2(CrtSkin.Mono.GetStringSize(Lore.Designation, fontSize: 11).X + 10f, 29f);
        // above her, beside her or under her: wherever it hides no place and no name
        var signs = map.Nodes.Select(n => new Rect2(At(n) - new Vector2(46, 16), new Vector2(92, 52))).ToList();
        var plate = new[] { new Vector2(at.X - size.X / 2f, body.Position.Y - size.Y - 3f), new Vector2(body.End.X + 4f, body.Position.Y), new Vector2(body.Position.X - size.X - 4f, body.Position.Y), new Vector2(at.X - size.X / 2f, body.End.Y + 3f) }
            .Select(p => new Rect2(p.Clamp(new Vector2(4f, 4f), Size - size - new Vector2(4f, 4f)), size))
            .OrderBy(r => signs.Sum(n => n.Intersection(r).Area) + r.Intersection(body).Area * 3f).First();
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
