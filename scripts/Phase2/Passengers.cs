using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Mercy;

namespace IronCoffin.Phase2;

/// <summary>People off the Small Mercy who live on Deck 2 for as long as they are aboard. They are not crew: no card, no post, no mood.
/// They eat, they work at night (MercyBook.Night), and the Commander can sit down with them once a day.</summary>
public sealed partial class TankSim
{
    /// <summary>Set by the scene: go through the hatch of the Small Mercy. Without a scene everybody is brought out.</summary>
    public Action OnBoard;
    public IEnumerable<string> Passengers => Story.Has("mercy_aboard") ? MercyBook.Saved(this) : Enumerable.Empty<string>();
    /// <summary>A plate each, and half a one for the goat.</summary>
    public float MercyPlates => Passengers.Sum(id => id == "goat" ? 0.5f : 1f);

    public void BoardMercy()
    {
        if (OnBoard != null) { OnBoard(); return; }
        var all = new MercyResult { Log = true, With = MercyBook.Party(this) };
        all.Saved.UnionWith(MercyBook.Ids);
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
        var talk = DataFile.Strings(who, "talk");
        bool today = s.RoomUses.GetValueOrDefault("mercy_" + id) == s.Day;
        return new GameEvent { Kind = "door", Title = Sv.S(who, "name"), Body = s.Fill(talk[s.Day % talk.Length]) }
            .Add(id == "goat" ? "SCRATCH ITS EARS" : "SIT WITH THEM A WHILE", () =>
            {
                s.RoomUses["mercy_" + id] = s.Day;
                foreach (var c in s.Living.Where(c => c.IsCommander)) { c.Stress = Mathf.Max(0f, c.Stress - 3f); }
                return "";
            }, today ? "You already did, today" : "-3 stress for you", !today)
            .Add("LEAVE THEM BE", () => "");
    }
}
