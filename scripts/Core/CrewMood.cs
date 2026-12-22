namespace IronCoffin.Core;

/// <summary>What a crewmate's face says. Worked out by Phase2/MoodSense.cs, painted in assets/art/people/moods/. STEADY is the approved portrait itself.</summary>
public enum CrewMood { Content, Steady, Stressed, Upset, Angry, Fractured }

/// <summary>What a Steward's optic says: power first, then how far A.E.G.I.S. has turned it.</summary>
public enum UnitState { Off, Boot, Flat, Low, Docile, Logging, Interfering, Lockdown }

public static class MoodArt
{
    /// <summary>The painted face for a mood, or the approved portrait when that face has not been painted.</summary>
    public static string FaceOf(CrewMember c, CrewMood mood)
    {
        string path = $"people/moods/{c.Look}_{mood.ToString().ToLowerInvariant()}";
        return mood != CrewMood.Steady && Art.Exists(path) ? path : Art.PortraitOf(c);
    }
}
