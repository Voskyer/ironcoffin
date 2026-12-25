using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>What the story needs from the simulation: who is lost, who is at odds, filling names into text, alignment, the dossier.</summary>
public sealed partial class TankSim
{
    public GameState Run;
    public readonly StoryState Story = new();
    /// <summary>Set by the scene: bring an abandoned crewmate in through the hatch / put someone out of it.</summary>
    public Action<CrewMember> OnRescue, OnExile;
    /// <summary>A sealed door has just been opened (its id).</summary>
    public Action<string> DoorOpened;
    /// <summary>What has been used in the opened rooms, and on which day.</summary>
    public readonly System.Collections.Generic.Dictionary<string, int> RoomUses = new();
    /// <summary>What has been agreed and done about each sealed door (DoorQuests).</summary>
    public readonly System.Collections.Generic.Dictionary<string, DoorWork> Doors = new();
    /// <summary>People aboard who are on no list and hold no post (the two from Yard Access): they eat, and that is all the stores know of them.</summary>
    public int Guests => Story.Has("stow_here") ? 2 : 0;
    /// <summary>What the guests' plates come to, with whoever came off the Small Mercy: full ones at the table, half ones when nobody has been told.</summary>
    public float GuestPlates => Guests * (Story.Has("stow_hidden") ? 0.5f : 1f) + MercyPlates + Vetting.Plates;
    /// <summary>How the last order was answered (set by the terminal), for the people who have opinions about it.</summary>
    public Func<OrderReply?> LastReply;
    /// <summary>Who the Commander has talked to today, and about what.</summary>
    public readonly TalkBook Talks = new();

    public IEnumerable<CrewMember> Lost => Run?.Abandoned ?? Enumerable.Empty<CrewMember>();
    /// <summary>The abandoned crewmate the current scene is about.</summary>
    public CrewMember LostOne => Lost.FirstOrDefault(c => c.Id == Story.LostId) ?? Lost.FirstOrDefault();
    /// <summary>Whoever A.E.G.I.S. would call expendable: the crewmate who trusts the Commander least.</summary>
    public CrewMember Expendable => Living.Where(c => !c.IsCommander).OrderBy(c => c.Trust).ThenBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault();

    public (CrewMember a, CrewMember b)? TopRivals()
    {
        (CrewMember a, CrewMember b)? top = null;
        float most = 0f;
        var crew = Living.Where(c => !c.IsCommander).ToList();
        for (int i = 0; i < crew.Count; i++)
        for (int j = i + 1; j < crew.Count; j++)
        {
            float f = Story.FrictionOf(crew[i].Id, crew[j].Id);
            if (f > most) { most = f; top = (crew[i], crew[j]); }
        }
        return top;
    }

    /// <summary>How strongly each belief welcomes (+) or hates (-) a Commander who sides with the system.</summary>
    public static float Lean(string belief) => belief switch
    {
        "Orders are sacred" => 0.6f, "Shoot first" => 0.15f, "Machines don't lie" => 0.1f, "Every life counts" => -0.35f, "Command abandoned us" => -0.6f,
        "Fair shares for all" => -0.2f, "Somebody must be in charge" => 0.3f, "Command buries its mistakes" => -0.5f, "The scale does not flatter" => -0.25f, "The mission outlives us" => 0.45f, _ => 0f,
    };

    /// <summary>Move the Trust / Alignment balance. The crew take sides as it moves.</summary>
    public void ShiftAlignment(float d)
    {
        if (d == 0f) return;
        var before = Story.Track;
        Story.Alignment = Mathf.Clamp(Story.Alignment + d, -100f, 100f);
        foreach (var c in Living) Mood(c, trust: d * Lean(c.Belief));
        if (Story.Track != before) Say($"The crew can see where you stand now: {Story.TrackLabel}.");
    }

    public void FileRecord(string kind, string id, string source, string title, string text, string claim = "", string note = "") =>
        Story.File(new Record { Kind = kind, Id = id, Day = Day, Source = Fill(source), Title = Fill(title), Text = Fill(text), Claim = Dark ? "" : Fill(claim), Note = Fill(note) });

    public void NudgeThreat(float closer)
    {
        if (!Threat.Active)
        {
            if (closer <= 0f) return;
            Threat.Active = true; Threat.Scene = "";
            Threat.Bearing = Mathf.Round((float)(Roll() * 359.0));
            var kinds = Threat.KindsAt(March);
            Threat.Kind = kinds[(int)(Roll() * kinds.Length) % kinds.Length];
            Threat.Distance = 100f;
        }
        Threat.Distance = Mathf.Max(20f, Threat.Distance - closer);
        if (Threat.Distance >= 120f) Threat.Active = false; else Sights.Moved();
    }

    public void MakePromise(CrewMember to, string rule, string text)
    {
        if (rule.StartsWith("care:") && Enum.TryParse<CareKind>(rule[5..], out var kind)) SetCare(kind, to, toggle: false);
        Promises.Add(new Promise { To = to, Text = text, Rule = rule });
    }

    // ---------- names in text ----------
    public static readonly string[] Tokens =
    {
        "day", "compliance", "alignment", "abandoned", "abandoned_last", "rescued", "survivor", "survivor2", "expendable", "speaker", "rival", "rival_a", "rival_b",
        "radar", "range", "bearing", "crew", "last_radio", "last_scope", "last_hatch", "last_order", "station", "personal", "long_day", "thief", "gauge_true", "gauge_told", "saved", "lost_line", "haul", "delay", "layer", "heat", "votes", "vote_said", "crawler", "hauler",
    };
    static readonly Regex Token = new(@"\{([a-z_0-9]+)\}", RegexOptions.Compiled);
    public static string Last(CrewMember c) => c.Name.Split(' ').Last();

    public string Fill(string text, CrewMember speaker = null, string personal = "")
    {
        if (string.IsNullOrEmpty(text) || !text.Contains('{')) return text ?? "";
        text = Inline.Read(text, this);
        var mates = Living.Where(c => !c.IsCommander && c != speaker).ToList();
        string Mate(int n) => mates.Count == 0 ? "the Commander" : Last(mates[(Day + n) % mates.Count]);
        string plain = Token.Replace(text, "");
        bool shout = plain.Any(char.IsUpper) && !plain.Any(char.IsLower); // A.E.G.I.S. prints in capitals, so the names it is given are capitals too
        string Value(Match m) => m.Groups[1].Value switch
        {
            "day" => Day.ToString(), "long_day" => (3650 + Day).ToString("N0", System.Globalization.CultureInfo.InvariantCulture), "compliance" => $"{Compliance:0}", "alignment" => $"{Story.Alignment:0}", "crew" => Living.Count().ToString(),
            "abandoned" => LostOne?.Name ?? "Somebody", "abandoned_last" => LostOne is { } l ? Last(l) : "somebody",
            "rescued" => Run?.Crew.FirstOrDefault(c => c.Id == Story.RescuedId) is { } r ? Last(r) : "somebody",
            "survivor" => Mate(0), "survivor2" => Mate(1), "expendable" => Expendable is { } x ? Last(x) : "nobody", "speaker" => speaker == null ? "" : Last(speaker),
            "thief" => Living.FirstOrDefault(c => c.Id == Story.ThiefId) is { } t ? Last(t) : "somebody",
            "rival" => speaker != null && RivalOf(speaker) is { } v ? Last(v) : "somebody",
            "rival_a" => TopRivals() is { } p ? Last(p.a) : "somebody", "rival_b" => TopRivals() is { } q ? Last(q.b) : "somebody else",
            "radar" => Threat.Active ? Threat.Kind : "NO CONTACT", "range" => $"{Threat.Distance:0}", "bearing" => $"{Threat.Bearing:000}",
            "last_radio" => Story.LastTitle("RADIO"), "last_scope" => Story.LastTitle("SCOPE"), "last_hatch" => Story.LastTitle("HATCH"), "last_order" => Story.LastTitle("ORDER"),
            "station" => Story.Locked.FirstOrDefault() is { } id ? TankLayout.NameOf(id) : "a station", "personal" => Fill(personal, speaker), "saved" => Mercy.MercyBook.SavedNames(this), "lost_line" => Mercy.MercyBook.LostLines(this), "haul" => Mercy.MercyBook.HaulLine(this), "delay" => March.Reply.ToString(), "layer" => March.Depth,
            "crawler" => IronCoffin.Away.RobotMemory.Word(this, "ferret"), "hauler" => IronCoffin.Away.RobotMemory.Word(this, "mule"),
            "heat" => $"{Heat:0}", "votes" => Ballot.Tally(this), "vote_said" => Ballot.Said(this),
            _ => m.Value,
        };
        return Token.Replace(text, m => shout ? Value(m).ToUpper() : Value(m));
    }

    /// <summary>The person this crewmate gets on with worst, if it is bad enough to talk about.</summary>
    public CrewMember RivalOf(CrewMember c) => Living.Where(o => o != c && !o.IsCommander && Story.FrictionOf(c.Id, o.Id) >= 40f)
        .OrderByDescending(o => Story.FrictionOf(c.Id, o.Id)).FirstOrDefault();

    /// <summary>Lights out: people who cannot stand each other wear each other down, then cool off a little.</summary>
    void SettleFriction()
    {
        var crew = Living.Where(c => !c.IsCommander).ToList();
        for (int i = 0; i < crew.Count; i++)
        for (int j = i + 1; j < crew.Count; j++)
        {
            float f = Story.FrictionOf(crew[i].Id, crew[j].Id);
            if (f <= 0f) continue;
            if (f >= 50f) { Mood(crew[i], stress: 4f); Mood(crew[j], stress: 4f); }
            Story.AddFriction(crew[i].Id, crew[j].Id, -2f);
        }
    }
}
