using System.Collections.Generic;
using System.Linq;

namespace IronCoffin.Core;

/// <summary>What people are wearing. Pictures only: no stat, no dice. Mission 1 is fought in the clothes they came aboard in; from the first
/// ordinary morning everybody wears the ship's uniform. Art of a look lives beside the base look under its name plus "_u"
/// (people/brandt_u/, people/brandt_u.png, people/portrait_brandt_u.png, people/moods/brandt_u_angry.png); anything not painted falls back.</summary>
public static class Wardrobe
{
    public const string Suffix = "_u", FemaleHale = "hale_f";

    /// <summary>Everybody aboard, for good. True if anybody actually changed.</summary>
    public static bool Issue(IEnumerable<CrewMember> people)
    {
        var plain = people.Where(c => c.IsHuman && !c.IsDead && !c.Uniform).ToList();
        foreach (var c in plain) c.Uniform = true;
        return plain.Count > 0;
    }

    /// <summary>A stand-in for the same person somewhere else (the rescue has its own copies) looks like them.</summary>
    public static void Match(CrewMember copy, CrewMember of)
    {
        if (of == null) return;
        copy.Body = of.Body; copy.Gender = of.Gender; copy.Uniform = of.Uniform;
    }
}
