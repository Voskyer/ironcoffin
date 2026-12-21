namespace IronCoffin.Core;

/// <summary>Per-crew food or water issue, set by the Commander.</summary>
public enum Share { None, Reduced, Normal, Extra }

/// <summary>Scarce daily privileges: one crewmate each per day.</summary>
public enum CareKind { Shower, Rest, Med }

/// <summary>Which of the day's four watches a crewmate works. Everything else is living time.</summary>
public enum ShiftKind { Day, Night, Double }

/// <summary>What a crewmate is doing during the current watch.</summary>
public enum Activity { Idle, Duty, Sleeping, Showering, Eating, Downtime, Treatment }

public static class Needs
{
    public static float Amount(this Share s) => s switch
    {
        Share.None => 0f, Share.Reduced => 0.5f, Share.Extra => 1.5f, _ => 1f,
    };

    public static string Label(this Activity a) => a switch
    {
        Activity.Sleeping => "ASLEEP", Activity.Showering => "WASHING", Activity.Eating => "AT THE TABLE",
        Activity.Downtime => "OFF DUTY", Activity.Treatment => "IN MEDBAY", Activity.Duty => "ON DUTY", _ => "IDLE",
    };
}
