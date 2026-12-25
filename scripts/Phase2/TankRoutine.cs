using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>Where people are through the day: bunks at dawn, the table at breakfast, posts on shift, living spaces off shift.</summary>
public partial class TankScene
{
    public const float WalkSpeed = 3f, ShiftChangeSpeed = 7f;
    const int Habitat = 1;

    IEnumerable<CrewMember> LivingCrew => Crew.Where(c => c.IsHuman && !c.IsDead);

    /// <summary>Dawn: everyone wakes in a bunk (day 1 they are still standing under the hull hatch).</summary>
    void PutCrewInBunks()
    {
        CloseSheets();
        if (Sim.Day == 1) return;
        var taken = new HashSet<GridPos>();
        foreach (var c in LivingCrew)
        {
            var bunk = Place(c, "bunks", taken);
            taken.Add(bunk);
            c.PlaceAt(Habitat, bunk.Cell);
            c.OnStation = false;
            c.Activity = Activity.Sleeping;
        }
        SetDeck(Habitat);
    }

    /// <summary>Breakfast: out of the bunks, past the kitchen counter for a mug, around the dining table.</summary>
    void GatherAtTable()
    {
        var kitchen = StationById("replicator").Access;
        var taken = new HashSet<GridPos>();
        int i = 0;
        foreach (var c in LivingCrew)
        {
            var mug = GridPos.Of(Habitat, kitchen[i % kitchen.Length]);
            var path = Pathfinder.FindPath(Decks, c.GridPos, mug);
            var seat = Place(c, "dining", taken);
            taken.Add(seat);
            path.AddRange(Pathfinder.FindPath(Decks, mug, seat));
            c.OnStation = false;
            c.Activity = Activity.Eating;
            c.SetPath(path);
            i++;
        }
        Hint = "";
        SetDeck(Habitat);
    }

    void BeginPlanning()
    {
        SetDeck(CurrentDeck);
        CareOpen = true;
        if (Sim.Story.Locked.FirstOrDefault() is { } sealed_) Sim.Say($"{TankLayout.NameOf(sealed_)} is SEALED by a Steward today.");
        foreach (var c in LivingCrew)
        {
            c.FinishPath();
            c.Activity = Activity.Idle;
        }
        Replan(); // yesterday's zones stand until you change them
        Hint = "PLANNING: crew care [C], duty board [Z]. Everyone works their zone by themselves. END DAY when ready.";
    }

    /// <summary>Shift change: on-shift crew head for their post, everyone else for the living space that fits their activity.</summary>
    void SendToWatch()
    {
        var taken = new HashSet<GridPos>();
        foreach (var c in LivingCrew.Where(c => Sim.OnShift(c, Sim.Watch) && c.Post != null)) taken.Add(c.Post.Value);
        foreach (var c in LivingCrew)
        {
            c.OnStation = false;
            bool onShift = Sim.OnShift(c, Sim.Watch) && c.Post != null;
            if (Sim.OnRounds(c, Sim.Watch)) { c.Speed = Rooms.Main(c.Deck) == c.Zone.Deck() ? WalkSpeed : ShiftChangeSpeed; if (c.IsMoving) c.Stop(); continue; } // see Patrol
            var goal = onShift ? c.Post.Value : LivingSpot(c, taken);
            taken.Add(goal);
            c.Speed = ShiftChangeSpeed;
            c.SetPath(Pathfinder.FindPath(Decks, c.GridPos, goal));
            c.OnStation = c.GridPos == goal && TakesPost(c);
        }
        foreach (var u in Crew.Where(c => c.IsSteward && !c.Inert && c.Post != null))
        {
            u.Speed = StewardShiftSpeed;
            SendTo(u, u.Post.Value);
        }
    }

    /// <summary>They are at the post this watch has given them, and it is their shift.</summary>
    bool TakesPost(CrewMember c) => Cycle.HandsFree && c.Post is { } p && c.GridPos == p && (c.IsSteward || Sim.OnShift(c, Sim.Watch));

    /// <summary>The watch is about to resolve: nobody is left walking.</summary>
    void SettleWatch()
    {
        DropJobs();
        foreach (var c in LivingCrew)
        {
            if (Sim.OnRounds(c, Sim.Watch)) { c.OnStation = false; if (Rooms.Main(c.Deck) != c.Zone.Deck()) c.FinishPath(); continue; } // still walking, and that is the job
            c.FinishPath();
            c.Speed = WalkSpeed;
            c.OnStation = Sim.OnShift(c, Sim.Watch) && c.Post != null;
        }
        foreach (var u in Crew.Where(c => c.IsSteward && !c.Inert))
        {
            if (u.Post != null) { u.FinishPath(); u.OnStation = true; }
            u.Speed = CrewRoster.StewardSpeed;
        }
    }

    GridPos LivingSpot(CrewMember c, HashSet<GridPos> taken) => Place(c, c.Activity switch
    {
        Activity.Sleeping => "bunks", Activity.Showering => "washroom", Activity.Treatment => "medbay",
        Activity.Downtime => "entertainment", _ => "dining",
    }, taken);

    /// <summary>A free place at a living space: this person's own bunk or stool if they have one, else the first free one, else a seat at the table.</summary>
    GridPos Place(CrewMember c, string id, HashSet<GridPos> taken)
    {
        var station = StationById(id);
        var spots = station.Access.Concat(StationById("dining").Access).Select(p => GridPos.Of(Habitat, p)).ToList();
        if (CrewPoses.OwnPlace(c.Id, station) is { } own && !taken.Contains(GridPos.Of(Habitat, own))) return GridPos.Of(Habitat, own);
        foreach (var p in spots) if (!taken.Contains(p)) return p;
        // more people than beds and stools (up to CrewRoster.MaxAboard): a bedroll on the floor by the bunks, a mug held standing at the table
        return GridPos.Of(Habitat, Decks[Habitat].Nearest(station.Access, p => taken.Contains(GridPos.Of(Habitat, p))));
    }

    /// <summary>Move every animation on by one tick (drawing only).</summary>
    public void Animate(float dt)
    {
        foreach (var c in Crew)
        {
            if (c.IsDead) continue;
            var pose = CrewPoses.For(this, c);
            c.Anim.Tick(pose, c.Deck, dt);
            if (c.IsSteward) c.Anim.Eye = StewardLook.EyeColor(c, Sim.StageOf(c), _anim);
            if (!c.IsMoving) c.Facing = pose.Facing; // so they set off from the way they were looking
        }
    }
}
