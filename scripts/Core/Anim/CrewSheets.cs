using System.Collections.Generic;
using Godot;

namespace IronCoffin.Core;

/// <summary>What a person is physically doing. Dormant, Boot and Menace belong to the Stewards; Console is a person working a station from its chair.
/// Eat to Laugh happen on a stool at the table (Aside = with the head turned to whoever sits on the other side); Simulate is strapped into a drill pod.
/// Carry to Treat are the trades at work (v0.24): a shell in the arms, into the breech, at the stove, at the board, dressings.</summary>
public enum CrewAction { Idle, Walk, OperateStation, Sit, EatDrink, Sleep, Shower, Dormant, Boot, Menace, Console, Eat, Talk, TalkAside, Listen, ListenAside, Laugh, Simulate, Carry, Load, Cook, Chop, Treat }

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
        [CrewAction.Eat] = new("eat", 4f, new[] { 0, 0, 1, 1, 2, 2, 3, 4, 3, 4, 3, 4, 0, 0, 5, 5, 5, 1, 2, 2, 3, 4, 3, 4 }, None, HipsFront, HipsBack),
        [CrewAction.Talk] = new("talk", 6f, new[] { 0, 1, 1, 0, 2, 2, 1, 3, 0, 1, 2, 2, 0, 0, 3, 0, 1 }, None, HipsFront, HipsBack),
        [CrewAction.TalkAside] = new("talk", 6f, new[] { 4, 5, 5, 4, 6, 6, 5, 7, 4, 5, 6, 6, 4, 4, 7, 4, 5 }, None, HipsFront, HipsBack),
        [CrewAction.Listen] = new("talk", 5f, new[] { 8, 8, 8, 8, 8, 8, 8, 9, 9, 8, 8, 8, 8 }, None, HipsFront, HipsBack),
        [CrewAction.ListenAside] = new("talk", 5f, new[] { 10, 10, 10, 10, 10, 10, 10, 11, 11, 10, 10, 10, 10 }, None, HipsFront, HipsBack),
        [CrewAction.Laugh] = new("talk", 6f, new[] { 12, 12, 8, 12, 12, 8 }, None, HipsFront, HipsBack),
        [CrewAction.Simulate] = new("sit", 5f, new[] { 8 }, new[] { 1, 2, 3 }, HipsFront, HipsBack), // the head must stay inside the visor
        // the sleeper is drawn together with their bunk: pivot = the centre of the head cell on the floor
        [CrewAction.Sleep] = new("sleep", 2.5f, new[] { 0, 1, 2, 3, 4, 3, 2, 1 }, None, new Vector2(80, 66), new Vector2(80, 66), Faced: false),
        [CrewAction.Shower] = new("idle", 5f, Eight, None, Feet, Feet),
        // Stewards. One sheet of a machine folding up, seen from the front: played forwards it powers down, backwards it wakes.
        [CrewAction.Dormant] = new("slump", 7f, new[] { 7 }, new[] { 0, 1, 2, 3, 4, 5, 6 }, Feet, Feet, Faced: false),
        [CrewAction.Boot] = new("slump", 6f, new[] { 0 }, new[] { 7, 7, 7, 7, 7, 7, 6, 6, 5, 5, 4, 3, 3, 2, 1, 1, 0 }, Feet, Feet, Faced: false),
        [CrewAction.Menace] = new("menace", 4f, Eight, None, Feet, Feet),
        [CrewAction.Carry] = new("carry", 0f, Eight, None, Feet, Feet), // by distance, like walking
        [CrewAction.Load] = new("load", 4.5f, new[] { 8 }, new[] { 0, 1, 2, 2, 3, 3, 4, 5, 6, 7 }, Feet, Feet),
        [CrewAction.Cook] = new("cook", 6f, new[] { 0, 1, 2, 3, 4, 5, 6, 7, 0, 1, 2, 3, 4, 5, 6, 7, 7, 7, 7 }, None, Feet, Feet),
        [CrewAction.Chop] = new("chop", 7f, new[] { 0, 1, 2, 3, 4, 3, 4, 3, 5, 3, 4, 3, 4, 3, 5, 6, 7, 7, 6, 1 }, None, Feet, Feet),
        [CrewAction.Treat] = new("treat", 5f, Eight, None, Feet, Feet),
    };

    /// <summary>Everything done sitting down. Swapping one of these for another is not a new sit-down.</summary>
    public static bool Seated(CrewAction a) => a is CrewAction.Sit or CrewAction.EatDrink or CrewAction.Console or >= CrewAction.Eat and <= CrewAction.Simulate;

    /// <summary>Frames follow the ground covered, not the clock.</summary>
    public static bool Gait(CrewAction a) => a is CrewAction.Walk or CrewAction.Carry;

    /// <summary>What somebody without a painted clip for a trade does instead: the walk or the arm work everybody has.</summary>
    public static CrewAction Plain(CrewAction a) => a switch { CrewAction.Carry => CrewAction.Walk, CrewAction.Load or CrewAction.Cook or CrewAction.Chop or CrewAction.Treat => CrewAction.OperateStation, _ => a };

    /// <summary>They have a shell in their arms and no painted clip of it, so it has to be laid there.</summary>
    public static bool Borrowed(CrewMember c, CrewAction a, Facing f) => a is CrewAction.Carry or CrewAction.Load && Own(c, a, f) == null;

    static readonly Dictionary<(string, CrewAction, Facing), SheetRef?> Cache = new();

    public static SheetRef? Find(string id, CrewAction action, Facing facing)
    {
        var key = (id, action, facing);
        if (!Cache.TryGetValue(key, out var hit)) Cache[key] = hit = Load(id, Clips[action], facing) ?? (action is >= CrewAction.Eat and <= CrewAction.Laugh ? Find(id, CrewAction.Sit, facing) : null); // no table art yet: just sit
        return hit;
    }

    /// <summary>What this person is wearing today; an action the uniform was never painted for (asleep, under a blanket) uses their own sheet.</summary>
    public static SheetRef? Find(CrewMember c, CrewAction action, Facing facing) => Own(c, action, facing) ?? (Plain(action) is var plain && plain != action ? Own(c, plain, facing) : null);

    static SheetRef? Own(CrewMember c, CrewAction action, Facing facing) => Find(c.Look, action, facing) ?? (c.Uniform ? Find(c.BaseLook, action, facing) : null);

    public static void Forget() => Cache.Clear();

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
