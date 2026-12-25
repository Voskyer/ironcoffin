using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>What has been settled with the surgeon of Medical Post 7.</summary>
public enum WardEnd { Open, Kept, Cut, Ended, Freed, Spoiled, Left }

/// <summary>Medical Post 7 on the Furnace Steps (v0.33): what the arrangement with Surgeon-Major Lascelles does to the crew each night, and to the road.
/// Everything is read off the flags that the cards set, so there is nothing here to save, and nothing rolls a die. The story is data:
/// data/missions/encounters_ward.json and data/aegis/events_ward.json.</summary>
public static class Ward
{
    public const string Mission = "furnace_steps";
    public const float HealAll = 5f, HealWorst = 14f, Price = 2f, Braced = 15f;

    public static WardEnd End(TankSim s) =>
        s.Story.Has("ward_ended") ? WardEnd.Ended : s.Story.Has("ward_freed") ? WardEnd.Freed : s.Story.Has("ward_spoiled") ? WardEnd.Spoiled
        : s.Story.Has("ward_kept") ? s.Story.Has("ward_cut") ? WardEnd.Cut : WardEnd.Kept : s.Story.Has("ward_left") ? WardEnd.Left : WardEnd.Open;

    static bool OnTheSteps(TankSim s) => s.March.MissionId == Mission;

    /// <summary>Trouble and wear on the rest of the Furnace Steps. His patients on both walls hold their fire for a friend of his, and his porters hold the stair
    /// up; with the post gone nobody does either. Nowhere else on the way down is any different for it.</summary>
    public static float Risk(TankSim s) => !OnTheSteps(s) ? 1f : End(s) switch { WardEnd.Kept => 0.75f, WardEnd.Ended => 1.3f, WardEnd.Spoiled => 1.2f, _ => 1f };
    public static float Wear(TankSim s) => !OnTheSteps(s) ? 1f : End(s) switch { WardEnd.Kept => 0.8f, WardEnd.Ended => 1.3f, WardEnd.Spoiled => 1.2f, _ => 1f };

    /// <summary>Lights out: while the wire is up he looks after everybody, whether they like it or not. Away from the Steps it is only his voice, and half the good.</summary>
    public static void Night(TankSim s)
    {
        if (s.Story.Has("ward_brace") && s.Living.FirstOrDefault(c => c.Id == "reyes") is { } reyes) { reyes.Fatigue -= Braced; TankSim.Mood(reyes, stress: 2f); TankSim.ClampNeeds(reyes); }
        if (End(s) != WardEnd.Kept) return;
        float good = OnTheSteps(s) ? 1f : 0.5f;
        var worst = s.Living.OrderBy(c => c.Health).FirstOrDefault();
        foreach (var c in s.Living)
        {
            c.Health += (c == worst ? HealWorst : HealAll) * good;
            TankSim.Mood(c, stress: Price);
            if (c.Id == "ashdown") TankSim.Mood(c, trust: -2f, resentment: 3f);
            TankSim.ClampNeeds(c);
        }
        s.Say(RouteData.Line("ward_night"));
    }
}
