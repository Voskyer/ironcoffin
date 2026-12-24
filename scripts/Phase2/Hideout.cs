using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>What has shut itself into Yard Access, behind door 3-C, and barred the door from inside. Fixed for a run by its map seed, never rolled: the last two of the
/// crew who had this hull before, a carrion nest, or their dog. Until the door is opened it is heard, and it leaves traces; afterwards the scenes in data/aegis/events_hideout.json take over.</summary>
public static class Hideout
{
    public const string Door = "3c";
    public static readonly string[] Kinds = { "people", "nest", "hound" };
    /// <summary>Set by the tests and the screenshot tool.</summary>
    public static string Force;

    static Dict _data;
    static Dict Data => _data ??= DataFile.Files(Bulkheads.Dir, Bulkheads.Errors).First(f => f.file.EndsWith("hideout.json")).root;

    public static string Kind(TankSim s) => Force ?? Kind(s.March.RunSeed);
    public static string Kind(int seed)
    {
        int roll = March.Mix(seed, "shaft", 1) /* the old name keeps old seeds as they were */ / 7 % 100;
        foreach (string k in Kinds) if ((roll -= Sv.I(Sv.D(Data, "chances"), k)) < 0) return k;
        return Kinds[0];
    }

    /// <summary>Something can be heard in there: the crew are no longer alone in the world and the door is still shut.</summary>
    public static bool Stirring(TankSim s) => !s.AtStations && !s.StandingDown && Rooms.Due(s, Door) && !Rooms.Open(s, Door) && !Settled(s);

    static readonly string[] Endings = { "stow_met", "nest_burned", "nest_kept", "nest_shut", "hound_kept", "hound_shot", "hound_freed", "hound_shut" };
    /// <summary>Whoever it was has been met already: in saves from before v0.21 they were behind another door.</summary>
    public static bool Settled(TankSim s) => Endings.Any(s.Story.Has);

    /// <summary>A save from v0.20, when they lived in 1-C and nobody had counted the shells: put everything where it is now.</summary>
    public static void Moved(TankSim s)
    {
        int due = s.Story.Due.FindIndex(d => d.id == "1C-MASS");
        if (due >= 0) s.Story.Due[due] = ("3C-AIR", s.Story.Due[due].day);
        if (Settled(s) && !Rooms.Open(s, Door)) s.Story.Flags.Add(Rooms.Flag(Door));
        if (Rooms.Open(s, DoorQuests.Vault)) s.Story.Flags.Add("vault_found");
    }

    public static List<Dict> Sounds(TankSim s) => DataFile.Objects(Sv.D(Data, "sounds"), Kind(s));
    /// <summary>What an ear to the door gives today, or null while there is nothing but the chain.</summary>
    public static string Listen(TankSim s) => Stirring(s) && DataFile.Strings(Sv.D(Data, "listen"), Kind(s)) is { Length: > 0 } l ? l[s.Day % l.Length] : null;

    /// <summary>The scene that follows the door.</summary>
    public static GameEvent Breach(TankSim s) => Settled(s) ? null : StoryData.Card(s, StoryData.Event("hide_" + Kind(s)), "door");

    /// <summary>Every third night it comes out, and something is different in the morning. Once they are guests, they earn their keep.</summary>
    public static void Night(TankSim s)
    {
        if (s.Guests > 0 && !s.Story.Has("stow_hidden") && s.Hull < 100f)
        {
            s.Hull = Mathf.Min(100f, s.Hull + 2f);
            s.Say("Pell and Strand went round with the torch after supper. Hull +2.");
        }
        if (!Stirring(s) || s.Day % 3 != 0) return;
        var all = DataFile.Objects(Sv.D(Data, "traces"), Kind(s));
        var t = all[s.Day / 3 % all.Count];
        if (Sv.B(t, "food") && s.Rations < 3f) return; // it does not take the last tins
        if (Sv.B(t, "food")) s.Rations -= 0.5f;
        s.Say(Sv.S(t, "text"));
    }

    /// <summary>The picture of whoever is still in the room, for the cell their bed is on.</summary>
    public static IEnumerable<(Vector2I cell, string tile)> Shown(TankSim s)
    {
        if (s.Guests > 0) { yield return (new(1, 5), "props/room_pell"); yield return (new(1, 6), "props/room_strand"); }
        else if (s.Story.Has("nest_kept")) yield return (new(1, 5), "props/room_nest");
        else if (s.Story.Has("hound_kept")) yield return (new(1, 5), "props/room_hound");
    }
}

/// <summary>The noises themselves, for show: when one comes, how loud it is on the deck being looked at, and the words beside the door.
/// They never roll the simulation's dice and are never saved. None of them is a thud: thuds and footfalls belong to the hull.</summary>
public sealed class HideoutNoise
{
    public static readonly string[] Cues = { "hide_tap", "hide_scrape", "hide_chain" };
    public const float Shortest = 16f, Longest = 38f, CaptionFor = 3.2f;
    /// <summary>Decibels by deck: two floors up, one floor up, and beside the door.</summary>
    public static readonly float[] Level = { -17f, -12f, -7f };

    readonly RandomNumberGenerator _rng = new();
    float _next = 7f, _left;
    int _count;
    public string Caption { get; private set; } = "";
    public float Fade => Mathf.Clamp(_left / 0.8f, 0f, 1f);

    public void Tick(TankSim s, int deck, float dt, bool quiet, System.Action<string, float, float> play)
    {
        _left = Mathf.Max(0f, _left - dt);
        if (_left <= 0f) Caption = "";
        if (quiet || !Hideout.Stirring(s)) return;
        _next -= dt;
        if (_next > 0f) return;
        _next = _rng.RandfRange(Shortest, Longest);
        var all = Hideout.Sounds(s);
        var cue = all[_count++ % all.Count];
        play(Sv.S(cue, "sound"), Level[Rooms.Main(deck)] + (s.SilentRunning ? 4f : 0f), _rng.RandfRange(0.92f, 1.06f));
        Caption = Sv.S(cue, "caption");
        _left = CaptionFor;
    }

    /// <summary>The words by the door, on the deck the door is on.</summary>
    public void Draw(TankScene t)
    {
        if (Caption == "" || Bulkheads.All.First(b => b.Id == Hideout.Door) is not { } d || d.Deck != t.CurrentDeck) return;
        var at = Iso.ToScreen(d.Cell) + new Vector2(-34f, -72f - (CaptionFor - _left) * 3f);
        t.DrawStringOutline(UI.CrtSkin.Mono, at, Caption, HorizontalAlignment.Left, -1, 11, 5, new Color(0.03f, 0.03f, 0.03f, 0.9f * Fade));
        t.DrawString(UI.CrtSkin.Mono, at, Caption, HorizontalAlignment.Left, -1, 11, new Color(0.8f, 0.75f, 0.61f, Fade));
    }
}
