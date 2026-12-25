using System;
using System.Collections.Generic;

namespace IronCoffin.Phase2;

public sealed class EventOption
{
    public string Label, Hint = "";
    public bool Enabled = true;
    public Func<string> Apply; // returns the outcome line for the log
}

/// <summary>A decision card: a resolution-phase interruption (contact, impact, spike, broadcast, story event) or something the
/// Commander started during planning (hatch, Steward bay, sealed bulkhead). The day waits until an option is picked.</summary>
public sealed class GameEvent
{
    public string Kind, Title, Body;
    /// <summary>The id of the written event this card was made from ("" for anything else). An outcome card keeps it, with <see cref="After"/> set.</summary>
    public string Id = "";
    public bool After;
    /// <summary>A painting shown over the text ("" = none), under assets/art/. / Which drawer of the terminal this is (1-8): shown by ShutdownView instead of on a card.</summary>
    public string Picture = "";
    public int Drawer;
    public readonly List<EventOption> Options = new();
    /// <summary>What the crew have to say about it before the Commander decides.</summary>
    public readonly List<Counsel> Voices = new();
    /// <summary>Show the outcome on a card of its own instead of only in the log.</summary>
    public bool ShowOutcome;
    /// <summary>Opens straight after this card is answered. Usually set by an option.</summary>
    public GameEvent Then;

    public GameEvent Add(string label, Func<string> apply, string hint = "", bool enabled = true)
    {
        Options.Add(new EventOption { Label = label, Apply = apply, Hint = hint, Enabled = enabled });
        return this;
    }

    /// <summary>Also do something to this card when the given option is picked (usually: decide what opens next).</summary>
    public GameEvent With(int option, Action<GameEvent> also)
    {
        var inner = Options[option].Apply;
        Options[option].Apply = () => { also(this); return inner(); };
        return this;
    }

    public static GameEvent Outcome(GameEvent of, string text) =>
        new GameEvent { Kind = of.Kind == "impact" ? "story" : of.Kind + "_after", Title = of.Title, Body = text, Then = of.Then, Drawer = of.Drawer, Id = of.Id, After = true }.Add("CONTINUE", () => "");
}
