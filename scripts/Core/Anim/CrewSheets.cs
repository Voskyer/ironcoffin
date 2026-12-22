using System.Collections.Generic;
using Godot;

namespace IronCoffin.Core;

/// <summary>What a person is physically doing. Dormant, Boot and Menace belong to the Stewards; Console is a person working a station from its chair.</summary>
public enum CrewAction { Idle, Walk, OperateStation, Sit, EatDrink, Sleep, Shower, Dormant, Boot, Menace, Console }

/// <summary>How one action's sheet is played. Sheets are a single row of square frames. Pivot = the pixel inside a frame that sits on
/// the anchor: the feet when standing, the hips when seated.</summary>
public sealed record Clip(string Sheet, float Fps, int[] Loop, int[] Intro, Vector2 Front, Vector2 Back, bool Faced = true)
{
    public Vector2 Pivot(Facing f) => f.IsBack() ? Back : Front;
}

/// <summary>A sheet ready to draw: the texture, whether to flip it, and how to play it. Eye = the same frames holding only a Steward's eye, in white, to be tinted.</summary>
public readonly record struct SheetRef(Texture2D Tex, bool Mirrored, Clip Clip, Texture2D Eye = null)
{
    public int FrameSize => Tex.GetHeight();
    public int Frames => Tex.GetWidth() / Tex.GetHeight();
}

/// <summary>Finds animation sheets in assets/art/people/&lt;id&gt;/ (walk_se.png, walk_ne.png, ... sleep.png).
/// Order tried: that facing's own sheet, then the opposite one mirrored. Null = no art yet, so the caller draws the single approved sprite.
/// Dropping a new person's sheets into their folder is all it takes to animate them.</summary>
public static class CrewSheets
{
    static readonly int[] None = System.Array.Empty<int>();
    static readonly int[] Eight = { 0, 1, 2, 3, 4, 5, 6, 7 };
    static readonly Vector2 Feet = new(48, 77);
    static readonly Vector2 HipsFront = new(42, 71), HipsBack = new(43, 72);

    public static readonly Dictionary<CrewAction, Clip> Clips = new()
    {
        [CrewAction.Idle] = new("idle", 5f, Eight, None, Feet, Feet),
        [CrewAction.Walk] = new("walk", 0f, Eight, None, Feet, Feet), // frames come from distance walked, not time
        [CrewAction.OperateStation] = new("operate", 7f, Eight, None, Feet, Feet),
        [CrewAction.EatDrink] = new("sit", 6f, new[] { 8, 8, 8, 8, 8, 8, 4, 5, 6, 6, 6, 7, 8, 8, 8, 8 }, new[] { 1, 2, 3 }, HipsFront, HipsBack),
        [CrewAction.Sit] = new("sit", 5f, new[] { 8, 8, 8, 8, 8, 8, 8, 8, 8, 8, 8, 8, 8, 8, 8, 8, 8, 8, 8, 8, 8, 8, 8, 8, 8, 8, 4, 5, 6, 7 }, new[] { 1, 2, 3 }, HipsFront, HipsBack),
        // seated at a set: hunched over it, with the odd reach (the same frames as lifting a mug) and long still stretches
        [CrewAction.Console] = new("sit", 5f, new[] { 8, 8, 8, 8, 4, 4, 4, 8, 8, 8, 8, 8, 8, 8, 8, 8, 8, 8, 8, 4, 8, 8, 4, 4, 8, 8, 8, 8, 8, 8, 8, 8, 8, 8, 8 }, new[] { 1, 2, 3 }, HipsFront, HipsBack),
        // the sleeper is drawn together with their bunk: pivot = the centre of the head cell on the floor
        [CrewAction.Sleep] = new("sleep", 2.5f, new[] { 0, 1, 2, 3, 4, 3, 2, 1 }, None, new Vector2(80, 66), new Vector2(80, 66), Faced: false),
        [CrewAction.Shower] = new("idle", 5f, Eight, None, Feet, Feet),
        // Stewards. One sheet of a machine folding up, seen from the front: played forwards it powers down, backwards it wakes.
        [CrewAction.Dormant] = new("slump", 7f, new[] { 7 }, new[] { 0, 1, 2, 3, 4, 5, 6 }, Feet, Feet, Faced: false),
        [CrewAction.Boot] = new("slump", 6f, new[] { 0 }, new[] { 7, 7, 7, 7, 7, 7, 6, 6, 5, 5, 4, 3, 3, 2, 1, 1, 0 }, Feet, Feet, Faced: false),
        [CrewAction.Menace] = new("menace", 4f, Eight, None, Feet, Feet),
    };

    static readonly Dictionary<(string, CrewAction, Facing), SheetRef?> Cache = new();

    public static SheetRef? Find(string id, CrewAction action, Facing facing)
    {
        var key = (id, action, facing);
        if (!Cache.TryGetValue(key, out var hit)) Cache[key] = hit = Load(id, Clips[action], facing);
        return hit;
    }

    static SheetRef? Load(string id, Clip clip, Facing facing)
    {
        string dir = $"people/{id}/{clip.Sheet}";
        if (!clip.Faced) return Art.Exists(dir) ? new SheetRef(Art.Tex(dir), false, clip, EyeOf(dir)) : null;
        if (Art.Exists($"{dir}_{facing.Suffix()}")) return new SheetRef(Art.Tex($"{dir}_{facing.Suffix()}"), false, clip, EyeOf($"{dir}_{facing.Suffix()}"));
        string other = $"{dir}_{facing.Mirror().Suffix()}";
        return Art.Exists(other) ? new SheetRef(Art.Tex(other), true, clip, EyeOf(other)) : null;
    }

    static Texture2D EyeOf(string sheet) => Art.Exists(sheet + "_eye") ? Art.Tex(sheet + "_eye") : null;
}
