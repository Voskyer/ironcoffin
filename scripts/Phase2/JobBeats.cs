using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>One step of a job: walk there (with or without a shell in the arms), then do something for a while.</summary>
public readonly record struct Stage(GridPos At, CrewAction Act, Facing Look, float Seconds, bool Laden = false);

/// <summary>The trades at work (v0.24). The gun crew fetch shells from the magazine, carry them across the deck and ram them into a breech; the cook
/// goes from the stove to the board; the medic dresses whoever is on the cot, or winds bandages. Presentation only, exactly like Patrol: no
/// simulation dice, no stat, no shell counted, nothing saved. Whoever holds a post is still counted at it.</summary>
public partial class TankScene
{
    sealed class Job
    {
        public readonly Queue<Stage> Todo = new();
        public Stage Now;
        public bool There;
        public float Left;
        public string Gun; // whose breech, so that two people never load the same gun
    }

    /// <summary>How long two hands need: lifting a shell out of the rack, ramming it home (the length of the painted clip), and wiping them after.</summary>
    const float LiftOut = 1.8f, RamHome = 2.4f;
    const int LoadersAtOnce = 2;
    static readonly string[] Guns = { "cannon", "cannon2", "mortar" }, Loaders = { "brandt", "volkova" };
    readonly Dictionary<CrewMember, Job> _jobs = new();
    readonly Dictionary<CrewMember, float> _breather = new();

    /// <summary>Somebody is in the middle of a job that may take them away from the cell they are counted at.</summary>
    public bool AtJob(CrewMember c) => _jobs.ContainsKey(c);

    void Jobs(float dt)
    {
        foreach (var c in Crew.Where(c => c.IsHuman && !c.Inert))
        {
            if (_jobs.TryGetValue(c, out var job))
            {
                if (AutoDuty.ReactorCrisis(Sim) && c.Zone == Zone.Engineering || c.Forced != null && c.Post?.Deck != c.Deck) Drop(c);
                else Work(c, job, dt);
                continue;
            }
            float wait = _breather[c] = _breather.GetValueOrDefault(c, Between(1f, 5f)) - dt;
            if (wait > 0f || c.IsMoving || c.Checking != null) continue;
            _breather[c] = c.AssignedStation == null || Trade(c.AssignedStation) ? Between(5f, 13f) : Between(18f, 34f); // the loader leaves a set only now and then
            if (Plan(c) is { } plan && Seconds(c, plan) < TimeLeft) Begin(c, plan);
        }
    }

    /// <summary>A job is only begun when it can be finished before the shift changes. With the clock standing there is all the time in the world.</summary>
    float TimeLeft => Cycle.Phase == DayPhase.Resolving ? Cycle.WatchLeft - 1f : float.MaxValue;

    float Seconds(CrewMember c, Job job)
    {
        float s = 0f;
        var at = c.GridPos;
        foreach (var st in job.Todo) { s += st.Seconds + Pathfinder.FindPath(Decks, at, st.At).Count * 1.2f / WalkSpeed; at = st.At; }
        return s + 2f;
    }

    /// <summary>On duty in this deck, either holding the post or walking rounds.</summary>
    bool Free(CrewMember c, Zone zone)
    {
        if (c.Zone != zone || Rooms.Main(c.Deck) != zone.Deck() || Rooms.Is(c.Deck)) return false;
        return Planning ? c.Fatigue < 85f : Sim.OnShift(c, Mathf.Min(Sim.Watch, Sim.WatchesPerDay - 1));
    }

    static bool Trade(string post) => Guns.Contains(post) || post is "magazine" or "replicator" or "medbay";

    Job Plan(CrewMember c)
    {
        if (c.Post is { } p && c.GridPos != p) return null; // still on the way there
        string post = c.AssignedStation;
        if (Free(c, Zone.Command) && (Guns.Contains(post) || post == "magazine" || Loaders.Contains(c.Id) && !Sim.Threat.Active)) return ShellRun(c, Guns.Contains(post) ? post : null);
        if (Free(c, Zone.Habitat) && (post == "replicator" || post == null && c.Id == "pereira")) return Galley(c);
        if (Free(c, Zone.Habitat) && (post == "medbay" || post == null && c.Id == "tanaka")) return Medbay(c);
        return null;
    }

    bool Taken(CrewMember me, GridPos at) => Crew.Any(o => o != me && !o.IsDead && (o.GridPos == at || o.Destination == at || o.Post == at && o.OnStation || _jobs.TryGetValue(o, out var j) && (j.Now.At == at || j.Todo.Any(s => s.At == at))));

    /// <summary>A free cell of a station to work from, and the way to look from it. The one somebody already stands on is theirs.</summary>
    (GridPos at, Facing look)? Spot(CrewMember c, string id)
    {
        var s = StationById(id);
        foreach (var cell in s.Access.OrderBy(a => c.Post?.Cell == a && c.Post?.Deck == s.Deck ? 0 : 1).ThenBy(a => CrewPoses.Toward(Decks[s.Deck], s, a, Facing.NE).IsBack() ? 0 : 1))
        {
            var at = GridPos.Of(s.Deck, cell);
            if (!Taken(c, at)) return (at, CrewPoses.Toward(Decks[s.Deck], s, cell, Facing.NE));
        }
        return null;
    }

    /// <summary>Magazine, shell, breech.</summary>
    Job ShellRun(CrewMember c, string gun, bool now = false)
    {
        if (Sim.Shells < 1f || Sim.SilentRunning || !now && _jobs.Values.Count(j => j.Gun != null) >= LoadersAtOnce) return null;
        gun ??= Guns.Where(g => !Sim.Story.Locked.Contains(g) && _jobs.Values.All(j => j.Gun != g)).OrderBy(_ => _whim.Next()).FirstOrDefault();
        if (gun == null || _jobs.Values.Any(j => j.Gun == gun)) return null;
        // whoever minds the magazine hands it out; from beside them is near enough
        if ((Spot(c, "magazine") ?? Beside(c, "magazine")) is not { } rack || Spot(c, gun) is not { } breech) return null;
        var job = new Job { Gun = gun };
        job.Todo.Enqueue(new Stage(rack.at, CrewAction.OperateStation, rack.look, LiftOut));
        job.Todo.Enqueue(new Stage(breech.at, CrewAction.Load, breech.look, RamHome, true));
        job.Todo.Enqueue(new Stage(breech.at, CrewAction.OperateStation, breech.look, Between(1.5f, 3f)));
        return job;
    }

    (GridPos at, Facing look)? Beside(CrewMember c, string id)
    {
        var s = StationById(id);
        foreach (var f in Facings.All)
        {
            var at = GridPos.Of(s.Deck, s.Access[0] + (Vector2I)f.Grid());
            if (Decks[s.Deck].Walkable(at.Cell) && !Taken(c, at)) return (at, f.Opposite());
        }
        return null;
    }

    /// <summary>The stove behind, the board in front: the cook turns from one to the other, and changes places now and then.</summary>
    Job Galley(CrewMember c)
    {
        if (Sim.SilentRunning || Spot(c, "replicator") is not { } at) return null;
        var job = new Job();
        for (int i = 0; i < 2; i++)
        {
            job.Todo.Enqueue(new Stage(at.at, CrewAction.Chop, Facing.SW, Between(3.5f, 6f)));
            job.Todo.Enqueue(new Stage(at.at, CrewAction.Cook, Facing.NE, Between(4f, 7f)));
        }
        return job;
    }

    /// <summary>Somebody on the cot is seen to first. With nobody hurt there are dressings to wind.</summary>
    Job Medbay(CrewMember c)
    {
        if (Spot(c, "medbay") is not { } at) return null;
        var job = new Job();
        job.Todo.Enqueue(new Stage(at.at, CrewAction.Treat, Patient == null ? Facing.SE : at.look, Between(5f, 9f)));
        if (Patient == null) job.Todo.Enqueue(new Stage(at.at, CrewAction.OperateStation, at.look, Between(2f, 4f)));
        return job;
    }

    /// <summary>Whoever is sitting on the edge of the cot.</summary>
    public CrewMember Patient => LivingCrew.FirstOrDefault(c => c.Deck == Habitat && c.Activity == Activity.Treatment && !c.IsMoving && StationById("medbay").Access.Contains(c.Cell));

    /// <summary>A main gun or the mortar has just been fired: whoever mans it has the next one up at once.</summary>
    void Reload(string key)
    {
        foreach (string gun in key switch { "cannon" => new[] { "cannon" }, "salvo" => new[] { "cannon", "cannon2" }, "mortar" => new[] { "mortar" }, _ => System.Array.Empty<string>() })
        {
            var crew = Crew.FirstOrDefault(c => c.IsHuman && !c.Inert && c.AssignedStation == gun && c.GridPos == c.Post && !AtJob(c));
            if (crew != null && ShellRun(crew, gun, true) is { } job && Seconds(crew, job) < TimeLeft) Begin(crew, job);
        }
    }

    void Begin(CrewMember c, Job job)
    {
        _walks.Remove(c);
        _jobs[c] = job;
        Next(c, job);
    }

    void Next(CrewMember c, Job job)
    {
        c.Checking = null;
        c.Burdened = false;
        if (!job.Todo.TryDequeue(out var st)) { Finish(c); return; }
        job.Now = st;
        job.There = false;
        c.Burdened = st.Laden;
        c.Speed = st.Laden ? WalkSpeed * 0.7f : WalkSpeed;
        if (c.GridPos != st.At) c.SetPath(Pathfinder.FindPath(Decks, c.GridPos, st.At));
    }

    void Work(CrewMember c, Job job, float dt)
    {
        if (c.IsMoving) return;
        if (!job.There)
        {
            if (c.GridPos != job.Now.At) { Drop(c); return; }
            job.There = true;
            job.Left = job.Now.Seconds;
            c.Burdened = false;
            c.Checking = (job.Now.Act, job.Now.Look);
            if (job.Now.Act == CrewAction.Load && c.Deck == CurrentDeck) Sfx?.Play("toggle", -9f, 0.45f);
            return;
        }
        job.Left -= dt;
        if (job.Left <= 0f) Next(c, job);
    }

    void Finish(CrewMember c)
    {
        Clear(c);
        if (c.Post is { } post && c.GridPos != post) c.SetPath(Pathfinder.FindPath(Decks, c.GridPos, post));
    }

    void Clear(CrewMember c)
    {
        _jobs.Remove(c);
        c.Checking = null;
        c.Burdened = false;
        c.Speed = c.IsSteward ? CrewRoster.StewardSpeed : WalkSpeed;
    }

    /// <summary>Something matters more: the shell goes back in its rack and they return to their post.</summary>
    void Drop(CrewMember c)
    {
        Clear(c);
        c.Stop();
        if (c.Post is { } post) SendTo(c, post);
    }

    void DropJobs()
    {
        foreach (var c in _jobs.Keys.ToList()) { c.Stop(); Finish(c); } // still counted at the post they walk back to
        _breather.Clear();
    }
}
