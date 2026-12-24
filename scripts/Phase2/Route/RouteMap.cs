using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace IronCoffin.Phase2;

/// <summary>A place on the sector map. X runs 0 (where the hull stands) to 1 (the target), Y 0 to 1 across it.</summary>
public sealed record RouteNode(int Id, int Column, int Lane, float X, float Y, string Name, string Halt)
{
    /// <summary>The hull's start and the target are not stopping places.</summary>
    public bool CanHalt => Halt != "";
}

/// <summary>One stretch of road between two places.</summary>
public sealed record RouteLeg(int From, int To, string Ground, int Km)
{
    public Terrain Terrain => RouteData.Ground(Ground);
    /// <summary>Watches of walking (four to a day).</summary>
    public int Watches => Mathf.Max(1, Mathf.CeilToInt(Km / Terrain.Pace));
}

/// <summary>What a whole road adds up to.</summary>
public readonly record struct RouteSum(int Km, int Watches, int Halts, float Wear, float Heat, float Risk, int Difficulty, bool Rad)
{
    public string RiskWord => Risk < 0.45f ? "LOW" : Risk < 0.7f ? "MEDIUM" : Risk < 0.88f ? "HIGH" : "SEVERE";
}

/// <summary>A sector: places in columns between here and the target, joined by roads that never cross. Built from a seed with dice of its
/// own, so the same mission of the same run always has the same map and nothing in the simulation shifts. Pure: no scene, no state.</summary>
public sealed class RouteMap
{
    /// <summary>Watches the hull can walk before somebody has to stop and look it over.</summary>
    public const int Stretch = 4;

    /// <summary>A one-day march: one watch a leg, a halt at every place.</summary>
    public bool Brisk { get; private init; }
    public readonly List<RouteNode> Nodes = new();
    public readonly List<RouteLeg> Legs = new();
    List<Terrain> _grounds;
    public RouteNode Start => Nodes[0];
    public RouteNode Target => Nodes[^1];
    public RouteNode Node(int id) => Nodes[id];
    public IEnumerable<RouteLeg> From(int id) => Legs.Where(l => l.From == id);
    public RouteLeg Leg(int a, int b) => Legs.FirstOrDefault(l => l.From == a && l.To == b);

    /// <summary>`brisk` = a one-day march (every leg one watch, a halt at every place); `stops` = the kinds of place allowed on it (empty = all).</summary>
    public static RouteMap Build(int seed, int columns, string from, string target, bool brisk = false, string[] stops = null, string[] grounds = null)
    {
        var rng = new Random(seed);
        var map = new RouteMap { Brisk = brisk };
        // the ground and the stopping places of the descent turn up only where a mission asks for them, so every older map stays as it was
        map._grounds = RouteData.Terrains.Where(t => grounds is { Length: > 0 } ? grounds.Contains(t.Id) : !t.Deep).ToList();
        var places = RouteData.Halts.Where(h => stops is { Length: > 0 } ? stops.Contains(h.Id) : !h.Deep).ToList();
        var names = new HashSet<string>();
        map.Nodes.Add(new RouteNode(0, 0, 0, 0f, 0.5f, from, ""));
        var rows = new List<List<RouteNode>> { new() { map.Nodes[0] } };
        var kinds = new List<string>();
        for (int c = 1; c <= columns; c++)
        {
            var row = new List<RouteNode>();
            int lanes = c == 1 ? 3 : 2 + rng.Next(2);
            for (int i = 0; i < lanes; i++)
            {
                // every kind of stopping place turns up once before any comes back
                var fresh = places.Where(h => !kinds.Contains(h.Id)).ToList();
                var kind = Weighted(rng, fresh.Count > 0 ? fresh : places, h => h.Weight);
                if (fresh.Count <= 1) kinds.Clear();
                kinds.Add(kind.Id);
                var free = kind.Places.Where(p => !names.Contains(p)).ToList();
                string name = free.Count > 0 ? free[rng.Next(free.Count)] : $"{kind.Name} {map.Nodes.Count}";
                names.Add(name);
                float x = (c + (float)(rng.NextDouble() - 0.5) * 0.36f) / (columns + 1), y = (i + 0.5f + (float)(rng.NextDouble() - 0.5) * 0.4f) / lanes;
                var node = new RouteNode(map.Nodes.Count, c, i, x, y, name, kind.Id);
                map.Nodes.Add(node);
                row.Add(node);
            }
            rows.Add(row);
        }
        var end = new RouteNode(map.Nodes.Count, columns + 1, 0, 1f, 0.5f, target, "");
        map.Nodes.Add(end);
        rows.Add(new() { end });
        for (int c = 0; c + 1 < rows.Count; c++) map.Join(rng, rows[c], rows[c + 1]);
        return map;
    }

    /// <summary>Roads from one column to the next: everybody has a way on and a way in, and no two roads cross.</summary>
    void Join(Random rng, List<RouteNode> a, List<RouteNode> b)
    {
        var pairs = new List<(int i, int j)>();
        for (int i = 0; i < a.Count; i++) pairs.Add((i, a.Count == 1 ? 0 : Mathf.RoundToInt(i * (b.Count - 1f) / (a.Count - 1f))));
        for (int j = 0; j < b.Count; j++) if (pairs.All(p => p.j != j)) Try(pairs, b.Count == 1 ? 0 : Mathf.RoundToInt(j * (a.Count - 1f) / (b.Count - 1f)), j);
        // and a few more, so that there is something to choose at every stop
        for (int i = 0; i < a.Count; i++)
            foreach (int step in rng.Next(2) == 0 ? new[] { -1, 1 } : new[] { 1, -1 })
            {
                int near = pairs.First(p => p.i == i).j + step;
                if (near >= 0 && near < b.Count && rng.NextDouble() < 0.6) Try(pairs, i, near);
            }
        foreach (var group in pairs.OrderBy(p => p.i).ThenBy(p => p.j).GroupBy(p => p.i))
        {
            var used = new HashSet<string>();
            foreach (var (i, j) in group)
            {
                // roads near the middle of the map are short and busy, the ones round the outside long and quiet
                float edge = Mathf.Abs((a[i].Y + b[j].Y) / 2f - 0.5f) * 2f;
                var pool = _grounds.Where(t => !used.Contains(t.Id)).ToList();
                if (pool.Count == 0) pool = _grounds;
                var ground = Weighted(rng, pool, t => t.Weight * Mathf.Lerp(0.4f + t.Risk * 4f, 1.7f - t.Risk * 3.2f, edge));
                used.Add(ground.Id);
                int km = Mathf.RoundToInt(11f + 10f * edge + (float)rng.NextDouble() * 9f);
                if (Brisk) km = Mathf.Min(km, Mathf.FloorToInt(ground.Pace));
                Legs.Add(new RouteLeg(a[i].Id, b[j].Id, ground.Id, km));
            }
        }
    }

    static void Try(List<(int i, int j)> pairs, int i, int j)
    {
        if (pairs.Contains((i, j)) || pairs.Any(p => p.i < i && p.j > j || p.i > i && p.j < j)) return;
        pairs.Add((i, j));
    }

    static T Weighted<T>(Random rng, List<T> from, Func<T, float> weight)
    {
        float roll = (float)rng.NextDouble() * from.Sum(weight);
        foreach (var x in from) { roll -= weight(x); if (roll < 0f) return x; }
        return from[^1];
    }

    // ---------- reading it ----------
    /// <summary>Every road from a place to the target, as lists of places.</summary>
    public List<List<int>> Roads(int from)
    {
        var found = new List<List<int>>();
        void Walk(List<int> so)
        {
            if (so[^1] == Target.Id) { found.Add(new List<int>(so)); return; }
            foreach (var l in From(so[^1])) { so.Add(l.To); Walk(so); so.RemoveAt(so.Count - 1); }
        }
        Walk(new List<int> { from });
        return found;
    }

    public List<RouteLeg> LegsOf(IReadOnlyList<int> road) => Enumerable.Range(0, Mathf.Max(0, road.Count - 1)).Select(i => Leg(road[i], road[i + 1])).ToList();
    public bool Complete(IReadOnlyList<int> road) => road.Count > 0 && road[^1] == Target.Id;

    /// <summary>Where the crew must stop and look the hull over: the last place that can be reached before a stretch gets too long.
    /// `walked` = watches since the last halt already behind it. A short road needs none.</summary>
    public HashSet<int> MustHalt(IReadOnlyList<int> road, int walked = 0)
    {
        var stops = new HashSet<int>();
        int since = walked;
        for (int i = 0; i + 1 < road.Count; i++)
        {
            int next = Leg(road[i], road[i + 1]).Watches;
            if (i > 0 && (Brisk || since + next > Stretch)) { stops.Add(road[i]); since = 0; }
            since += next;
        }
        return stops;
    }

    public RouteSum Sum(IReadOnlyList<int> road, int walked = 0)
    {
        var legs = LegsOf(road);
        if (legs.Count == 0) return default;
        int watches = legs.Sum(l => l.Watches);
        float clear = legs.Aggregate(1f, (p, l) => p * Mathf.Pow(1f - l.Terrain.Risk, l.Watches));
        return new RouteSum(legs.Sum(l => l.Km), watches, MustHalt(road, walked).Count, legs.Sum(l => l.Terrain.Wear * l.Watches), legs.Sum(l => l.Terrain.Heat * l.Watches),
            1f - clear, legs.Max(l => l.Terrain.Difficulty), legs.Any(l => l.Terrain.Rad));
    }

    public List<int> Shortest(int from) => Roads(from).OrderBy(r => Sum(r).Watches).ThenBy(r => Sum(r).Km).First();
    public List<int> Safest(int from) => Roads(from).OrderBy(r => Sum(r).Risk).ThenBy(r => Sum(r).Wear).ThenBy(r => Sum(r).Km).First();
}
