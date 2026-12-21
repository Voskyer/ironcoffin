using System;
using System.Collections.Generic;

namespace IronCoffin.Phase2;

public sealed class EventOption
{
    public string Label, Hint = "";
    public bool Enabled = true;
    public Func<string> Apply; // returns the outcome line for the log
}

/// <summary>A resolution-phase interruption (radar contact, hull impact, reactor spike, broadcast, Steward anomaly).
/// Resolution pauses until the player picks an option. No clock is running while it is open.</summary>
public sealed class GameEvent
{
    public string Kind, Title, Body;
    public readonly List<EventOption> Options = new();

    public GameEvent Add(string label, Func<string> apply, string hint = "", bool enabled = true)
    {
        Options.Add(new EventOption { Label = label, Apply = apply, Hint = hint, Enabled = enabled });
        return this;
    }
}
