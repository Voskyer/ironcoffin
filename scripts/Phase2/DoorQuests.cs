using System.Collections.Generic;
using System.Linq;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>One way through a sealed door: the job that comes first (a post held for some watches) and the stores it burns.</summary>
public sealed record DoorWay(string Id, string Label, string Hint, string Plan, string Post, int Watches, string Job, string Done, string Open, string Cost,
    string[] Needs, string Lack, string[] Requires, string Unmet, Dict Effects)
{
    public static DoorWay From(Dict d) => new(Sv.S(d, "id"), Sv.S(d, "label"), Sv.S(d, "hint"), Sv.S(d, "plan"), Sv.S(d, "post"), Sv.I(d, "watches", 1), Sv.S(d, "job"), Sv.S(d, "done"),
        Sv.S(d, "open"), Sv.S(d, "cost"), DataFile.Strings(d, "needs"), Sv.S(d, "lack"), DataFile.Strings(d, "requires"), Sv.S(d, "unmet"), Sv.D(d, "effects"));
}

/// <summary>What the crew say about one sealed door before it may be opened.</summary>
public sealed record DoorDebate(string Id, string Title, string Text, List<RoadVoice> Voices, List<DoorWay> Ways, string Shut, string ShutText, string RightWho, string RightText);

/// <summary>Where a door stands: which way was agreed ("" = none yet), how many watches of the job are done, and the day it was last talked over.</summary>
public sealed class DoorWork
{
    public string Way = "";
    public int Done, Asked;
}

public enum DoorStage { Sealed, Undiscussed, Working, Short, Ready, Open }

/// <summary>Before a sealed door can be breached the crew talk it over (why was it shut?), agree on a way, do the job and find the stores.
/// Never a free click, and never a dead end: every door has two ways with different prices. Words and prices: data/lore/debates.json.</summary>
public static class DoorQuests
{
    /// <summary>The ammunition nobody was told about.</summary>
    public const string Vault = "1c";
    static List<DoorDebate> _all;
    public static List<DoorDebate> All => _all ??= DataFile.List(Bulkheads.Dir, "debates", Bulkheads.Errors).Select(e => e.entry).Select(d => new DoorDebate(Sv.S(d, "id"), Sv.S(d, "title"), Sv.S(d, "text"),
        RoadVoice.List(d), DataFile.Objects(d, "ways").Select(DoorWay.From).ToList(), Sv.S(d, "shut"), Sv.S(d, "shut_text"), Sv.S(Sv.D(d, "answer"), "who"), Sv.S(Sv.D(d, "answer"), "text"))).ToList();

    public static DoorDebate Of(string door) => All.First(d => d.Id == door);
    static DoorWork Work(TankSim s, string door) => s.Doors.GetValueOrDefault(door);
    public static DoorWay Way(TankSim s, string door) => Work(s, door) is { Way.Length: > 0 } w ? Of(door).Ways.FirstOrDefault(x => x.Id == w.Way) : null;
    /// <summary>Watches the job takes. Strand welded these doors shut herself, so with them it goes faster.</summary>
    public static int Watches(TankSim s, DoorWay way) => System.Math.Max(1, way.Watches - (s.Guests > 0 ? 1 : 0));

    public static DoorStage Stage(TankSim s, string door)
    {
        if (Rooms.Open(s, door)) return DoorStage.Open;
        if (!Rooms.Due(s, door)) return DoorStage.Sealed;
        if (Way(s, door) is not { } way) return DoorStage.Undiscussed;
        if (Work(s, door).Done < Watches(s, way)) return DoorStage.Working;
        return Conditions.All(way.Needs, s) && Conditions.All(way.Requires, s) ? DoorStage.Ready : DoorStage.Short;
    }

    /// <summary>A few words for the callout over the door.</summary>
    public static string Status(TankSim s, string door) => Stage(s, door) switch
    {
        DoorStage.Undiscussed => "ASK THE CREW ABOUT IT",
        DoorStage.Working => $"WORK {Work(s, door).Done} OF {Watches(s, Way(s, door))}",
        DoorStage.Short => "WORK DONE, SOMETHING MISSING",
        DoorStage.Ready => "READY TO OPEN",
        _ => "CLICK TO INSPECT",
    };

    // ---------- the door's own card ----------
    /// <summary>The middle of a sealed door's card: ask, or how the work stands, or open it.</summary>
    public static void AddTo(GameEvent card, TankSim s, string door)
    {
        var stage = Stage(s, door);
        if (stage == DoorStage.Sealed) { card.Add("OPEN IT", () => "", Rooms.NotYet(door), false); return; }
        if (stage == DoorStage.Undiscussed) { card.Add("ASK THE CREW WHY IT WAS SHUT", () => "", "Nobody opens it until everybody has had their say").With(card.Options.Count - 1, c => c.Then = Debate(s, door)); return; }
        var way = Way(s, door);
        var post = TankLayout.NameOf(way.Post);
        string hint = stage switch
        {
            DoorStage.Working => $"First: {way.Job}. {post}, {Work(s, door).Done} of {Watches(s, way)} watch{(Watches(s, way) == 1 ? "" : "es")} done",
            DoorStage.Short => Conditions.All(way.Needs, s) ? way.Unmet : way.Lack,
            _ => way.Cost,
        };
        card.Body += "\n\n" + (stage == DoorStage.Working ? way.Plan : way.Done);
        card.Add(way.Open, () => Breach(card, s, door, way), hint, stage == DoorStage.Ready);
        bool again = Work(s, door).Asked != s.Day;
        card.Add("TALK IT OVER AGAIN", () => "", again ? "Choose the other way" : "You have already had this argument today", again).With(card.Options.Count - 1, c => c.Then = Debate(s, door));
    }

    static string Breach(GameEvent card, TankSim s, string door, DoorWay way)
    {
        Effects.Apply(s, way.Effects);
        s.Story.Flags.Add(Rooms.Flag(door));
        s.DoorOpened?.Invoke(door);
        card.ShowOutcome = true;
        card.Then = door == CargoLift.Door ? s.Lift.Card() : door == Hideout.Door ? Hideout.Breach(s) : door == Vault ? StoryData.Card(s, StoryData.Event("vault_open"), "door") : null;
        string said = s.Fill(Rooms.Reveal(door));
        var talk = Of(door);
        if (s.Living.FirstOrDefault(c => c.Id == talk.RightWho) is not { } right) return said;
        TankSim.Mood(right, trust: 3f, stress: 2f);
        return said + "\n\n" + s.Fill(talk.RightText);
    }

    // ---------- the debate ----------
    public static GameEvent Debate(TankSim s, string door)
    {
        var talk = Of(door);
        var card = new GameEvent { Kind = "door", Title = talk.Title, Body = s.Fill(talk.Text), ShowOutcome = true };
        foreach (var way in talk.Ways) card.Add(way.Label, () => Agree(s, door, way), way.Hint);
        card.Add(talk.Shut, () => { Asked(s, door); return s.Fill(talk.ShutText); }, "You can ask again at the door whenever you like");
        return Council.Weigh(s, card, talk.Voices);
    }

    static DoorWork Asked(TankSim s, string door)
    {
        if (!s.Doors.TryGetValue(door, out var w)) s.Doors[door] = w = new DoorWork();
        w.Asked = s.Day;
        return w;
    }

    static string Agree(TankSim s, string door, DoorWay way)
    {
        var w = Asked(s, door);
        if (w.Way != way.Id) { w.Way = way.Id; w.Done = 0; }
        var heard = Of(door).Voices.Where(v => s.Living.Any(c => c.Id == v.Who)).Select(v => $"{TankSim.Last(s.Living.First(c => c.Id == v.Who))}: {v.Text}");
        var d = Bulkheads.All.First(b => b.Id == door);
        s.FileRecord("LOG", "debate_" + door, $"DECK {d.Deck + 1}, {d.Name}", "Why was it shut? What the crew think", string.Join("\n", heard), d.Claim, way.Plan);
        return s.Fill(way.Plan) + $"\n\nNEXT: {way.Job}. {TankLayout.NameOf(way.Post)}, {Watches(s, way)} watch{(Watches(s, way) == 1 ? "" : "es")}. Somebody in that zone will see to it.";
    }

    /// <summary>The door the crew bring up by themselves after breakfast: one a morning, each door once, the cargo lock first because nobody can go outside until it is open, then Yard Access because something in it makes noises.</summary>
    public static GameEvent Morning(TankSim s)
    {
        if (s.AtStations || s.StandingDown) return null;
        var next = TankLayout.Doors.Select(d => d.id).Where(id => Stage(s, id) == DoorStage.Undiscussed && !s.Doors.ContainsKey(id)).OrderBy(id => id != CargoLift.Door).ThenBy(id => id != Hideout.Door).ThenBy(Rooms.Missions).FirstOrDefault();
        if (next == null) return null;
        Asked(s, next);
        return Debate(s, next);
    }

    // ---------- the work ----------
    static IEnumerable<string> Under(TankSim s) => s.Doors.Keys.Where(d => Stage(s, d) == DoorStage.Working).OrderBy(d => d, System.StringComparer.Ordinal);
    /// <summary>Is there a door job waiting at this post?</summary>
    public static bool Wants(TankSim s, string post) => s.Doors.Count > 0 && Under(s).Any(d => Way(s, d).Post == post);

    /// <summary>One watch goes by: every post that is held moves one door along.</summary>
    public static void Watch(TankSim s)
    {
        foreach (var group in Under(s).GroupBy(d => Way(s, d).Post).ToList())
        {
            if (!s.Staffed(group.Key)) continue;
            string door = group.First();
            var way = Way(s, door);
            Work(s, door).Done++;
            if (Stage(s, door) == DoorStage.Working) continue;
            s.Say($"{Rooms.Label(door)}: {way.Done}");
            // the way outside is not left waiting until the Commander happens to pass
            if (door == CargoLift.Door && Stage(s, door) == DoorStage.Ready) 
            {
                var card = Bulkheads.Card(s, Bulkheads.All.First(b => b.Id == door));
                card.Options.RemoveAt(0); // they have had their ear to it all watch
                s.Events.Enqueue(card);
            }
        }
    }

    public static Dict Capture(TankSim s)
    {
        var all = new Dict();
        foreach (var (door, w) in s.Doors.OrderBy(d => d.Key, System.StringComparer.Ordinal)) all[door] = new Dict { ["way"] = w.Way, ["done"] = w.Done, ["asked"] = w.Asked };
        return all;
    }

    public static void Restore(TankSim s, Dict d)
    {
        s.Doors.Clear();
        foreach (var (door, v) in d) { var w = v.AsGodotDictionary(); s.Doors[door.AsString()] = new DoorWork { Way = Sv.S(w, "way"), Done = Sv.I(w, "done"), Asked = Sv.I(w, "asked") }; }
    }
}
