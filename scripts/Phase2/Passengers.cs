using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Mercy;

namespace IronCoffin.Phase2;

/// <summary>People off the Small Mercy who live on Deck 2 for as long as they are aboard. They are not crew: no card and no post. But they are on
/// the roll call, they eat what the Commander gives them, their spirits rise and fall with it, the crew can see that, and they work at night
/// (MercyBook.Night) for as long as they have the heart to. The Commander can sit down with each of them once a day.</summary>
public sealed partial class TankSim
{
    /// <summary>Set by the scene: go through the hatch of the Small Mercy. Without a scene everybody who is still alive is brought out, and both books.</summary>
    public Action OnBoard;
    public IEnumerable<string> Passengers => Story.Has("mercy_aboard") ? MercyBook.Saved(this) : Enumerable.Empty<string>();
    /// <summary>What was carried out of her with them, for the card that follows (item ids).</summary>
    public readonly List<string> Haul = new();

    // ---------- plates ----------
    /// <summary>What each of them is given: one setting for all of them, on the crew care sheet.</summary>
    public Share GuestFood = Share.Normal, GuestWater = Share.Normal;
    /// <summary>Full plates: one each, and half a one for the goat.</summary>
    float Mouths => Passengers.Sum(id => id == "goat" ? 0.5f : 1f);
    public float MercyPlates => Mouths * GuestFood.Amount();
    public float MercyCups => Mouths * GuestWater.Amount();

    // ---------- spirits ----------
    /// <summary>Under this they do not get up; from this on the whole deck feels it.</summary>
    public const float TooLow = 25f, High = 70f, FirstNight = 50f;
    readonly Dictionary<string, float> _spirits = new();
    public float SpiritOf(string id) => _spirits.GetValueOrDefault(id, FirstNight);
    public void Cheer(string id, float by) => _spirits[id] = Mathf.Clamp(SpiritOf(id) + by, 0f, 100f);
    public string SpiritWord(string id) => SpiritOf(id) switch { < TooLow => "GIVEN UP", < 45f => "LOW", < High => "BEARING UP", _ => "AT HOME" };

    /// <summary>Lights out: what was on the plate and in the cup, after any cut.</summary>
    void FeedGuests(float cutF, float cutW)
    {
        var here = Passengers.ToList();
        if (here.Count == 0) return;
        float share = (GuestFood.Amount() * cutF + GuestWater.Amount() * cutW) / 2f;
        float by = share >= 1.2f ? 8f : share >= 0.95f ? 3f : share >= 0.45f ? -7f : -18f;
        foreach (string id in here) Cheer(id, by + (Story.Has("mercy_kept") ? 2f : 0f));
        float mean = here.Average(SpiritOf);
        if (mean >= High) foreach (var c in Living) Mood(c, stress: -1f);
        else if (mean < TooLow)
        {
            foreach (var c in Living) Mood(c, trust: c.Belief == "Every life counts" ? -3f : -1f, stress: 3f);
            Say("The people off the Small Mercy did not get up today. Everybody stepped round them.");
        }
    }

    public Godot.Collections.Dictionary CaptureGuests()
    {
        var spirits = new Godot.Collections.Dictionary();
        foreach (var (id, v) in _spirits) spirits[id] = v;
        return new() { ["food"] = (int)GuestFood, ["water"] = (int)GuestWater, ["spirits"] = spirits };
    }

    /// <summary>Saves from before v0.22 have none of this: a plate each, and the spirits of a first night.</summary>
    public void RestoreGuests(Godot.Collections.Dictionary d)
    {
        GuestFood = (Share)Sv.I(d, "food", (int)Share.Normal); GuestWater = (Share)Sv.I(d, "water", (int)Share.Normal);
        _spirits.Clear();
        foreach (var (id, v) in Sv.D(d, "spirits")) _spirits[id.AsString()] = v.AsSingle();
    }

    public void BoardMercy()
    {
        if (OnBoard != null) { OnBoard(); return; }
        var roll = MercyRoll.For(this);
        var all = new MercyResult { Log = true, Ledger = true, With = MercyBook.Party(this) };
        all.Alive.IntersectWith(roll.Alive);
        all.Saved.UnionWith(roll.Alive);
        all.Gone.UnionWith(MercyBook.Ids.Except(roll.Alive));
        MercyBook.Settle(this, all);
    }
}

public static class Passengers
{
    public const int Deck = 1;
    /// <summary>Out of everybody's way, on floor that no station needs.</summary>
    public static readonly Dictionary<string, Vector2I> Cells = new()
    {
        ["marrow"] = new(3, 12), ["hask"] = new(16, 7), ["wick"] = new(16, 12), ["renn"] = new(3, 3), ["goat"] = new(14, 12),
    };

    public static void Add(TankScene t, int deck, List<(float depth, Action draw)> list)
    {
        if (deck != Deck) return;
        foreach (string id in t.Sim.Passengers)
        {
            var at = Cells[id];
            list.Add((at.X + at.Y + 0.05f, () => Draw(t, id, at, at.X > 9, t.Anim)));
        }
    }

    /// <summary>One of them standing about, breathing.</summary>
    public static void Draw(CanvasItem ci, string id, Vector2 at, bool left, float t, float hop = 0f, Color? tint = null)
    {
        var foot = Iso.ToScreen(at).Round();
        IsoDraw.DrawEllipse(ci, foot, id == "goat" ? 17f : 14f, 7f, new Color(0, 0, 0, 0.5f));
        float breath = 1f + 0.012f * Mathf.Sin(t * 1.7f + at.X);
        ci.DrawSetTransform(foot + new Vector2(0, 5f - hop), 0f, new Vector2(left ? -1f : 1f, breath));
        ci.DrawTexture(Art.Tex("mercy/" + id), new Vector2(-32, -64), tint ?? Colors.White);
        ci.DrawSetTransform(Vector2.Zero);
    }

    public static string Under(TankScene t, Vector2 world) => t.CurrentDeck != Deck ? null
        : t.Sim.Passengers.FirstOrDefault(id => { var p = world - Iso.ToScreen(Cells[id]); return Mathf.Abs(p.X) < 15f && p.Y is < 6f and > -48f; });

    /// <summary>Sit down with one of them. It does the Commander good, once a day for each.</summary>
    public static GameEvent Card(TankSim s, string id)
    {
        var who = MercyBook.Person(id);
        var talk = DataFile.Strings(who, "talk").Concat(s.Story.Has("mercy_ledger") ? DataFile.Strings(who, "ledger") : System.Array.Empty<string>()).ToArray();
        bool today = s.RoomUses.GetValueOrDefault("mercy_" + id) == s.Day;
        return new GameEvent { Kind = "door", Title = Sv.S(who, "name"), Body = s.Fill(talk[s.Day % talk.Length]) + $"\n\nSPIRITS: {s.SpiritWord(id)}" }
            .Add(id == "goat" ? "SCRATCH ITS EARS" : "SIT WITH THEM A WHILE", () =>
            {
                s.RoomUses["mercy_" + id] = s.Day;
                s.Cheer(id, 10f);
                foreach (var c in s.Living.Where(c => c.IsCommander)) { c.Stress = Mathf.Max(0f, c.Stress - 3f); }
                return "";
            }, today ? "You already did, today" : "-3 stress for you, and it does them good", !today)
            .Add("LEAVE THEM BE", () => "");
    }
}
