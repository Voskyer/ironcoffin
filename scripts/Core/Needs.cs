namespace IronCoffin.Core;

/// <summary>Per-crew food or water issue, set by the Commander.</summary>
public enum Share { None, Reduced, Normal, Extra }

/// <summary>Scarce daily privileges. How many of each there are is in Phase2/CareBook.cs.</summary>
public enum CareKind { Shower, Rest, Med }

/// <summary>Which of the day's four watches a crewmate works. Everything else is living time.</summary>
public enum ShiftKind { Day, Night, Double }

/// <summary>What a crewmate is doing during the current watch.</summary>
public enum Activity { Idle, Duty, Sleeping, Showering, Eating, Downtime, Treatment, Rounds }

/// <summary>Where a person works. The Commander picks the zone; what they do inside it is up to them (Phase2/AutoDuty.cs).</summary>
public enum Zone { Command, Habitat, Engineering, OffDuty }

public static class Needs
{
    public static float Amount(this Share s) => s switch
    {
        Share.None => 0f, Share.Reduced => 0.5f, Share.Extra => 1.5f, _ => 1f,
    };

    /// <summary>The deck a work zone covers. Off-duty people live on the habitat deck.</summary>
    public static int Deck(this Zone z) => z == Zone.OffDuty ? 1 : (int)z;

    public static string Label(this Zone z) => z switch
    {
        Zone.Command => "COMMAND & WATCH", Zone.Habitat => "HABITAT & CARE", Zone.Engineering => "ENGINEERING & HULL", _ => "OFF DUTY / REST",
    };

    public static string Label(this Activity a) => a switch
    {
        Activity.Sleeping => "ASLEEP", Activity.Showering => "WASHING", Activity.Eating => "AT THE TABLE",
        Activity.Downtime => "OFF DUTY", Activity.Treatment => "IN MEDBAY", Activity.Duty => "ON DUTY", Activity.Rounds => "ON ROUNDS", _ => "IDLE",
    };
}
