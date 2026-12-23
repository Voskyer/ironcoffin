using Godot;

namespace IronCoffin.Core;

/// <summary>One deck's logical tile grid, built from ASCII rows.
/// '#' wall, ' ' void, '.' floor, ',' grated floor, 'H' hatch zone, 'L' lift; any other char is a solid prop.</summary>
public sealed class DeckGrid
{
    public readonly string Name;
    public readonly int Width, Height;
    readonly char[,] _tiles;
    /// <summary>Floor cells somebody may end up in but never cut across: the seat of a machine that is bolted there.</summary>
    public System.Collections.Generic.HashSet<Vector2I> Reserved = new();

    /// <summary>The only way in and out of the lift cells: the cell inside the gate and the one in front of it. None = open on all sides.</summary>
    public (Vector2I inside, Vector2I front)? Gate;
    /// <summary>May somebody step between these two cells? Only a lift cage with a gate says no.</summary>
    public bool Passable(Vector2I a, Vector2I b) => Gate is not { } g || At(a) == 'L' == (At(b) == 'L') || (a, b) == g || (b, a) == g;

    /// <summary>Which of the stacked decks this plan is on.</summary>
    public int Level;
    /// <summary>Open doors: stepping off this cell leads to a cell of another plan (Phase2/Rooms.cs).</summary>
    public readonly System.Collections.Generic.Dictionary<Vector2I, GridPos> Links = new();

    public DeckGrid(string name, string[] rows)
    {
        Name = name;
        Height = rows.Length;
        Width = 0;
        foreach (var r in rows) Width = Mathf.Max(Width, r.Length);
        _tiles = new char[Width, Height];
        for (int y = 0; y < Height; y++)
        for (int x = 0; x < Width; x++)
            _tiles[x, y] = x < rows[y].Length ? rows[y][x] : ' ';
    }

    public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;
    public char At(int x, int y) => InBounds(x, y) ? _tiles[x, y] : ' ';
    public char At(Vector2I c) => At(c.X, c.Y);

    public static bool IsWalkableChar(char ch) => ch is '.' or ',' or 'H' or 'L';
    public bool Walkable(int x, int y) => IsWalkableChar(At(x, y));
    public bool Walkable(Vector2I c) => Walkable(c.X, c.Y);
    public bool IsWall(int x, int y) => At(x, y) == '#';
    public bool IsProp(int x, int y) { var ch = At(x, y); return ch != ' ' && ch != '#' && !IsWalkableChar(ch); }

    /// <summary>Bounding box of all cells carrying the given prop char.</summary>
    public (Vector2I min, Vector2I max) PropBounds(char ch)
    {
        var min = new Vector2I(int.MaxValue, int.MaxValue);
        var max = new Vector2I(int.MinValue, int.MinValue);
        for (int y = 0; y < Height; y++)
        for (int x = 0; x < Width; x++)
            if (_tiles[x, y] == ch)
            {
                min = new Vector2I(Mathf.Min(min.X, x), Mathf.Min(min.Y, y));
                max = new Vector2I(Mathf.Max(max.X, x), Mathf.Max(max.Y, y));
            }
        return (min, max);
    }
}
