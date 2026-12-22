using System.Collections.Generic;
using Godot;

namespace IronCoffin.Core;

public readonly record struct GridPos(int Deck, int X, int Y)
{
    public Vector2I Cell => new(X, Y);
    public static GridPos Of(int deck, Vector2I c) => new(deck, c.X, c.Y);
}

/// <summary>A* across one or more stacked deck grids. Lift tiles ('L') link to the same cell on adjacent decks.</summary>
public static class Pathfinder
{
    const float LiftCost = 4f;
    static readonly (int dx, int dy, float cost)[] Dirs =
    {
        (1, 0, 1f), (-1, 0, 1f), (0, 1, 1f), (0, -1, 1f),
        (1, 1, 1.414f), (1, -1, 1.414f), (-1, 1, 1.414f), (-1, -1, 1.414f),
    };

    public static List<GridPos> FindPath(IReadOnlyList<DeckGrid> decks, GridPos start, GridPos goal)
    {
        var result = new List<GridPos>();
        if (!Valid(decks, start) || !Valid(decks, goal)) return result;
        if (start == goal) { result.Add(goal); return result; }

        var open = new PriorityQueue<GridPos, float>();
        var came = new Dictionary<GridPos, GridPos>();
        var g = new Dictionary<GridPos, float> { [start] = 0f };
        open.Enqueue(start, H(start, goal));

        while (open.Count > 0)
        {
            var cur = open.Dequeue();
            if (cur == goal)
            {
                for (var n = goal; n != start; n = came[n]) result.Add(n);
                result.Reverse();
                return result;
            }
            float gc = g[cur];
            foreach (var (next, cost) in Neighbours(decks, cur, goal))
            {
                float ng = gc + cost;
                if (g.TryGetValue(next, out var old) && old <= ng) continue;
                g[next] = ng;
                came[next] = cur;
                open.Enqueue(next, ng + H(next, goal));
            }
        }
        return result; // empty = unreachable
    }

    static bool Valid(IReadOnlyList<DeckGrid> decks, GridPos p) =>
        p.Deck >= 0 && p.Deck < decks.Count && decks[p.Deck].Walkable(p.X, p.Y);

    static float H(GridPos a, GridPos b) =>
        Mathf.Abs(a.X - b.X) + Mathf.Abs(a.Y - b.Y) + Mathf.Abs(a.Deck - b.Deck) * LiftCost * 2f;

    static IEnumerable<(GridPos, float)> Neighbours(IReadOnlyList<DeckGrid> decks, GridPos p, GridPos goal)
    {
        var d = decks[p.Deck];
        foreach (var (dx, dy, cost) in Dirs)
        {
            int nx = p.X + dx, ny = p.Y + dy;
            if (!d.Walkable(nx, ny)) continue;
            if (d.Reserved.Contains(new Vector2I(nx, ny)) && goal != new GridPos(p.Deck, nx, ny)) continue;
            if (dx != 0 && dy != 0 && (!d.Walkable(p.X + dx, p.Y) || !d.Walkable(p.X, p.Y + dy))) continue;
            yield return (new GridPos(p.Deck, nx, ny), cost);
        }
        if (d.At(p.X, p.Y) != 'L') yield break;
        foreach (int nd in new[] { p.Deck - 1, p.Deck + 1 })
            if (nd >= 0 && nd < decks.Count && decks[nd].At(p.X, p.Y) == 'L')
                yield return (new GridPos(nd, p.X, p.Y), LiftCost);
    }
}
