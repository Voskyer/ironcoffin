using System;
using System.Linq;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>The part of the proof-read that covers the words on the portraits (v0.13).</summary>
public static partial class DataCheck
{
    /// <summary>A label for every mood, a sentence for every cause, a state for every way a Steward's optic can look.</summary>
    static void Moods()
    {
        var moods = Lists["moods"].Select(m => Sv.S(m.entry, "id")).ToHashSet();
        foreach (string m in Enum.GetNames<CrewMood>().Select(n => n.ToLowerInvariant()).Where(m => !moods.Contains(m))) _bad.Add($"moods: '{m}' has no words in moods.json");
        var causes = Lists["causes"].Select(m => Sv.S(m.entry, "id")).ToHashSet();
        foreach (string c in MoodSense.Causes.Where(c => !causes.Contains(c))) _bad.Add($"moods: cause '{c}' has no sentence in moods.json");
        foreach (string c in causes.Where(c => !MoodSense.Causes.Contains(c))) _bad.Add($"moods: nothing ever causes '{c}'");
        foreach (var unit in StewardData.All)
            foreach (string state in Enum.GetNames<UnitState>().Select(n => n.ToLowerInvariant()))
                if (unit.State(state) is var (label, note) && (label == "" || note == "" || label.Length > 11)) _bad.Add($"{unit.Name}: states.{state} needs a label (11 letters at most) and a sentence");
    }
}
