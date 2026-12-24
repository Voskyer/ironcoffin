using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>People from the layers below as they stand about in the hull: one waiting behind the bars of room 3-D, the rest on Deck 2 once they are let in.
/// Like the people off the Small Mercy they are not crew: no card, no post. Click one to sit down with them. For show, but for a word a day.</summary>
public static class Newcomers
{
    public const int Deck = 1;
    static readonly Vector2I Cage = new(2, 4);

    static IEnumerable<(string id, Vector2I at)> On(TankSim s, int deck)
    {
        if (deck == Rooms.IndexOf(CargoLift.Door) && s.Vetting.Waiting is { } who) yield return (who.Id, Cage);
        if (deck == Deck) foreach (var r in s.Vetting.Aboard) yield return (r.Id, r.Cell);
    }

    public static void Add(TankScene t, int deck, List<(float depth, Action draw)> list)
    {
        foreach (var (id, at) in On(t.Sim, deck).ToList())
            list.Add((at.X + at.Y + 0.05f, () =>
            {
                var foot = Iso.ToScreen(at).Round();
                IsoDraw.DrawEllipse(t, foot, 14f, 7f, new Color(0, 0, 0, 0.5f));
                float breath = 1f + 0.012f * Mathf.Sin(t.Anim * 1.6f + at.X * 2f);
                t.DrawSetTransform(foot + new Vector2(0, 5f), 0f, new Vector2(at.X > 9 ? -1f : 1f, breath));
                t.DrawTexture(Art.Tex("recruits/" + id), new Vector2(-32, -64));
                t.DrawSetTransform(Vector2.Zero);
            }));
    }

    public static string Under(TankScene t, Vector2 world) => On(t.Sim, t.CurrentDeck)
        .Where(p => { var d = world - Iso.ToScreen(p.at); return Mathf.Abs(d.X) < 15f && d.Y is < 6f and > -48f; }).Select(p => p.id).FirstOrDefault();

    /// <summary>What they say, a different thing every day. Whoever is still behind the bars says the same to everybody.</summary>
    public static GameEvent Card(TankSim s, string id)
    {
        var who = LabData.Person(id);
        bool waiting = s.Vetting.At(id) == Berth.Waiting;
        var talk = DataFile.Strings(who.Words, waiting ? "caged" : "talk");
        bool today = s.RoomUses.GetValueOrDefault("recruit_" + id) == s.Day;
        var card = new GameEvent { Kind = "door", Title = $"{who.Name.ToUpperInvariant()}, {who.Role.ToUpperInvariant()}", Body = s.Fill(talk[s.Day % talk.Length]) };
        return card.Add(LabData.Line(today ? "leave_them" : "sit_down"), () =>
        {
            if (today) return "";
            s.RoomUses["recruit_" + id] = s.Day;
            foreach (var c in s.Living.Where(c => c.IsCommander)) TankSim.Mood(c, stress: -1f);
            return "";
        }, today ? "" : LabData.Line("sit_hint"));
    }
}
