using System.Linq;
using System.Text.RegularExpressions;
using Godot;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>How much is found and dropped when there are more than eleven to feed (v0.33). Every plate is counted a head at a time, so what comes in has to
/// grow with the heads or a crew of twenty starves on paper. It grows more slowly than they do: up to eleven nothing changes at all, and from there each extra
/// mouth brings <see cref="Share"/> of what one of the eleven gets. Bigger is tighter, never hopeless.</summary>
public static class Supply
{
    /// <summary>What the drops and the stopping places were written for.</summary>
    public const int WrittenFor = 11;
    public const float Share = 0.7f;
    /// <summary>From this many mouths on the galley runs the second hopper: two pucks a watch where it was one.</summary>
    public const int SecondHopper = 14;
    static readonly string[] Eaten = { "rations", "water", "pucks" };
    static readonly Regex Gain = new(@"\+(\d+)( rations?\b| water\b| pucks?\b)", RegexOptions.Compiled);

    /// <summary>Everybody who eats aboard, on the list or not. The two from Yard Access do not count while nobody has been told about them.</summary>
    public static float Mouths(TankSim s) => s.Living.Count() + (s.Story.Has("stow_hidden") ? s.GuestPlates - s.Guests * 0.5f : s.GuestPlates);
    public static float Factor(float mouths) => 1f + Share * Mathf.Max(0f, mouths - WrittenFor) / WrittenFor;
    public static float Factor(TankSim s) => Factor(Mouths(s));

    static float Up(float n, float by) => n > 0f ? Mathf.Round(n * by) : n;

    /// <summary>A mission's drop, or what is found at a stopping place, for as many as there are. A swap (something is given for it) is left as it is written.</summary>
    public static Dict For(TankSim s, Dict effects)
    {
        float by = Factor(s);
        if (by <= 1f || Eaten.Any(k => Sv.F(effects, k) < 0f)) return effects;
        var more = effects.Duplicate(true);
        foreach (string k in Eaten.Where(k => effects.ContainsKey(k))) more[k] = Up(Sv.F(effects, k), by);
        return more;
    }

    /// <summary>The small print under the same choice, with the figure that will really be given.</summary>
    public static string Hint(TankSim s, Dict effects, string hint) =>
        For(s, effects) == effects ? hint : Gain.Replace(hint, m => $"+{Up(float.Parse(m.Groups[1].Value), Factor(s)):0}{m.Groups[2].Value}");

    /// <summary>Pucks the galley can turn into plates in a watch.</summary>
    public static float Hopper(TankSim s) => Mathf.Min(s.Pucks, Mouths(s) >= SecondHopper ? 2f : 1f);

    /// <summary>How many the galley thinks of when it decides whether the kitchen has to be manned.</summary>
    public static float Table(TankSim s) => Mathf.Max(s.Living.Count(), Mouths(s) > WrittenFor ? Mouths(s) : 0f);
}
