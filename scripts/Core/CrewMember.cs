using System.Collections.Generic;
using Godot;

namespace IronCoffin.Core;

public enum CrewStatus { Asleep, Lax, Waking, Running, Boarded, Abandoned, Commander }

/// <summary>A human crewmate, the Commander, or a Steward. Holds personality, vitals and grid movement.</summary>
public sealed class CrewMember
{
    public string Id, Name, Role, Gender, Trait, Flaw, Belief;
    public Color Color;
    /// <summary>Whose pictures to use when they are not filed under the id ("hale_f"), and whether the ship's uniform is on. Drawing only: see Core/Wardrobe.cs.</summary>
    public string Body;
    public bool Uniform;
    public string BaseLook => Body ?? Id;
    public string Look => Uniform ? BaseLook + Wardrobe.Suffix : BaseLook;
    /// <summary>The short name on cards, tags and callouts.</summary>
    public string Surname => Name[(Name.LastIndexOf(' ') + 1)..];
    public bool IsSteward, IsCommander;

    // Phase 1
    public CrewStatus Status = CrewStatus.Asleep;
    public float WakeDelay;
    public string Idle = "asleep"; // flavour text shown when lax

    // Phase 2 vitals
    public float Stress = 20f, Health = 100f;
    /// <summary>The Commander's standing decision: which part of the tank this person looks after.</summary>
    public Zone Zone = Zone.OffDuty;
    /// <summary>Emergency order for today: this exact station, whatever the zone needs. Cleared at lights out.</summary>
    public string Forced;
    /// <summary>Pulled off rest for this watch because the zone has a crisis.</summary>
    public bool CalledOut;
    public string AssignedStation; // the post they hold right now (auto-duty picks it), or null
    public bool OnStation;          // arrived at the assigned station's access cell

    // Living needs (0-100). Hunger/Thirst/Fatigue: high is bad. Hygiene: high is good.
    public float Hunger = 25f, Thirst = 20f, Fatigue = 25f, Hygiene = 75f;
    // How this person feels about the Commander
    public float Trust = 50f, Resentment;
    // The Commander's daily choices for this person
    public Share Food = Share.Normal, Water = Share.Normal;
    public ShiftKind Shift = ShiftKind.Day;
    public Activity Activity = Activity.Idle;
    public GridPos? Post;           // the access cell held at the assigned station
    public bool ShoweredToday;
    public bool IsDead => IsHuman && Health <= 0f;

    // Steward upkeep
    public float Battery = 100f, Oil = 100f;
    public bool Dormant;            // battery flat
    public bool Deactivated;        // never switched on, or put back to sleep
    public bool Inert => Dormant || Deactivated || IsDead;

    // Movement
    public Vector2 Pos;
    public int Deck;
    public Facing Facing = Facing.SE;
    public bool FaceLeft => Facing.IsLeft();
    /// <summary>Drawing state only (frame, seat, facing). Never read by the simulation, never saved.</summary>
    public readonly CrewAnimator Anim = new();
    /// <summary>Drawing only: what they are doing at a spot on their rounds (Phase2/Patrol.cs). Never saved.</summary>
    public (CrewAction Act, Facing Look)? Checking;
    /// <summary>They have a shell in their arms (for show: see JobBeats).</summary>
    public bool Burdened;
    public float Speed = 4.2f; // tiles per second
    readonly Queue<GridPos> _path = new();

    public Vector2I Cell => Iso.Round(Pos);
    public GridPos GridPos => GridPos.Of(Deck, Cell);
    public bool IsMoving => _path.Count > 0;
    public GridPos? Destination { get; private set; }
    /// <summary>The steps still to go, next one first.</summary>
    public IEnumerable<GridPos> Path => _path;
    public bool IsHuman => !IsSteward;

    public void PlaceAt(int deck, Vector2I cell)
    {
        Deck = deck;
        Pos = new Vector2(cell.X, cell.Y);
        _path.Clear();
        Destination = null;
    }

    public void SetPath(List<GridPos> path)
    {
        _path.Clear();
        foreach (var p in path) _path.Enqueue(p);
        Destination = path.Count > 0 ? path[^1] : null;
    }

    /// <summary>Turn to face a grid-space direction of travel.</summary>
    public void Face(Vector2 gridDir) => Facing = Facings.FromGrid(gridDir, Facing);

    public void Stop() { _path.Clear(); Destination = null; }

    /// <summary>Jump straight to the end of the current path (used when a planned shift starts executing).</summary>
    public bool FinishPath()
    {
        if (Destination is not { } d) return false;
        Deck = d.Deck;
        Pos = new Vector2(d.X, d.Y);
        Stop();
        return true;
    }

    /// <summary>Leave out the steps in front of the first one that `keep` wants (somebody else carried them that far).</summary>
    public void SkipTo(System.Func<GridPos, bool> keep) { while (_path.Count > 0 && !keep(_path.Peek())) _path.Dequeue(); if (_path.Count == 0) Destination = null; }

    /// <summary>Advance along the path. Returns true on the frame the final node is reached. `barred` = that step cannot be taken now (a shut gate, a
    /// queue): they stand and wait. Without it a change of deck is a jump.</summary>
    public bool StepMove(double dt, System.Func<CrewMember, GridPos, bool> barred = null)
    {
        if (_path.Count == 0) return false;
        float budget = Speed * (float)dt;
        while (budget > 0f && _path.Count > 0)
        {
            var next = _path.Peek();
            if (barred?.Invoke(this, next) == true) return false;
            if (next.Deck != Deck)
            {
                // lift ride: snap to the matching lift cell on the next deck
                Deck = next.Deck;
                Pos = new Vector2(next.X, next.Y);
                _path.Dequeue();
                budget -= 1f;
                continue;
            }
            var target = new Vector2(next.X, next.Y);
            var delta = target - Pos;
            float dist = delta.Length();
            Face(delta);
            if (dist <= budget)
            {
                Pos = target;
                budget -= dist;
                _path.Dequeue();
            }
            else
            {
                Pos += delta / dist * budget;
                budget = 0f;
            }
        }
        if (_path.Count == 0)
        {
            Destination = null;
            return true;
        }
        return false;
    }

    public string StatusLabel => Status switch
    {
        CrewStatus.Asleep => "ASLEEP",
        CrewStatus.Lax => "LAX",
        CrewStatus.Waking => "WAKING",
        CrewStatus.Running => "RUNNING",
        CrewStatus.Boarded => "ABOARD",
        CrewStatus.Abandoned => "ABANDONED",
        _ => "COMMANDER",
    };
}
