using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Mercy;

/// <summary>Gone = dead before anybody got there. Nobody is told so until they have been found.</summary>
public enum SoulState { Trapped, AtDoor, Coming, Carried, Out, Gone }

/// <summary>One of the crew of the Small Mercy during the run.</summary>
public sealed class Soul
{
    public string Id;
    public Dict Words;
    public CrewMember Body;
    public SoulState State;
    /// <summary>Somebody has got near enough to see how they are.</summary>
    public bool Found;
    public bool Beyond => MercyPlan.Places[Id].at.Y < MercyPlan.Bulkhead;
    public string Name => Sv.S(Words, "name");
}

/// <summary>Something that has to be done by hand: hold [E] beside it.</summary>
public sealed class MercyJob
{
    public string Id, Need;
    public Vector2I Cell;
    public float Seconds, Worked;
    public bool Beyond; // the far side of the lift door
    public bool Finished => Worked >= Seconds;
    public float Part => Mathf.Clamp(Worked / Seconds, 0f, 1f);
}

/// <summary>The rules of the 90 seconds inside the Small Mercy. No nodes, no dice (who is alive and what is lying about comes in with the MercyRoll): the scene feeds it a direction and whether [E] is held.
/// Two of the crew cut the lift door by themselves; everything else is where the Commander chooses to stand.</summary>
public sealed partial class MercyRun
{
    public const float Duration = 90f, Reach = 1.5f, Last = 20f, Sight = 4.6f;
    /// <summary>The door: how much there is to cut, and what each pair of hands does to it in a second.</summary>
    public const float DoorWork = 100f, CutterRate = 1f, CommanderRate = 1.5f, HaskRate = 1.5f;
    /// <summary>What it costs when Wick lets go of the valve, and how fast somebody runs with Marrow over a shoulder.</summary>
    public const float ValveCost = 12f, CarrySpeed = 1.7f;

    public readonly CrewMember Cmdr = CrewRoster.Commander();
    public readonly List<CrewMember> Party;
    public readonly List<Soul> Souls;
    public readonly List<MercyJob> Jobs = new();
    public readonly Dictionary<Vector2I, char> Fallen = new();
    /// <summary>Clock reading when each piece came down (drawing).</summary>
    public readonly Dictionary<Vector2I, float> FellAt = new();
    public readonly MercyResult Result = new();
    public DeckGrid Grid { get; private set; } = MercyPlan.Build(false);
    public float TimeLeft { get; private set; } = Duration;
    public float Door { get; private set; }
    public bool DoorOpen { get; private set; }
    public bool Started { get; private set; }
    public bool Done { get; private set; }
    /// <summary>What the Commander is working at now (null = nothing), and what is close enough to work at.</summary>
    public string Working { get; private set; }
    public MercyJob Near { get; private set; }
    public bool NearDoor { get; private set; }
    public Soul Carried => Souls.FirstOrDefault(s => s.State == SoulState.Carried);
    /// <summary>One line on screen, and who or what said it.</summary>
    public event Action<string> Said;
    public event Action<string, float, float> Heard;
    public event Action Shook, Ended;

    int _lurch;
    bool _last;

    /// <summary>`aboard` = the people as they are on the hull, so that everybody looks the same in here.</summary>
    public MercyRun(IEnumerable<string> with, MercyRoll roll = null, IReadOnlyList<CrewMember> aboard = null)
    {
        roll ??= MercyRoll.Everyone();
        Result.Alive.IntersectWith(roll.Alive);
        var all = CrewRoster.Crewmates();
        Party = with.Select(id => all.First(c => c.Id == id)).ToList();
        foreach (var c in Party.Prepend(Cmdr)) Wardrobe.Match(c, aboard?.FirstOrDefault(h => h.Id == c.Id));
        Result.With = Party.Select(c => c.Id).ToArray();
        Cmdr.PlaceAt(0, MercyPlan.Start);
        for (int i = 0; i < Party.Count; i++) { Party[i].PlaceAt(0, MercyPlan.Hatch[i * 2]); Party[i].Speed = 3.8f; }
        Souls = MercyBook.People.Select(p => new Soul { Id = Sv.S(p, "id"), Words = p, Body = new CrewMember { Id = "mercy_" + Sv.S(p, "id"), Name = Sv.S(p, "name"), Speed = Sv.S(p, "id") == "goat" ? 5f : 3.4f } }).ToList();
        foreach (var s in Souls) { s.Body.PlaceAt(0, MercyPlan.Places[s.Id].at); if (!roll.Alive.Contains(s.Id)) s.State = SoulState.Gone; }
        foreach (var (item, cell) in roll.Loot) Loot.Add(new MercyLoot { Def = Items.Get(item), Cell = cell });
        void Job(string id, float seconds, string need = null) { if (need != null || roll.Alive.Contains(id)) Jobs.Add(new MercyJob { Id = id, Cell = MercyPlan.Places[id].at, Seconds = seconds, Need = need ?? Sv.S(MercyBook.Person(id), "need"), Beyond = MercyPlan.Places[id].at.Y < MercyPlan.Bulkhead }); }
        Job("hask", 7f); Job("renn", 5f); Job("marrow", 2f); Job("wick", 2f); Job("goat", 1f);
        foreach (string book in new[] { "log", "ledger" }) Job(book, book == "log" ? 2f : 4f, Sv.S(Sv.D(MercyBook.Data, book), "need"));
    }

    public void Start()
    {
        if (Started) return;
        Started = true;
        Said?.Invoke(Sv.S(MercyBook.Data, "start"));
        for (int i = 0; i < Party.Count; i++) Send(Party[i], MercyPlan.Cutters[i]);
    }

    /// <summary>Null for somebody who is past helping.</summary>
    public MercyJob Job(string id) => Jobs.FirstOrDefault(j => j.Id == id);
    public Soul Soul(string id) => Souls.First(s => s.Id == id);
    public bool InHatch(Vector2 at) => Grid.At(Iso.Round(at)) == 'H';
    static string DoorWord(string key) => Sv.S(Sv.D(MercyBook.Data, "door"), key);

    public void Tick(float dt, Vector2 dir, bool hold)
    {
        if (!Started || Done) return;
        TimeLeft = Mathf.Max(0f, TimeLeft - dt);
        Look();
        bool press = hold && !_held;
        _held = hold;
        if (press && NearLoot is { } it) Take(it);
        Working = !hold || NearLoot != null ? null : NearDoor ? "door" : Near?.Id;
        if (Working == null) Move(dt, dir);
        else if (Near is { } job && !NearDoor) { Cmdr.Face(MercyPlan.Places[job.Id].by - Cmdr.Pos); Work(job, dt); }
        else Cmdr.Face(MercyPlan.Door - Cmdr.Pos);
        Cut(dt);
        foreach (var c in Party) c.StepMove(dt);
        foreach (var s in Souls) Follow(s, dt);
        if (Carried is { } load && InHatch(Cmdr.Pos)) Free(load);
        Bank();
        foreach (var s in Souls.Where(s => !s.Found && Seen(s))) Find(s);
        if (_lurch < MercyPlan.Lurches.Length && TimeLeft <= MercyPlan.Lurches[_lurch].at) Lurch();
        if (!_last && TimeLeft <= Last)
        {
            _last = true;
            Said?.Invoke(Sv.S(MercyBook.Data, "last"));
            for (int i = 0; i < Party.Count; i++) Send(Party[i], MercyPlan.Hatch[3 + i]);
        }
        if (TimeLeft <= 0f) End();
    }

    /// <summary>What can be done from where the Commander stands.</summary>
    void Look()
    {
        float D(Vector2I c) => Cmdr.Pos.DistanceTo(c);
        Near = Carried != null ? null : Jobs.Where(j => !j.Finished && (!j.Beyond || DoorOpen) && D(j.Cell) < Reach).OrderBy(j => D(j.Cell)).FirstOrDefault();
        NearDoor = !DoorOpen && Near == null && D(MercyPlan.Door) < Reach + 0.4f;
        LookForLoot();
    }

    bool Seen(Soul s) => s.State != SoulState.Trapped && s.State != SoulState.Gone || TimeLeft < Duration - 2.5f && (!s.Beyond || DoorOpen)
        && (!s.Beyond || Cmdr.Pos.DistanceTo(s.Body.Pos) < Sight || Party.Any(p => p.Pos.DistanceTo(s.Body.Pos) < 1.3f));

    /// <summary>Near enough to see them: they shout, or they do not.</summary>
    void Find(Soul s)
    {
        s.Found = true;
        if (s.State == SoulState.Trapped) Said?.Invoke(Sv.S(s.Words, "call"));
        else if (s.State == SoulState.Gone) Said?.Invoke(Sv.S(s.Words, "gone"));
        if (s.Id == "renn" && s.State == SoulState.Gone && !_last && Party.Count > 1) Send(Party[1], MercyPlan.Cutters[1]); // nothing to be done here: back to the door
    }

    void Move(float dt, Vector2 dir)
    {
        if (dir == Vector2.Zero) return;
        Cmdr.Face(dir);
        var step = dir * (Carried != null ? CarrySpeed : Cmdr.Speed * (1f - SlotDrag * Carry.UsedSlots)) * dt;
        var p = Cmdr.Pos;
        if (Clear(new Vector2(p.X + step.X, p.Y))) p.X += step.X;
        if (Clear(new Vector2(p.X, p.Y + step.Y))) p.Y += step.Y;
        Cmdr.Pos = p;
    }

    bool Clear(Vector2 g)
    {
        const float r = 0.28f;
        return Grid.Walkable(Iso.Round(g + new Vector2(-r, -r))) && Grid.Walkable(Iso.Round(g + new Vector2(r, -r))) && Grid.Walkable(Iso.Round(g + new Vector2(-r, r))) && Grid.Walkable(Iso.Round(g + new Vector2(r, r)));
    }

    // ---------- the lift door ----------
    public bool AtDoor(int cutter) => cutter < Party.Count && Party[cutter].Cell == MercyPlan.Cutters[cutter] && !Party[cutter].IsMoving;
    public int Cutting => DoorOpen ? 0 : Enumerable.Range(0, Party.Count).Count(AtDoor);
    public bool HaskCuts => Soul("hask") is { State: SoulState.AtDoor, Body.IsMoving: false };
    public float DoorRate => Cutting * CutterRate + (Working == "door" ? CommanderRate : 0f) + (HaskCuts ? HaskRate : 0f);

    void Cut(float dt)
    {
        if (DoorOpen) return;
        if (Door == 0f && DoorRate > 0f) Said?.Invoke(DoorWord("cut"));
        Door += DoorRate * dt;
        if (Door < DoorWork) return;
        DoorOpen = true;
        Rebuild();
        Said?.Invoke(DoorWord("open"));
        Heard?.Invoke("slam", -2f, 1f);
        Shook?.Invoke();
        if (Soul("hask") is { State: SoulState.AtDoor } hask) Leave(hask);
        if (!_last && Party.Count > 1) Send(Party[1], MercyPlan.Places["renn"].at + Vector2I.Down); // the other one stays and holds it up
    }

    // ---------- the people ----------
    void Work(MercyJob job, float dt)
    {
        job.Worked += dt;
        if (job.Finished) Release(job);
    }

    void Release(MercyJob job)
    {
        job.Worked = job.Seconds;
        if (job.Id is "log" or "ledger")
        {
            Coat.Add(job.Id);
            Said?.Invoke(Sv.S(Sv.D(MercyBook.Data, job.Id), "say"));
            Heard?.Invoke("pickup", -4f, 1f);
            return;
        }
        var s = Soul(job.Id);
        Said?.Invoke(Sv.S(s.Words, "done"));
        Heard?.Invoke(job.Id == "goat" ? "pickup" : "bark", -6f, 1f);
        switch (job.Id)
        {
            case "marrow": PutDown(); s.State = SoulState.Carried; return;
            case "wick": TimeLeft = Mathf.Max(5f, TimeLeft - ValveCost); Heard?.Invoke("groan", 0f, 1.3f); Shook?.Invoke(); break;
            case "hask" when !DoorOpen: s.State = SoulState.AtDoor; Send(s.Body, MercyPlan.Cutters[2]); return;
        }
        Leave(s);
    }

    void Leave(Soul s)
    {
        s.State = SoulState.Coming;
        Send(s.Body, MercyPlan.Hatch[System.Array.IndexOf(MercyBook.Ids, s.Id) % 3]);
    }

    void Follow(Soul s, float dt)
    {
        if (s.State == SoulState.Carried) { s.Body.Pos = Cmdr.Pos; return; }
        if (s.State is SoulState.Trapped or SoulState.Out or SoulState.Gone) { if (s.Id == "renn" && s.State == SoulState.Trapped) HelpRenn(dt); return; }
        s.Body.StepMove(dt);
        if (s.State == SoulState.Coming && !s.Body.IsMoving && InHatch(s.Body.Pos)) Free(s);
    }

    /// <summary>The one who is not holding the door starts on the rack over Renn. It takes two to get it right off her.</summary>
    public const float AloneUpTo = 0.6f;
    void HelpRenn(float dt)
    {
        var job = Job("renn");
        if (!DoorOpen || job.Finished || Party.Count < 2 || Party[1].IsMoving || Party[1].Pos.DistanceTo(job.Cell) > 1.2f) return;
        if (job.Part < AloneUpTo) job.Worked = Mathf.Min(job.Seconds * AloneUpTo, job.Worked + dt * 0.5f);
    }

    void Free(Soul s)
    {
        s.State = SoulState.Out;
        Result.Saved.Add(s.Id);
        Said?.Invoke(Sv.S(s.Words, "out"));
        Heard?.Invoke("bank", -8f, 0.8f);
    }

    // ---------- the hull ----------
    void Lurch()
    {
        var bodies = Party.Concat(Souls.Where(s => s.State != SoulState.Out).Select(s => s.Body)).Append(Cmdr).ToList();
        foreach (var (cell, piece) in MercyPlan.Lurches[_lurch].falls)
        {
            if (bodies.Any(b => b.Pos.DistanceTo(cell) < 1f) || Loot.Any(l => l.Cell == cell)) continue; // it never lands on anybody, or buries what was put down there
            Fallen[cell] = piece;
            FellAt[cell] = TimeLeft;
        }
        Said?.Invoke(DataFile.Strings(MercyBook.Data, "lurch")[_lurch]);
        _lurch++;
        Rebuild();
        Heard?.Invoke("thud", 2f, 0.7f);
        Shook?.Invoke();
    }

    void Rebuild()
    {
        Grid = MercyPlan.Build(DoorOpen, Fallen);
        foreach (var b in Party.Concat(Souls.Select(s => s.Body))) if (b.Destination is { } to) Send(b, to.Cell); // round what has just come down
    }

    void Send(CrewMember c, Vector2I to) => c.SetPath(Pathfinder.FindPath(new[] { Grid }, c.GridPos, GridPos.Of(0, to)));

    // ---------- the end ----------
    /// <summary>Why the hatch cannot be shut yet, or "".</summary>
    public string Wait => !InHatch(Cmdr.Pos) ? "GET TO THE HATCH FIRST." : Souls.FirstOrDefault(s => s.State is SoulState.Coming) is { } s ? $"NOT YET: {s.Name} IS STILL COMING." : "";

    /// <summary>[Enter] in the hatch: shut it before the clock runs out.</summary>
    public bool Seal()
    {
        if (!Started || Done) return false;
        if (Wait is { Length: > 0 } why) { Said?.Invoke(why); return false; }
        End();
        return true;
    }

    void End()
    {
        Done = true;
        Result.Dragged = !InHatch(Cmdr.Pos); // and whatever was in hand or coat stays behind
        Result.Gone.UnionWith(Souls.Where(s => s.Found && s.State == SoulState.Gone).Select(s => s.Id));
        Result.Unseen.UnionWith(Souls.Where(s => !s.Found).Select(s => s.Id));
        Ended?.Invoke();
    }
}
