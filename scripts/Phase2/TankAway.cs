using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Away;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>The scene's side of an expedition (v0.34): the sheet at the suit lockers, the ride down, the hull put away while the party is in the rooms,
/// and taken out again exactly as it was. Until the Commander has been aboard the Small Mercy none of this happens and every place is a card, as before.</summary>
public partial class TankScene
{
    /// <summary>The place off the hull while a party is in it, else null.</summary>
    public AwayScene Trek { get; private set; }
    /// <summary>Expeditions are shown in the real game. The checks turn this on when that is what they check.</summary>
    public bool ShowAway;
    /// <summary>For the checks: nobody waits for walking.</summary>
    public bool FastAway;
    /// <summary>The place the sheet at the lockers is open for, else null.</summary>
    public SiteDef KitFor { get; private set; }
    public List<Loadout> KitList { get; private set; } = new();
    /// <summary>The lockers are open or somebody is down there: the hull waits, and no card comes up over it.</summary>
    public bool AwayBusy => Trek != null || KitFor != null || _resume;
    string _kitCard = "";
    bool _resume;
    List<CanvasLayer> _stowed;

    bool SeesAway => (Paced || ShowAway) && Sim.Lift.Fixed;

    void HookAway() => Sim.Away.Launch = _ => SeesAway;

    /// <summary>True while the hull has to wait for the lockers or for the party.</summary>
    bool TickAway()
    {
        if (_resume && Outing == null) { _resume = false; if (Sim.Away.Run != null) GoAway(); }
        if (Trek != null || KitFor != null) return true;
        if (!SeesAway || !Sim.Away.Open || Sim.Away.Run != null) return false;
        // one of the story's own cards that is met in a room off the hull: the lift goes down once, with the party
        if (Cycle.Phase == DayPhase.Event && Cycle.Current is { } cur)
        {
            var met = cur.After ? cur.Then : cur;
            if (met is { After: false } && AwayData.SiteOfCard(met.Id) is { } site)
            {
                _tripAsked = false;
                if (!cur.After) { OpenKit(site, cur.Id); return true; }
            }
        }
        if (Sim.Away.Pending == "") return false;
        _tripAsked = false;
        if (Cycle.Phase == DayPhase.Event || AwayData.Site(Sim.Away.Pending) is not { } place) return false; // the card that sent them is still being read
        OpenKit(place, "");
        return true;
    }

    void OpenKit(SiteDef site, string card)
    {
        CloseSheets();
        KitFor = site; _kitCard = card;
        KitList = Kitting.Sheet(Sim, site);
        if (CurrentDeck != Outing.Deck) SetDeck(Outing.Deck);
        Sfx?.Play("lock", -6f);
    }

    /// <summary>GO DOWN: what is on the sheet is signed out, and the lift takes them.</summary>
    public bool KitGo()
    {
        if (KitFor is not { } site) return false;
        if (Kitting.Problem(Sim, site, KitList) != "") { Sfx?.Play("denied"); return false; }
        KitFor = null;
        var run = Sim.Away.Begin(site, KitList, _kitCard);
        var riders = run.Party.Where(m => m.Real != null).Select(m => m.Real).ToList();
        if (riders.Count == 0) GoAway(); else StartTrip(riders, Outing.Way.There, GoAway);
        return true;
    }

    /// <summary>They go without the Commander looking on: it is settled on paper, as it was before v0.34.</summary>
    public bool KitUnwatched()
    {
        if (KitFor is not { Story: false } site) return false;
        KitFor = null;
        Sim.Away.Pending = "";
        Sim.Say(Sim.Away.Auto(site).Trim());
        return true;
    }

    void GoAway()
    {
        CloseSheets();
        Trek = new AwayScene { Sim = Sim, Cycle = Cycle, Run = Sim.Away.Run, Sfx = Sfx, Name = "AwayScene", Fast = FastAway };
        Trek.Finished += ReturnAway;
        Sfx?.Hush(0.3f, MarchSounds);
        Sfx?.StopLoops("console", "core");
        _stowed = FindChildren("*", nameof(CanvasLayer), true, false).OfType<CanvasLayer>().Where(l => l.Visible).ToList();
        foreach (var l in _stowed) l.Visible = false;
        Visible = false;
        ProcessMode = ProcessModeEnum.Disabled;
        GetParent().AddChild(Trek);
    }

    void ReturnAway()
    {
        var back = Trek.Run.Party.Where(m => m.Real is { IsDead: false }).Select(m => m.Real).ToList();
        Trek.QueueFree();
        Trek = null;
        ProcessMode = ProcessModeEnum.Inherit;
        Visible = true;
        foreach (var l in _stowed) l.Visible = true;
        _cam.MakeCurrent();
        _tripAsked = false;
        if (back.Count == 0) return;
        SetDeck(Outing.Deck);
        StartTrip(back, Outing.Way.Back); // up on the lift they went down on
    }
}
