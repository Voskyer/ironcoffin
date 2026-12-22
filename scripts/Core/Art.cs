using System.Collections.Generic;
using Godot;

namespace IronCoffin.Core;

/// <summary>Draws the approved pixel art on the 64x32 grid. Block textures are 64 wide: a 32px cap plus (height - 32) of side face,
/// with the footprint diamond in the bottom 32px. People stand with their feet at the tile centre.</summary>
public static class Art
{
    const string Dir = "res://assets/art/";
    static readonly Dictionary<string, Texture2D> Cache = new();

    public static Texture2D Tex(string path)
    {
        if (!Cache.TryGetValue(path, out var t)) Cache[path] = t = GD.Load<Texture2D>(Dir + path + ".png");
        return t;
    }

    /// <summary>Let go of every picture (the program is closing).</summary>
    public static void Forget() => Cache.Clear();

    public static bool Exists(string path) => ResourceLoader.Exists(Dir + path + ".png");

    /// <summary>Stable pseudo-random number for a cell, so floors and walls vary without flickering.</summary>
    public static int Hash(Vector2I c, int salt = 0) => (int)((uint)(c.X * 73856093 ^ c.Y * 19349663 ^ (salt + 7) * 83492791) >> 5 & 0xFFFF);

    public static void Floor(CanvasItem ci, Vector2I cell, string tile, Color? tint = null) =>
        ci.DrawTexture(Tex(tile), Iso.ToScreen(cell) - new Vector2(32, 32), tint ?? Colors.White);

    /// <summary>Side-face height of a block texture in pixels.</summary>
    public static float BlockHeight(string tile) => Tex(tile).GetHeight() - 32f;

    public static void Block(CanvasItem ci, Vector2I cell, string tile, float lift = 0f, Color? tint = null)
    {
        var t = Tex(tile);
        ci.DrawTexture(t, Iso.ToScreen(cell) - new Vector2(t.GetWidth() / 2f, t.GetHeight() - 16 + lift), tint ?? Colors.White);
    }

    /// <summary>Someone lying flat on the grid: the sprite is laid along a grid axis (head towards -x or -y), centred on g.</summary>
    public static void Lying(CanvasItem ci, Vector2 g, string sprite, bool alongX, float lift, Color? tint = null)
    {
        var c = Iso.ToScreen(g) - new Vector2(0, lift);
        var down = new Vector2(alongX ? 0.894f : -0.894f, 0.447f);           // head -> feet
        var across = new Vector2(alongX ? -0.894f : 0.894f, 0.447f) * 0.85f; // shoulder -> shoulder
        ci.DrawSetTransformMatrix(new Transform2D(across, down, c));
        ci.DrawTexture(Tex(sprite), new Vector2(-32, -32), tint ?? Colors.White);
        ci.DrawSetTransformMatrix(Transform2D.Identity);
    }

    /// <summary>In uniform when it is on and painted, else in the clothes they came aboard in.</summary>
    public static string SpriteOf(CrewMember c) => Exists("people/" + c.Look) ? "people/" + c.Look : "people/" + c.BaseLook;
    public static string PortraitOf(CrewMember c) => Exists("people/portrait_" + c.Look) ? "people/portrait_" + c.Look : "people/portrait_" + c.BaseLook;
}
