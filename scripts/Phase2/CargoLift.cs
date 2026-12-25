using System.Collections.Generic;
using System.Linq;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>One way of doing a repair job on the cargo lift: what it costs, and how many watches somebody has to stand at it.</summary>
public sealed record LiftWay(string Label, string Hint, string Text, int Watches, string[] Needs, Dict Effects)
{
    public static LiftWay From(Dict d) => new(Sv.S(d, "label"), Sv.S(d, "hint"), Sv.S(d, "text"), Sv.I(d, "watches", 1), DataFile.Strings(d, "needs"), Sv.D(d, "effects"));
}

/// <summary>One of the jobs, in order.</summary>
public sealed record LiftJob(string Id, string Title, string Text, string Work, string Done, List<LiftWay> Ways, List<RoadVoice> Voices);

/// <summary>The cargo lift in room 3-D off Deck 3, broken since before the crew came aboard (v0.24) and behind a locked door of its own (v0.25). It is the only way down to the ground and back up, so until it
/// runs nobody leaves the hull: every option marked "outside" in the data is shown, greyed, with the reason. Three jobs in a row, each at the lift
/// itself, each with one way that costs stores and one that always works. Words and prices: data/lore/lift.json.</summary>
public sealed class CargoLift
{
    /// <summary>The bulkhead in front of it: a sealed door like the others, talked over on the first ordinary morning.</summary>
    public const string Door = "3d";
    public const string Id = "cargolift", File = "res://data/lore/lift.json";
    static Dict _words;
    static List<LiftJob> _jobs;
    public static Dict Words => _words ??= DataFile.Read(File, Bulkheads.Errors);
    public static List<LiftJob> Jobs => _jobs ??= DataFile.Objects(Words, "jobs").Select(d => new LiftJob(Sv.S(d, "id"), Sv.S(d, "title"), Sv.S(d, "text"), Sv.S(d, "work"), Sv.S(d, "done"),
        DataFile.Objects(d, "ways").Select(LiftWay.From).ToList(), RoadVoice.List(d))).ToList();
    /// <summary>What a greyed option says instead of its hint.</summary>
    public static string Blocked => Sv.S(Words, "blocked");

    readonly TankSim _s;
    /// <summary>For the checks and the screenshots of everything else: she starts repaired.</summary>
    public static bool StartsMended;
    public CargoLift(TankSim s) { _s = s; if (StartsMended) Mend(); }

    /// <summary>Which job is next or under way (Jobs.Count = she runs), which way was chosen (-1 = none yet), and the watches put in.</summary>
    public int Stage { get; private set; }
    public int Way { get; private set; } = -1;
    public int Worked { get; private set; }
    /// <summary>How often it has gone down to the ground.</summary>
    public int Rides { get; private set; }
    /// <summary>The crew have been told about it.</summary>
    public bool Told;
    public bool Fixed => Stage >= Jobs.Count;
    /// <summary>Somebody is wanted at the lift with a spanner.</summary>
    public bool Working => !Fixed && Way >= 0;
    /// <summary>The lock is open: somebody can get to it.</summary>
    public bool Reached => Rooms.Open(_s, Door);
    /// <summary>The door was opened by something other than the crew (a check, an old save): the scene has to join the room to the deck.</summary>
    public event System.Action Unsealed;
    LiftJob Job => Jobs[Stage];

    /// <summary>The lift goes down with people on it. The scene shows it, if there is one.</summary>
    public event System.Action WentDown;
    public void Ride() { Rides++; WentDown?.Invoke(); }

    public string Status => Fixed ? "RUNNING" : Working ? $"{Job.Title}: WATCH {Worked} OF {Job.Ways[Way].Watches}" : Told ? $"BROKEN. NEXT: {Job.Title}" : "BROKEN. CLICK TO LOOK";

    // ---------- the cards ----------
    /// <summary>What the Commander finds on walking up to it.</summary>
    public GameEvent Card()
    {
        Told = true;
        if (Fixed) return Page("running").Add("LEAVE IT", () => "");
        if (Working)
            return new GameEvent { Kind = "door", Title = Job.Title, Body = $"{_s.Fill(Job.Work)}\n\nWATCHES WORKED: {Worked} OF {Job.Ways[Way].Watches}. Whoever is posted to ENGINEERING & HULL sees to it by themselves." }.Add("LEAVE THEM TO IT", () => "");
        var job = Job;
        var card = new GameEvent { Kind = "door", Title = $"CARGO LIFT: {job.Title}", Body = _s.Fill(job.Text) + $"\n\nJOB {Stage + 1} OF {Jobs.Count}   SPARES {_s.SpareParts:0}   CUTTING FUEL {_s.Fuel:0}   HULL {_s.Hull:0}%", ShowOutcome = true };
        for (int i = 0; i < job.Ways.Count; i++)
        {
            int n = i;
            var way = job.Ways[i];
            card.Add(way.Label, () => { Way = n; Worked = 0; Effects.Apply(_s, way.Effects); return _s.Fill(way.Text); },
                $"{way.Hint}. {way.Watches} watch{(way.Watches == 1 ? "" : "es")} at the lift", Conditions.All(way.Needs, _s));
        }
        card.Add("NOT NOW", () => "", "Click the lift in room 3-D to come back to it. Nobody can go outside until it runs");
        return Council.Weigh(_s, card, job.Voices);
    }

    static GameEvent Page(string key) => new() { Kind = "door", Title = Sv.S(Sv.D(Words, key), "title"), Body = Sv.S(Sv.D(Words, key), "text") };

    /// <summary>The crew bring the repair up by themselves once, if the door is open and nobody has. While it is locked they talk about the door instead (DoorQuests.Morning).</summary>
    public GameEvent Morning() => Told || Fixed || !Reached || _s.AtStations || _s.StandingDown ? null : Card();

    /// <summary>A line for the morning terminal while it is out of order. Louder once somebody out there is waiting for it.</summary>
    public string Notice => Fixed ? "" : Sv.S(Words, _s.Story.Due.Any(d => d.day <= _s.Day && StoryData.Event(d.id)?.Waits.Contains("lift_fixed") == true) ? "waiting" : "notice");

    // ---------- the work ----------
    /// <summary>One watch goes by with somebody at it, or nobody.</summary>
    public void Watch()
    {
        if (!Working || _s.SilentRunning || !_s.Staffed(Id)) return;
        if (++Worked < Job.Ways[Way].Watches) { _s.Say($"CARGO LIFT: {Status}."); return; }
        _s.Say($"CARGO LIFT: {Job.Title}: DONE.");
        string done = _s.Fill(Job.Done);
        Stage++; Way = -1; Worked = 0;
        if (!Fixed) { _s.Events.Enqueue(new GameEvent { Kind = "door", Title = "CARGO LIFT", Body = done, Then = Card() }.Add("WHAT IS NEXT?", () => "")); return; }
        Effects.Apply(_s, Sv.D(Words, "reward"));
        _s.Story.Flags.Add("lift_running");
        _s.FileRecord("LOG", "cargo_lift", "DECK 3, CARGO LIFT", Sv.S(Sv.D(Words, "running"), "title"), done);
        _s.Events.Enqueue(Page("fixed").Add("ALL RIGHT", () => ""));
    }

    /// <summary>For the checks, the screenshots and saves from before the lift: it runs, and the way to it is open.</summary>
    public void Mend() { Stage = Jobs.Count; Way = -1; Told = true; _s.Story.Flags.Add("lift_running"); Unlock(); }

    void Unlock() { _s.Story.Flags.Add(Rooms.Flag(Door)); Unsealed?.Invoke(); }

    public Dict Capture() => new() { ["stage"] = Stage, ["way"] = Way, ["worked"] = Worked, ["rides"] = Rides, ["told"] = Told };

    /// <summary>A save from before v0.24 has no lift in it: it is broken there too, unless that crew have already been inside the Small Mercy.
    /// In one from v0.24 it stood in the open: whoever has worked on it has the door open.</summary>
    public void Restore(Dict d)
    {
        Stage = Sv.I(d, "stage"); Way = Sv.I(d, "way", -1); Worked = Sv.I(d, "worked"); Rides = Sv.I(d, "rides"); Told = Sv.B(d, "told");
        if (d.Count == 0 && (_s.Story.Has("mercy_answered") || _s.Story.Has("mercy_down"))) Mend();
        if (Stage > 0 || Way >= 0) Unlock();
    }
}

public sealed partial class TankSim
{
    CargoLift _lift;
    public CargoLift Lift => _lift ??= new CargoLift(this);

    /// <summary>Put a written option on a card. One marked "outside" sends people down to the ground: it is greyed until the cargo lift runs, and
    /// takes the lift down and up again when it is chosen.</summary>
    internal GameEvent Offer(GameEvent card, StoryOption o, System.Func<string> apply, string hint = null)
    {
        bool barred = o.Outside && !Lift.Fixed;
        bool mute = Dark && Silence.Speaks(Fill(o.Label)); // nobody can ask or tell a terminal that is out
        return card.Add(Fill(o.Label), () => { if (o.Outside) Lift.Ride(); string said = apply(); return o.Away != "" ? said + Away.Ask(o.Away) : said; }, mute ? Shutdown.Line("nobody_to_ask") : barred ? CargoLift.Blocked : hint ?? Fill(o.Hint), !mute && !barred && Conditions.All(o.Requires, this));
    }
}
