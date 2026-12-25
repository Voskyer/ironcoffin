using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace IronCoffin.Phase2;

/// <summary>The line a stretch of road really takes across the map: round the hills and along the edge of the bogs, never straight.
/// Worked out from the run's own places and nothing else, so the same map always has the same bends. Every curve starts and ends exactly on
/// its two places, keeps clear of every other place and never crosses another road (it is flattened until it does not). Drawing only:
/// kilometres and watches belong to RouteLeg.</summary>
public sealed class RoadShape
{
    const int Steps = 48;
    /// <summary>How far a road may swing out to one side, how much room it leaves round a place, and how near a shared place two roads may touch.</summary>
    const float Swing = 40f, Room = 27f, Fork = 30f;

    readonly Dictionary<(int, int), Vector2[]> _lines = new();
    readonly Dictionary<(int, int), float[]> _sums = new();

    public RoadShape(RouteMap map, Func<RouteNode, Vector2> at)
    {
        foreach (var l in map.Legs) _lines[(l.From, l.To)] = new[] { at(map.Node(l.From)), at(map.Node(l.To)) };
        foreach (var l in map.Legs)
        {
            var key = (l.From, l.To);
            var straight = _lines[key];
            int salt = l.Km * 7919 + l.From * 131 + l.To * 17 + l.Ground.Length;
            // both ways round are tried at each width, so a road squeezed on one side bends to the other
            for (float swing = Swing; swing > 2f; swing *= 0.8f)
            {
                var way = new[] { 1f, -1f }.Select(side => Bend(straight[0], straight[1], swing * side, salt))
                    .FirstOrDefault(c => Clear(map, l, c, at));
                if (way == null) continue;
                _lines[key] = way;
                break;
            }
        }
        foreach (var (key, line) in _lines)
        {
            var sums = new float[line.Length];
            for (int i = 1; i < line.Length; i++) sums[i] = sums[i - 1] + line[i].DistanceTo(line[i - 1]);
            _sums[key] = sums;
        }
    }

    /// <summary>Two slow bends and a small one, tied down at both ends.</summary>
    static Vector2[] Bend(Vector2 a, Vector2 b, float swing, int salt)
    {
        var across = (b - a).Normalized().Orthogonal();
        float R(int n) => (March.Mix(salt, "bend", n) & 0xFFFF) / 65535f;
        float phase = 0.5f * R(1), second = 0.45f + 0.35f * R(2), third = 0.12f + 0.12f * R(3), turn = R(4) * Mathf.Tau;
        var line = new Vector2[Steps + 1];
        for (int i = 0; i <= Steps; i++)
        {
            float t = i / (float)Steps, tie = Mathf.Sin(t * Mathf.Pi);
            float off = tie * (phase * 0.5f + second * Mathf.Sin(t * Mathf.Tau) + third * Mathf.Sin(t * Mathf.Tau * 2.5f + turn)) * swing;
            line[i] = a.Lerp(b, t) + across * off;
        }
        return line;
    }

    bool Clear(RouteMap map, RouteLeg l, Vector2[] c, Func<RouteNode, Vector2> at)
    {
        if (map.Nodes.Any(n => n.Id != l.From && n.Id != l.To && c.Any(p => p.DistanceTo(at(n)) < Room))) return false;
        foreach (var (key, other) in _lines)
        {
            if (key == (l.From, l.To)) continue;
            var shared = new[] { l.From, l.To }.Where(n => n == key.Item1 || n == key.Item2).Select(n => at(map.Node(n))).ToList();
            if (Cross(c, other, shared)) return false;
        }
        return true;
    }

    /// <summary>Do two lines cross anywhere but right beside a place they both lead to?</summary>
    public static bool Cross(Vector2[] a, Vector2[] b, IReadOnlyList<Vector2> shared)
    {
        for (int i = 1; i < a.Length; i++)
            for (int j = 1; j < b.Length; j++)
                if (Geometry2D.SegmentIntersectsSegment(a[i - 1], a[i], b[j - 1], b[j]) is { VariantType: Variant.Type.Vector2 } hit
                    && shared.All(s => s.DistanceTo(hit.AsVector2()) > Fork)) return true;
        return false;
    }

    public Vector2[] Line(int from, int to) => _lines.GetValueOrDefault((from, to));
    public float Length(int from, int to) => _sums.TryGetValue((from, to), out var s) ? s[^1] : 0f;
    public IEnumerable<Vector2> Every => _lines.Values.SelectMany(l => l);

    /// <summary>The point a share of the way along the road (by distance walked, so she never speeds up in a bend), and the way the road runs there.</summary>
    public (Vector2 at, Vector2 dir) On(int from, int to, float along)
    {
        if (!_lines.TryGetValue((from, to), out var line)) return default;
        var sums = _sums[(from, to)];
        float want = Mathf.Clamp(along, 0f, 1f) * sums[^1];
        int i = 1;
        while (i < line.Length - 1 && sums[i] < want) i++;
        float part = sums[i] - sums[i - 1];
        var at = line[i - 1].Lerp(line[i], part > 0f ? Mathf.Clamp((want - sums[i - 1]) / part, 0f, 1f) : 0f);
        // the heading is read over a stretch of road, not one short step, so the hull turns slowly
        var back = line[Mathf.Max(0, i - 4)];
        var front = line[Mathf.Min(line.Length - 1, i + 3)];
        return (at, (front - back).Normalized());
    }

    /// <summary>The part of the road between two shares of the way, as a line to draw.</summary>
    public Vector2[] Part(int from, int to, float a, float b)
    {
        if (!_lines.TryGetValue((from, to), out var line) || b <= a) return Array.Empty<Vector2>();
        var sums = _sums[(from, to)];
        return new[] { On(from, to, a).at }.Concat(line.Where((_, i) => sums[i] > a * sums[^1] && sums[i] < b * sums[^1])).Append(On(from, to, b).at).ToArray();
    }
}
