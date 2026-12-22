using System.Collections.Generic;
using System.Linq;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>One page of the field manual: when it is worth reading, what it says, and what the player does that makes it unnecessary.</summary>
public sealed class GuidePage : StoryEntry
{
    public string When = "", Ends = "";
    public static GuidePage From(string file, Godot.Collections.Dictionary d) => new GuidePage { When = Sv.S(d, "when"), Ends = Sv.S(d, "ends") }.Read<GuidePage>(file, d);
}

/// <summary>Short explanations tied to what is happening, one at a time and each only once a run. Pages are data (data/missions/guide.json). It
/// never stops the clock or takes a key. Which pages have been read is kept with the story flags, so it is in the save.</summary>
public sealed class Guide
{
    public static readonly string[] Whens = { "planning", "watch", "action", "table" }, Endings = { "", "duty", "walk", "intercom", "map", "guns", "care", "sights" };
    /// <summary>Seconds a page stays up while the watches run / the pause before the next.</summary>
    public const float Shown = 14f, Gap = 1.2f;
    const string Off = "guide_off";
    public static List<GuidePage> Pages => RouteData.Guide;

    public GuidePage Now { get; private set; }
    float _up, _wait = Gap;

    static string Flag(GuidePage p) => "guide_" + p.Id;
    static bool At(GuidePage p, DayPhase phase) => p.When switch { "planning" => phase == DayPhase.Planning, "watch" => phase == DayPhase.Resolving, "action" => phase == DayPhase.Action, _ => phase == DayPhase.Briefing };

    /// <summary>`covered` = a sheet or a call is in the way: the page waits for it.</summary>
    public void Tick(TankSim s, DayPhase phase, bool covered, float dt)
    {
        if (Now != null && (!At(Now, phase) && phase != DayPhase.Event || s.Story.Has(Off))) Close(s);
        if (covered || phase == DayPhase.Event) return;
        if (Now != null)
        {
            _up += dt;
            if (phase == DayPhase.Resolving && _up > Shown) Close(s);
            return;
        }
        if (s.Story.Has(Off) || (_wait -= dt) > 0f) return;
        Now = Pages.FirstOrDefault(p => At(p, phase) && !s.Story.Has(Flag(p)) && p.Fits(s));
        _up = 0f;
    }

    /// <summary>The player has just done what a page explains: it does not have to be said.</summary>
    public void Done(TankSim s, string what)
    {
        if (Now?.Ends == what) Close(s);
    }

    public void Close(TankSim s)
    {
        if (Now == null) return;
        s.Story.Flags.Add(Flag(Now));
        Now = null;
        _wait = Gap;
    }

    /// <summary>No more pages this run.</summary>
    public void Shut(TankSim s) { Close(s); s.Story.Flags.Add(Off); }
}
