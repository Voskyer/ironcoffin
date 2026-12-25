using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>The crew lift (v0.25): one armoured cage through all three decks, with a gate on its starboard side. Everybody who changes decks walks up
/// to the gate, waits for the car, steps in, rides behind the bars and steps out. It has nothing to do with the cargo lift in room 3-D, which goes
/// down to the ground. For show and timing only: no dice, no stats, nothing saved. A load that finds somebody in the shaft puts them in the car.</summary>
public sealed class CrewLift
{
    public enum Stage { Open, Closing, Moving, Opening }

    /// <summary>The one way in: from the cell in front of the gate to the cell behind it. The same on every deck.</summary>
    public static readonly (Vector2I inside, Vector2I front) Gate = (new(9, 14), new(10, 14));
    /// <summary>How many fit.</summary>
    public const int Room = 4;
    /// <summary>Pixels the car floor lies above the deck, and pixels it moves for one deck.</summary>
    public const float Sill = 8f, Rise = 90f;
    const float Shut = 0.45f, PerDeck = 0.8f, Settle = 0.25f, Opens = 0.4f, Dwell = 0.3f, Hold = 1.2f, Apart = 0.18f, Slice = 0.05f, Fastest = 2.4f;
    static readonly Vector2 Middle = new(8.5f, 14.5f);
    static readonly Vector2[] Stand = { new(8.1f, 15f), new(8f, 14.4f), new(8.55f, 14f), new(9f, 14.1f) };

    sealed class Rider { public CrewMember Who; public int Spot, Deck; public Vector2 At; }

    readonly List<Rider> _riders = new();
    List<CrewMember> _crew = new();
    Func<CrewMember, List<GridPos>> _route;
    Action<int, string, float, float> _heard;
    float _clock, _apart, _hold, _from, _time;
    int _way = 1;

    public Stage Now { get; private set; } = Stage.Open;
    /// <summary>Where the car is: 0, 1, 2, or between two decks while it moves.</summary>
    public float At { get; private set; } = 2f;
    /// <summary>The deck it stands at, or is on its way to.</summary>
    public int Deck { get; private set; } = 2;
    /// <summary>How far the gate at the car is open, 0 to 1. On the other decks it is always shut.</summary>
    public float Gap { get; private set; } = 1f;
    public int Aboard => _riders.Count;
    public bool Idle => Now == Stage.Open && _riders.Count == 0;
    /// <summary>Trips made since the scene was opened.</summary>
    public int Trips { get; private set; }

    public string Status => (Now == Stage.Moving ? "ON ITS WAY TO DECK " : "AT DECK ") + (Deck + 1) + (Aboard > 0 ? $", {Aboard} ABOARD" : "");
    public bool Has(CrewMember c) => _riders.Any(r => r.Who == c);
    public float GapAt(int deck) => deck == Deck && Now != Stage.Moving ? Gap : 0f;
    /// <summary>How far below this deck the car is, in decks.</summary>
    public float Below(int deck) => At - deck;

    static bool Shaft(GridPos p) => p.Deck < Rooms.First && p.X is 8 or 9 && p.Y is 14 or 15 && p.Deck < Rooms.First;
    /// <summary>Behind the bars, going in and out included.</summary>
    public static bool Caged(CrewMember c) => c.Deck < Rooms.First && c.Pos.X is > 7.5f and < 9.62f && c.Pos.Y is > 13.5f and < 15.5f;

    // ---------- where people want to go ----------
    static GridPos? Next(CrewMember c) => c.IsMoving ? c.Path.First() : null;
    /// <summary>The deck a path leaves the shaft on, or null if it goes nowhere.</summary>
    static int? Target(CrewMember c)
    {
        foreach (var p in c.Path) if (!Shaft(p)) return p.Deck;
        return null;
    }

    static bool AtGate(CrewMember c) => c.Deck < Rooms.First && c.Pos.DistanceTo(Gate.front) < 0.06f && Next(c) is { } n && Shaft(n);
    /// <summary>In the shaft without the car: a loaded save.</summary>
    static bool Stranded(CrewMember c) => Shaft(c.GridPos) && Next(c) is { } n && n.Deck != c.Deck;
    IEnumerable<CrewMember> Waiting(int deck) => _crew.Where(c => c.Deck == deck && !c.Inert && !Has(c) && (AtGate(c) || Stranded(c)));

    /// <summary>A step nobody can take by themselves: through the gate, up the shaft, or onto the heels of whoever is waiting in front of it.</summary>
    public bool Bars(CrewMember c, GridPos next)
    {
        bool stop = Shaft(next) && (!Shaft(c.GridPos) || next.Deck != c.Deck)
            || !Shaft(c.GridPos) && c.Pos.DistanceTo(c.Cell) < 0.02f && c.Path.Any(Shaft) && _crew.Any(q => Ahead(q, c, next));
        return stop;
    }

    /// <summary>One to a cell on the way to the gate: whoever is in the next cell, or nearer to it, or (both as near) earlier on the roll, goes first.</summary>
    bool Ahead(CrewMember q, CrewMember c, GridPos next)
    {
        if (q == c || q.Deck != next.Deck || q.Inert || Has(q) || !q.Path.Any(Shaft) || Shaft(q.GridPos)) return false;
        // both a hair short of the same cell: the nearer one goes, or each would wait for the other for ever (seen with twenty aboard)
        if (Next(q) is not { } goal || goal.Cell != next.Cell) return q.Cell == next.Cell;
        float mine = c.Pos.DistanceTo(next.Cell), theirs = q.Pos.DistanceTo(next.Cell);
        return theirs < mine - 0.01f || Mathf.Abs(theirs - mine) <= 0.01f && _crew.IndexOf(q) < _crew.IndexOf(c);
    }

    // ---------- the car ----------
    /// <summary>`route` = the way to where somebody belongs who is in the car with nowhere to go. `heard` = deck, sound, level, pitch.</summary>
    public void Tick(float dt, List<CrewMember> crew, Func<CrewMember, List<GridPos>> route, Action<int, string, float, float> heard)
    {
        (_crew, _route, _heard) = (crew, route, heard);
        // at a shift change everybody hurries, and so does the lift
        float pace = Mathf.Clamp(_riders.Select(r => r.Who).Concat(Enumerable.Range(0, Rooms.First).SelectMany(Waiting)).Select(c => c.Speed / TankScene.WalkSpeed).DefaultIfEmpty(1f).Max(), 1f, Fastest);
        for (float left = dt; left > 0.0001f; left -= Slice) Step(Mathf.Min(left, Slice), pace);
    }

    void Step(float dt, float pace)
    {
        Count();
        float fast = dt * pace;
        _apart -= fast;
        switch (Now)
        {
            case Stage.Open: Serve(dt, fast); break;
            case Stage.Closing:
                Gap = Mathf.MoveToward(Gap, 0f, fast / Shut);
                if (Gap > 0f) break;
                (Now, _clock, _from, _time) = (Stage.Moving, 0f, At, PerDeck * Mathf.Abs(Deck - At) + Settle);
                _heard?.Invoke(Mathf.RoundToInt(At), "servo", -17f, 0.55f);
                break;
            case Stage.Moving:
                _clock += fast;
                int was = Mathf.RoundToInt(At);
                At = Mathf.Lerp(_from, Deck, Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, _clock / _time)));
                if (Mathf.RoundToInt(At) != was) _heard?.Invoke(Mathf.RoundToInt(At), "servo", -17f, 0.6f);
                foreach (var r in _riders) r.Who.Deck = r.Deck = Mathf.RoundToInt(At);
                if (_clock < _time) break;
                (Now, At) = (Stage.Opening, Deck);
                Trips++;
                _heard?.Invoke(Deck, "thud", -24f, 1.7f);
                break;
            case Stage.Opening:
                if (Gap == 0f) _heard?.Invoke(Deck, "toggle", -18f, 0.6f);
                Gap = Mathf.MoveToward(Gap, 1f, fast / Opens);
                if (Gap >= 1f) (Now, _clock, _hold) = (Stage.Open, 0f, 0f);
                break;
        }
    }

    /// <summary>Whoever has been put somewhere else in the meantime (a watch settled, a new morning) is not in the car any more; whoever has died or been
    /// switched off in it is laid down in front of the gate.</summary>
    void Count()
    {
        foreach (var r in _riders.ToList())
        {
            if (_crew.Contains(r.Who) && r.Who.Deck == r.Deck && r.Who.Pos.DistanceTo(r.At) < 0.01f && !r.Who.Inert) continue;
            _riders.Remove(r);
            if (r.Who.Inert && r.Who.Deck == r.Deck && Caged(r.Who)) r.Who.PlaceAt(Deck, Gate.front);
        }
    }

    /// <summary>The gate is open: people out first, then people in, then away as soon as everybody stands still.</summary>
    void Serve(float dt, float fast)
    {
        bool busy = false;
        foreach (var r in _riders.OrderByDescending(r => r.Who.Pos.X).ToList())
        {
            if (Target(r.Who) is { } deck && deck != Deck)
            {
                var spot = Stand[r.Spot];
                var step = spot - r.Who.Pos;
                r.Who.Face(step.Length() > 0.02f ? step : Vector2.Right);
                r.Who.Pos = r.At = r.Who.Pos.MoveToward(spot, r.Who.Speed * dt);
                busy |= r.Who.Pos.DistanceTo(spot) > 0.02f;
                continue;
            }
            busy = true;
            if (_apart > 0f) continue;
            _apart = Apart;
            _riders.Remove(r);
            r.Who.SkipTo(p => !Shaft(p));
            if (!r.Who.IsMoving) r.Who.SetPath(_route(r.Who));
        }
        busy |= _crew.Any(c => !Has(c) && c.Deck == Deck && c.IsMoving && Caged(c) && !Stranded(c)); // still stepping out
        if (!busy || _riders.All(r => Target(r.Who) != Deck))
            foreach (var c in Waiting(Deck).OrderBy(c => c.Pos.DistanceTo(Middle)).ToList())
            {
                if (_riders.Count >= Room || _apart > 0f) break;
                _apart = Apart;
                busy = true;
                int spot = Enumerable.Range(0, Room).First(i => _riders.All(r => r.Spot != i));
                _riders.Add(new Rider { Who = c, Spot = spot, Deck = Deck, At = c.Pos });
            }
        if (busy) { _clock = 0f; return; }
        // somebody is nearly here: hold the gate, but not for ever
        _hold += fast;
        if (_riders.Count > 0 && _riders.Count < Room && _hold < Hold && _crew.Any(c => !Has(c) && !c.Inert && c.Deck == Deck && c.IsMoving && c.Pos.DistanceTo(Gate.front) < 2.5f && c.Path.Any(Shaft))) return;
        _clock += fast;
        if (_clock < Dwell || Wanted() is not { } goal) return;
        (Now, _way, Deck, _hold) = (Stage.Closing, Math.Sign(goal - Deck), goal, 0f);
        _heard?.Invoke(Mathf.RoundToInt(At), "toggle", -18f, 0.5f);
    }

    /// <summary>The next stop: on in the same direction while anybody wants that, then back.</summary>
    int? Wanted()
    {
        var stops = _riders.Select(r => Target(r.Who)).OfType<int>().ToHashSet();
        if (_riders.Count < Room) stops.UnionWith(Enumerable.Range(0, Rooms.First).Where(d => Waiting(d).Any()));
        stops.Remove(Deck);
        return stops.Count == 0 ? null : stops.OrderBy(d => Math.Sign(d - Deck) != _way).ThenBy(d => Math.Abs(d - Deck)).First();
    }

    // ---------- how they look in it ----------
    /// <summary>Standing or stepping on the floor of the car, and going up or down with it. Null = not in the lift.</summary>
    public CrewPose? Pose(CrewMember c)
    {
        if (!Caged(c) || c.IsDead) return null;
        var ride = _riders.FirstOrDefault(r => r.Who == c);
        if (ride == null && !c.IsMoving) return null;
        bool still = ride != null && c.Pos.DistanceTo(Stand[ride.Spot]) < 0.02f;
        float lift = Sill * Mathf.Clamp((9.8f - c.Pos.X) / 0.4f, 0f, 1f) - (ride != null ? Rise * Below(c.Deck) : 0f);
        return new CrewPose(c.Burdened ? CrewAction.Carry : still ? CrewAction.Idle : CrewAction.Walk, c.Facing, c.Pos, lift);
    }
}
