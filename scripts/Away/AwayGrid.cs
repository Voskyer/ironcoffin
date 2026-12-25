using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace IronCoffin.Away;

/// <summary>Where feet can go in a room off the hull: '.' is floor, '#' is wall, a letter is something standing on its cell.</summary>
public static class AwayGrid
{
    static readonly Vector2I[] Steps = { new(1, 0), new(0, 1), new(-1, 0), new(0, -1) };

    public static char At(RoomDef r, Vector2I c) => c.Y >= 0 && c.Y < r.Rows.Length && c.X >= 0 && c.X < r.Rows[c.Y].Length ? r.Rows[c.Y][c.X] : ' ';
    public static bool Floor(RoomDef r, Vector2I c) => At(r, c) is '.' or ',';
    public static int Width(RoomDef r) => r.Rows.Max(row => row.Length);

    /// <summary>A wall that stands behind the room is drawn tall; one between the room and the eye is a kerb, so that nobody is hidden.</summary>
    public static bool Tall(RoomDef r, Vector2I c) => Floor(r, c + new Vector2I(1, 0)) || Floor(r, c + new Vector2I(0, 1)) || Floor(r, c + new Vector2I(1, 1));

    /// <summary>Every floor cell that can be walked to, nearest first, with the cell it is reached from.</summary>
    static Dictionary<Vector2I, Vector2I> Flood(RoomDef r, Vector2I from, Func<Vector2I, bool> shut = null)
    {
        var came = new Dictionary<Vector2I, Vector2I> { [from] = from };
        var open = new Queue<Vector2I>();
        open.Enqueue(from);
        while (open.Count > 0)
        {
            var c = open.Dequeue();
            foreach (var d in Steps)
            {
                var n = c + d;
                if (came.ContainsKey(n) || !Floor(r, n) || shut != null && shut(n)) continue;
                came[n] = c;
                open.Enqueue(n);
            }
        }
        return came;
    }

    /// <summary>The cells to step on from one place to another, the first step first. To something that is not floor: to the floor beside it.</summary>
    public static List<Vector2I> Path(RoomDef r, Vector2I from, Vector2I to, Func<Vector2I, bool> shut = null)
    {
        var came = Flood(r, from, shut);
        if (!came.ContainsKey(to))
        {
            var near = came.Keys.OrderBy(c => (c - to).LengthSquared()).ThenBy(c => c.Y * 100 + c.X).First();
            to = near;
        }
        var path = new List<Vector2I>();
        for (var c = to; c != from; c = came[c]) path.Add(c);
        path.Reverse();
        return path;
    }

    /// <summary>Places to stand for n of them round one cell, the cell itself first: nobody shares one.</summary>
    public static List<Vector2I> Spots(RoomDef r, Vector2I around, int n)
    {
        if (!Floor(r, around)) around = Path(r, r.Entry, around).LastOrDefault(r.Entry);
        return Flood(r, around).Keys.Take(Math.Max(1, n)).ToList();
    }
}
