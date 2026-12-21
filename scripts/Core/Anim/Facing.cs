using Godot;

namespace IronCoffin.Core;

/// <summary>The four ways a figure can look on the 2:1 grid, named by where they point on screen.
/// SE = grid +x (front view), SW = +y (front view), NW = -x (back view), NE = -y (back view).</summary>
public enum Facing { SE, SW, NW, NE }

public static class Facings
{
    public static readonly Facing[] All = { Facing.SE, Facing.SW, Facing.NW, Facing.NE };

    public static Vector2 Grid(this Facing f) => f switch
    {
        Facing.SE => Vector2.Right, Facing.SW => Vector2.Down, Facing.NW => Vector2.Left, _ => Vector2.Up,
    };

    public static bool IsLeft(this Facing f) => f is Facing.SW or Facing.NW;
    public static bool IsBack(this Facing f) => f is Facing.NW or Facing.NE;

    /// <summary>The same view flipped left to right on screen.</summary>
    public static Facing Mirror(this Facing f) => f switch
    {
        Facing.SE => Facing.SW, Facing.SW => Facing.SE, Facing.NW => Facing.NE, _ => Facing.NW,
    };

    /// <summary>Turned right round.</summary>
    public static Facing Opposite(this Facing f) => (Facing)(((int)f + 2) % 4);

    /// <summary>File suffix of a facing's sheet, e.g. walk_se.png.</summary>
    public static string Suffix(this Facing f) => f.ToString().ToLowerInvariant();

    /// <summary>Which way to look when moving along a grid direction. On a diagonal two views fit equally well:
    /// the one already shown is kept, so nobody flickers between views on a zigzag path.</summary>
    public static Facing FromGrid(Vector2 dir, Facing current)
    {
        if (dir.LengthSquared() < 1e-6f) return current;
        dir = dir.Normalized();
        var best = current;
        float score = dir.Dot(current.Grid()) + 0.15f;
        foreach (var f in All)
            if (dir.Dot(f.Grid()) is var s && s > score) (best, score) = (f, s);
        return best;
    }
}
