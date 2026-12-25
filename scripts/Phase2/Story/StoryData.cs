using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>Fields shared by everything that can come up in a run: an id, when it may appear, and how likely it is.</summary>
public abstract class StoryEntry
{
    public string Id = "", File = "", Title = "", Text = "", Claim = "", Note = "";
    public int DayFrom = 1, DayTo = 9999;
    public float Weight = 1f;
    /// <summary>Written for the empty first day (TankSim.Alone): it only turns up then, and nothing else on the radio or in the scope does.</summary>
    public bool Alone;
    public string[] Requires = System.Array.Empty<string>();
    /// <summary>A scheduled order or event stays on the list, however late, until these hold (unlike `requires`, which drops it).</summary>
    public string[] Waits = System.Array.Empty<string>();
    public Dict Effects = new();

    /// <summary>What it can be answered with, for those that are cards.</summary>
    protected virtual IEnumerable<StoryOption> Ways => null;
    /// <summary>Written for a hull with a terminal in it, and the terminal is out.</summary>
    public bool Muted(TankSim s) => Silence.Mutes(s, this, Ways);
    public bool Fits(TankSim s) => !Muted(s) && s.Day >= DayFrom && s.Day <= DayTo && Conditions.All(Requires, s);

    protected T Read<T>(string file, Dict d) where T : StoryEntry
    {
        File = file; Id = Sv.S(d, "id"); Title = Sv.S(d, "title"); Text = Sv.S(d, "text"); Claim = Sv.S(d, "claim"); Note = Sv.S(d, "note");
        DayFrom = Sv.I(d, "day_from", 1); DayTo = Sv.I(d, "day_to", 9999); Weight = Sv.F(d, "weight", 1f); Alone = Sv.B(d, "alone");
        Requires = DataFile.Strings(d, "requires"); Waits = DataFile.Strings(d, "waits"); Effects = Sv.D(d, "effects");
        return (T)this;
    }
}

public sealed class StoryOption
{
    public string Label = "", Hint = "", Text = "", Next = "";
    /// <summary>Encounters only: the weapon this option fires. A miss has words and effects of its own.</summary>
    public string Gun = "", MissText = "";
    /// <summary>Somebody has to leave the hull for it: greyed until the cargo lift runs.</summary>
    public bool Outside;
    /// <summary>A party goes down to this place (data/away/) when the option is picked: played out room by room when there is a screen, settled on paper when there is not.</summary>
    public string Away = "";
    public string[] Requires = System.Array.Empty<string>();
    public Dict Effects = new(), MissEffects = new();
    public static StoryOption From(Dict d) => new()
    {
        Label = Sv.S(d, "label"), Hint = Sv.S(d, "hint"), Text = Sv.S(d, "text"), Next = Sv.S(d, "next"), Gun = Sv.S(d, "gun"), MissText = Sv.S(d, "miss"), MissEffects = Sv.D(d, "miss_effects"), Outside = Sv.B(d, "outside"), Away = Sv.S(d, "away"),
        Requires = DataFile.Strings(d, "requires"), Effects = Sv.D(d, "effects"),
    };
}

/// <summary>An A.E.G.I.S. order. Obey / Defy / Defer each carry a line of text and effects.</summary>
public sealed class Directive : StoryEntry
{
    public string Category = "";
    /// <summary>Sent on this exact day (or the first free one after it). 0 = drawn from the pool.</summary>
    public int FixedDay;
    /// <summary>Only ever sent as a consequence of something else.</summary>
    public bool FollowUp;
    /// <summary>May be sent more than once (the hatch inquiry follows every opening).</summary>
    public bool Repeat;
    public StoryOption Obey, Defy, Defer;
    public string Code => Id;
    public string Body => Text;
    public string FlagName => Id.ToLowerInvariant().Replace('-', '_');

    public static Directive From(string file, Dict d)
    {
        var o = new Directive
        {
            Category = Sv.S(d, "category"), FixedDay = Sv.I(d, "fixed_day"), FollowUp = Sv.B(d, "follow_up"), Repeat = Sv.B(d, "repeat"),
            Obey = StoryOption.From(Sv.D(d, "obey")), Defy = StoryOption.From(Sv.D(d, "defy")), Defer = StoryOption.From(Sv.D(d, "defer")),
        };
        return o.Read<Directive>(file, d);
    }
}

/// <summary>Something that happens. When: "morning" prints on the terminal and applies its effects; "watch" interrupts a watch as a
/// decision; "broadcast" is an abandoned crewmate breaking in. Ambient events are drawn at random, the rest only when scheduled.</summary>
public sealed class StoryEvent : StoryEntry
{
    public string When = "morning";
    public bool Ambient, Repeat;
    public List<StoryOption> Options = new();
    /// <summary>What the crew say about it before the Commander decides.</summary>
    public List<RoadVoice> Voices = new();
    /// <summary>A painting for the card / one of the eight drawers of the terminal (UI/ShutdownView.cs).</summary>
    public string Picture = "";
    public int Drawer;

    protected override IEnumerable<StoryOption> Ways => Options.Count > 0 ? Options : null;
    public static StoryEvent From(string file, Dict d) => new StoryEvent
    {
        When = Sv.S(d, "when", "morning"), Ambient = Sv.B(d, "ambient"), Repeat = Sv.B(d, "repeat"),
        Options = DataFile.Objects(d, "options").Select(StoryOption.From).ToList(), Voices = RoadVoice.List(d), Picture = Sv.S(d, "picture"), Drawer = Sv.I(d, "drawer"),
    }.Read<StoryEvent>(file, d);
}

/// <summary>What the Stewards do in the morning at a given stage.</summary>
public sealed class StewardAct : StoryEntry
{
    public StewardStage Stage;
    public static StewardAct From(string file, Dict d) => new StewardAct
    {
        Stage = System.Enum.TryParse<StewardStage>(Sv.S(d, "stage"), true, out var s) ? s : StewardStage.Offline,
    }.Read<StewardAct>(file, d);
}

/// <summary>An end-state the run has reached. It never stops the game; it decides how the story is told when the game stops.</summary>
public sealed class Ending : StoryEntry
{
    public string Epilogue = "";
    /// <summary>One of the ways the descent ends (v0.29): reached only through the effect `finale`, and it wins as the epilogue.</summary>
    public bool Final;
    public static Ending From(string file, Dict d) => new Ending { Epilogue = Sv.S(d, "epilogue"), Final = Sv.B(d, "final") }.Read<Ending>(file, d);
}

/// <summary>Everything written for A.E.G.I.S., loaded once from res://data/aegis/ and res://data/story/.</summary>
public static class StoryData
{
    public const string AegisDir = "res://data/aegis/", StoryDir = "res://data/story/";
    public static readonly List<string> Errors = new();
    static List<Directive> _orders;
    static List<StoryEvent> _events;
    static List<StewardAct> _acts;
    static List<Ending> _endings;

    static List<T> Load<T>(string dir, string key, System.Func<string, Dict, T> make) => DataFile.List(dir, key, Errors).Select(e => make(e.file, e.entry)).ToList();
    public static List<Directive> Orders => _orders ??= Load(AegisDir, "orders", Directive.From);
    public static List<StoryEvent> Events => _events ??= Load(AegisDir, "events", StoryEvent.From);
    public static List<StewardAct> StewardActs => _acts ??= Load(AegisDir, "steward_acts", Phase2.StewardAct.From);
    public static List<Ending> Endings => _endings ??= Load(StoryDir, "endings", Ending.From);

    public static Directive Order(string id) => Orders.FirstOrDefault(o => o.Id == id);
    public static StoryEvent Event(string id) => Events.FirstOrDefault(e => e.Id == id);

    /// <summary>The scene an answer leads straight into, if there is one and it still holds (v0.35): nobody turns out a pocket who is not aboard.</summary>
    public static StoryEvent Next(TankSim s, StoryOption o) => Event(o.Next) is { } next && Conditions.All(next.Requires, s) ? next : null;

    /// <summary>Weighted draw with the run's own dice.</summary>
    public static T Pick<T>(TankSim s, IEnumerable<T> from) where T : StoryEntry
    {
        var list = from.ToList();
        if (list.Count == 0) return null;
        float roll = (float)s.Roll() * list.Sum(e => e.Weight);
        foreach (var e in list) { roll -= e.Weight; if (roll < 0f) return e; }
        return list[^1];
    }

    public static StewardAct StewardAct(TankSim s, StewardStage stage) => Pick(s, StewardActs.Where(a => a.Stage == stage && a.Fits(s)));

    /// <summary>Turn a written event into the decision card the scene shows.</summary>
    public static GameEvent Card(TankSim s, StoryEvent e, string kind = "story", string personal = "")
    {
        var card = new GameEvent { Id = e.Id, Kind = e.Drawer > 0 ? "shutdown" : kind, Drawer = e.Drawer, Picture = e.Picture, Title = s.Fill(e.Title), Body = s.Fill(e.Text, null, personal), ShowOutcome = true };
        foreach (var o in e.Options)
            s.Offer(card, o, () =>
            {
                string said = s.Fill(o.Text);
                Phase2.Effects.Apply(s, o.Effects);
                if (Next(s, o) is { } next) card.Then = Card(s, next, kind);
                return said;
            });
        // at the ballot everybody has a voice, and it is their own vote
        int shut = e.Options.FindIndex(o => Sv.S(o.Effects, "shutdown") == "start");
        if (shut >= 0) card.Voices.AddRange(Ballot.Loudest(s, shut, e.Options.Count - 1));
        return e.Voices.Count > 0 ? Council.Weigh(s, card, e.Voices) : card;
    }
}
