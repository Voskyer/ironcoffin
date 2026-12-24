using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>The scene's side of Mission 1: the crew kept at their posts from the dispatch to the end of the test, the map opened for the next
/// course, the walk to the table when it is set, and the field manual (Guide.cs) that explains things as they come up.</summary>
public partial class TankScene
{
    static readonly (string who, string station)[] BattlePosts =
    {
        ("hale", "wartable"), ("okafor", "radar"), ("brandt", "cannon"), ("volkova", "cannon2"), ("kessler", "radio"),
        ("reyes", "reactor"), ("novak", "coolant"), ("tanaka", "medbay"), ("pereira", "magazine"), ("ashdown", Vetting.Rig), ("rook", Lab.Bench),
    };
    /// <summary>Where somebody runs when battle stations are called.</summary>
    public static string BattlePost(string who) => BattlePosts.FirstOrDefault(p => p.who == who).station;

    public Guide Guide { get; } = new();
    int _heldDay;

    /// <summary>Everybody runs from under the hatch to a post. For show: the day has not begun and nobody is assigned anything.</summary>
    void BattleStations()
    {
        _alarm = 0f;
        Sfx?.Play("klaxon", -4f, 0.85f);
        foreach (var (who, id) in BattlePosts)
        {
            if (LivingCrew.FirstOrDefault(c => c.Id == who) is not { } c) continue;
            var st = StationById(id);
            c.Speed = ShiftChangeSpeed;
            c.SetPath(Pathfinder.FindPath(Decks, c.GridPos, GridPos.Of(st.Deck, st.Access[0])));
        }
        SetDeck(0);
    }

    /// <summary>Planning with everybody where they are: no terminal, no breakfast, no care sheet. Also the start of each further day on the way to the test.</summary>
    void HoldAtStations()
    {
        CloseSheets();
        foreach (var c in LivingCrew) { c.FinishPath(); c.Speed = WalkSpeed; c.Activity = Activity.Idle; }
        Replan();
        Hint = Sim.March.Committed ? "BATTLE STATIONS. The crew are at their posts. WALK ON [ENTER] when you are ready." : "BATTLE STATIONS. No road is set yet: open the map [M].";
        if (_heldDay == Sim.Day) return;
        _heldDay = Sim.Day;
        Radio.NewDay(); Scope.NewDay(); Intercom.NewDay();
        DayStarted?.Invoke();
    }

    /// <summary>The test is over and the hull stands in the open: the map comes up by itself.</summary>
    void WantCourse()
    {
        CloseSheets();
        foreach (var c in LivingCrew) c.Activity = Activity.Idle;
        RouteOpen = true;
        Hint = PlotFirst;
        Sfx?.Play("toggle", -8f);
    }

    const string PlotFirst = "PLOT THE NEW COURSE FIRST [M]. The crew eat and sleep once the hull has somewhere to go.";

    /// <summary>Why the day cannot go on yet, or null. Opens the map if that is what is missing.</summary>
    bool NeedsCourse()
    {
        if (!Sim.MustPlot && (!Sim.AtStations || Sim.March.Committed || !Sim.March.HasMission)) return false;
        CloseSheets();
        RouteOpen = true;
        Refuse(Sim.MustPlot ? PlotFirst : "SET THE ROAD FIRST. Nobody walks anywhere without one.");
        return true;
    }

    const string NotYet = "Not at battle stations. The galley, the bunks and the hatch stay shut until the job is done.";

    /// <summary>The manual is open beside the deck: what it says next depends on what has just happened.</summary>
    void TickGuide(float dt)
    {
        bool sheet = CareOpen || RadioOpen || DutyOpen || GunsOpen || LogOpen || PlanOpen || LabOpen || RouteOpen || IntercomOpen || ScopeOpen || FileOn != null;
        Guide.Tick(Sim, Cycle.Phase, sheet || Incoming != null, dt);
        if (GunsOpen) Guide.Done(Sim, "guns");
        if (DutyOpen) Guide.Done(Sim, "duty");
        if (RouteOpen) Guide.Done(Sim, "map");
        if (IntercomOpen) Guide.Done(Sim, "intercom");
        if (CareOpen) Guide.Done(Sim, "care");
        if (ScopeOpen) Guide.Done(Sim, "sights");
        if (Cycle.Phase == DayPhase.Resolving) Guide.Done(Sim, "walk");
    }
}
