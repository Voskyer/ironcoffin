using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>A place worth a look: a bare floor cell with a gauge, locker, pipe or rack next to it.</summary>
public readonly record struct InspectSpot(GridPos At, Facing Look);

/// <summary>Finds every spot worth inspecting from the deck plans, so a layout change needs no list kept in step.</summary>
public static class InspectSpots
{
    static Dictionary<int, List<InspectSpot>> _all;
    /// <summary>Nobody fiddles with these on their rounds: the forbidden hatch, the sealed bays, other people's beds and showers, the dinner table.</summary>
    static readonly Dictionary<int, string> Leave = new() { [0] = "", [1] = "BSTY", [2] = "XGQ" };

    public static List<InspectSpot> On(int deck) => (_all ??= Build())[deck];

    /// <summary>Straight behind one of the big 2x2 machines, where the camera would see nothing but a name.</summary>
    static bool Hidden(int deck, DeckGrid g, Vector2I c) =>
        new[] { new Vector2I(1, 1), new Vector2I(1, 0), new Vector2I(0, 1) }.Any(n => g.IsProp(c.X + n.X, c.Y + n.Y) && g.At(c + n) != 'B' && TankArt.PropTile(deck, c + n) == TankArt.Covered);

    static Dictionary<int, List<InspectSpot>> Build()
    {
        var used = TankLayout.BuildStations().SelectMany(s => s.Access.Select(a => (s.Deck, a))).ToHashSet();
        return Enumerable.Range(0, TankLayout.Plan.Count).ToDictionary(d => d, d =>
        {
            var g = TankLayout.Plan[d];
            var found = new List<InspectSpot>();
            for (int y = 0; y < g.Height; y++)
            for (int x = 0; x < g.Width; x++)
            {
                var c = new Vector2I(x, y);
                if (g.At(c) is not ('.' or ',') || used.Contains((d, c)) || Hidden(d, g, c)) continue;
                // a wall fixture or the back of a machine first: those are what the camera sees people leaning into
                foreach (var f in new[] { Facing.NE, Facing.NW, Facing.SE, Facing.SW })
                {
                    var n = c + (Vector2I)f.Grid();
                    bool good = g.IsWall(n.X, n.Y) ? TankLayout.TallWall(g, n) : g.IsProp(n.X, n.Y) && !Leave.GetValueOrDefault(d, "~").Contains(g.At(n));
                    if (!good) continue;
                    found.Add(new InspectSpot(GridPos.Of(d, c), f));
                    break;
                }
            }
            return found;
        });
    }
}

/// <summary>What people do between jobs. They wander to a gauge or a locker near them, work at it, stop to read it, sometimes look back
/// over their shoulder, and move on. Presentation only: it rolls no simulation dice, changes no stat, and is never saved.
/// Rules: rounds stay in the person's own zone; someone holding a post only slips away for a moment, only while planning, and is still
/// counted at it; emergency orders, a core crisis and a contact outside keep people where they belong.</summary>
public partial class TankScene
{
    enum Beat { Rest, Going, Using, Reading, Glancing }

    sealed class Walkabout
    {
        public Beat Beat;
        public float Wait;
        public InspectSpot Spot;
        public CrewMember Watching; // a Steward's business
        public readonly Queue<GridPos> Seen = new();
    }

    const int SlipAwayAtOnce = 3;
    readonly Dictionary<CrewMember, Walkabout> _walks = new();
    readonly System.Random _whim = new(4177); // never the simulation's dice

    float Between(float low, float high) => low + (float)_whim.NextDouble() * (high - low);

    /// <summary>Somebody is away from the post or seat they will go back to.</summary>
    public bool Wandering(CrewMember c) => AtJob(c) || _walks.TryGetValue(c, out var w) && w.Beat != Beat.Rest;

    void Patrol(float dt)
    {
        if (Cycle.Phase is not (DayPhase.Planning or DayPhase.Resolving)) { if (Cycle.Phase == DayPhase.Action) { StopRounds(); Jobs(dt); } else CallBack(); return; }
        Jobs(dt);
        int watch = Planning ? 0 : Mathf.Min(Sim.Watch, Sim.WatchesPerDay - 1);
        foreach (var c in Crew)
        {
            if (AtJob(c)) continue;
            bool rounds = !c.Inert && c.Forced == null && c.Post == null && c.Zone != Zone.OffDuty && (c.IsSteward || Sim.OnRounds(c, watch));
            bool mayWander = rounds || Planning && MaySlipAway(c);
            if (!mayWander) { Return(c); continue; }
            if (!_walks.TryGetValue(c, out var w)) _walks[c] = w = new Walkabout { Wait = rounds ? Between(0.2f, 1.5f) : Between(5f, 16f) };
            Step(c, w, rounds, dt);
        }
    }

    /// <summary>Holding a post or a day off, with nothing going on that they should be standing ready for.</summary>
    bool MaySlipAway(CrewMember c)
    {
        if (c.Inert || c.Forced != null || AutoDuty.ReactorCrisis(Sim) || Sim.Threat.Active) return false;
        if (c.IsSteward) return c.Zone != Zone.OffDuty && Sim.StageOf(c) >= StewardStage.Logging;
        return c.Post != null || c.Fatigue < 70f;
    }

    void Step(CrewMember c, Walkabout w, bool rounds, float dt)
    {
        if (c.IsMoving) return;
        w.Wait -= dt;
        switch (w.Beat)
        {
            case Beat.Rest:
                if (c.Post is { } mine && c.GridPos != mine) { SendTo(c, mine); return; } // a loaded save can find them half way
                if (w.Wait > 0f) return;
                if (!rounds && _walks.Count(k => k.Value.Beat != Beat.Rest && k.Key.Post != null) >= SlipAwayAtOnce || !Pick(c, w, rounds)) { w.Wait = Between(3f, 7f); return; }
                c.SetPath(Pathfinder.FindPath(Decks, c.GridPos, w.Spot.At));
                w.Beat = Beat.Going;
                break;
            case Beat.Going: // arrived
                w.Seen.Enqueue(w.Spot.At);
                if (w.Seen.Count > 6) w.Seen.Dequeue();
                if (w.Watching is { } person) // it does not touch anything. It stands there.
                {
                    c.Checking = (CrewAction.Idle, Facings.FromGrid(person.Pos - c.Pos, c.Facing));
                    (w.Beat, w.Wait) = (Beat.Reading, Between(5f, 9f));
                    return;
                }
                c.Checking = (CrewAction.OperateStation, w.Spot.Look);
                (w.Beat, w.Wait) = (Beat.Using, Between(2.2f, 4.5f));
                break;
            case Beat.Using:
                if (w.Wait > 0f) return;
                c.Checking = (CrewAction.Idle, w.Spot.Look);
                (w.Beat, w.Wait) = (Beat.Reading, Between(1.4f, 3.2f));
                break;
            case Beat.Reading:
                if (w.Wait > 0f) return;
                // tired and frightened people look behind them more
                if (w.Watching == null && _whim.NextDouble() < 0.18 + c.Stress / 220.0)
                {
                    c.Checking = (CrewAction.Idle, w.Spot.Look.Opposite());
                    (w.Beat, w.Wait) = (Beat.Glancing, Between(0.7f, 1.6f));
                    return;
                }
                Finish(c, w, rounds);
                break;
            case Beat.Glancing:
                if (w.Wait <= 0f) Finish(c, w, rounds);
                break;
        }
    }

    void Finish(CrewMember c, Walkabout w, bool rounds)
    {
        c.Checking = null;
        w.Watching = null;
        w.Beat = Beat.Rest;
        w.Wait = rounds ? Between(0.1f, 0.8f) : Between(9f, 22f);
        if (rounds) return;
        var home = c.Post ?? LivingSpot(c, Crew.Where(o => o != c).Select(o => o.Destination ?? o.Post ?? o.GridPos).ToHashSet());
        c.SetPath(Pathfinder.FindPath(Decks, c.GridPos, home));
    }

    /// <summary>Choose where to go: near, not lately visited, nobody else there. People keep to their own zone's deck.</summary>
    bool Pick(CrewMember c, Walkabout w, bool rounds)
    {
        int deck = c.Post?.Deck ?? c.Zone.Deck();
        var taken = Crew.Where(o => o != c).SelectMany(o => new[] { o.GridPos, o.Destination ?? o.GridPos }).ToHashSet();
        if (c.IsSteward && Sim.StageOf(c) >= StewardStage.Logging && _whim.NextDouble() < 0.6 && Stare(c, w, deck, taken)) return true;
        float reach = rounds ? 9f : 6f;
        // once a sealed room is open, somebody on rounds looks in now and then
        var open = Enumerable.Range(Rooms.First, Decks.Count - Rooms.First).Where(r => Rooms.Main(r) == deck && Rooms.Open(Sim, r)).ToList();
        if (rounds && open.Count > 0 && _whim.NextDouble() < 0.3) deck = open[_whim.Next(open.Count)];
        var near = InspectSpots.On(deck).Where(s => !taken.Contains(s.At) && !w.Seen.Contains(s.At) && s.At != c.GridPos)
            .Select(s => (s, far: c.Deck == deck ? c.Pos.DistanceTo(s.At.Cell) : 0f)).Where(k => k.far <= reach && (k.far > 1.5f || c.Deck != deck)).Select(k => k.s).ToList();
        if (near.Count == 0) { w.Seen.Clear(); return false; }
        w.Spot = near[_whim.Next(near.Count)];
        return true;
    }

    /// <summary>From WATCHFUL on, a Steward would rather look at people than at gauges.</summary>
    bool Stare(CrewMember unit, Walkabout w, int deck, HashSet<GridPos> taken)
    {
        var people = Crew.Where(o => o.IsHuman && !o.IsDead && !o.IsMoving && o.Deck == deck).ToList();
        if (people.Count == 0) return false;
        var who = people[_whim.Next(people.Count)];
        foreach (var step in new[] { new Vector2I(2, 1), new Vector2I(1, 2), new Vector2I(2, 0), new Vector2I(0, 2), new Vector2I(-2, 1), new Vector2I(1, -2) })
        {
            var at = GridPos.Of(deck, who.Cell + step);
            if (!Decks[deck].Walkable(at.Cell) || Decks[deck].Reserved.Contains(at.Cell) || Decks[deck].At(at.Cell) == 'L' || taken.Contains(at)) continue;
            w.Spot = new InspectSpot(at, Facing.SE);
            w.Watching = who;
            return true;
        }
        return false;
    }

    /// <summary>Something wants them now: drop the walkabout and, if they hold a post, go back to it.</summary>
    void Return(CrewMember c)
    {
        if (AtJob(c)) { Drop(c); return; }
        if (!_walks.Remove(c, out var w)) return;
        c.Checking = null;
        if (w.Beat == Beat.Rest || !Planning || c.Inert || c.Forced != null) return;
        if (c.Post is { } post) SendTo(c, post);
    }

    /// <summary>The plan is locked in or the day has moved on: everyone stops where they are and the routine takes over.</summary>
    void CallBack()
    {
        DropJobs();
        StopRounds();
    }

    void StopRounds()
    {
        foreach (var (c, w) in _walks)
        {
            c.Checking = null;
            if (w.Beat == Beat.Rest || c.Inert) continue;
            c.Stop();
            if (c.Post != null && Planning) c.OnStation = true;
        }
        _walks.Clear();
    }
}
