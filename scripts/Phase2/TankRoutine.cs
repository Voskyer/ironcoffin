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
        CareOpen = false;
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
        Hint = "PLANNING: set crew care [C], then click a crewmate and a station. END DAY when ready.";
        SetDeck(CurrentDeck);
        CareOpen = true;
        if (Sim.Story.Locked.FirstOrDefault() is { } sealed_) Sim.Say($"{TankLayout.NameOf(sealed_)} is SEALED by a Steward today.");
        foreach (var c in LivingCrew)
        {
            c.FinishPath();
            c.Activity = Activity.Idle;
            if (c.AssignedStation is { } old && Sim.Story.Locked.Contains(old)) { c.AssignedStation = null; c.Post = null; }
            // yesterday's job carries over until you change it
            if (c.AssignedStation != null) Assign(c, StationById(c.AssignedStation));
        }
        Hint = "PLANNING: set crew care [C], then click a crewmate and a station. END DAY when ready.";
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
            var goal = onShift ? c.Post.Value : LivingSpot(c, taken);
            taken.Add(goal);
            c.Speed = ShiftChangeSpeed;
            c.SetPath(Pathfinder.FindPath(Decks, c.GridPos, goal));
        }
    }

    /// <summary>The watch is about to resolve: nobody is left walking.</summary>
    void SettleWatch()
    {
        foreach (var c in LivingCrew)
        {
            c.FinishPath();
            c.Speed = WalkSpeed;
            c.OnStation = Sim.OnShift(c, Sim.Watch) && c.Post != null;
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
        return spots.FirstOrDefault(p => !taken.Contains(p), spots[0]);
    }

    /// <summary>Move every animation on by one tick (drawing only).</summary>
    void Animate(float dt)
    {
        foreach (var c in Crew)
        {
            if (c.IsDead) continue;
            var pose = CrewPoses.For(this, c);
            c.Anim.Tick(pose, c.Deck, dt);
            if (c.IsSteward) c.Anim.Eye = StewardLook.EyeColor(c, Sim.Story.Stage, _anim);
            if (!c.IsMoving) c.Facing = pose.Facing; // so they set off from the way they were looking
        }
    }
}
