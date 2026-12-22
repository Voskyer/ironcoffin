using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>What people do on their stools: somebody talks with their hands, whoever they are talking to turns and listens, now and then laughs;
/// the rest eat and drink. At breakfast whoever is saying their line has the floor. Only for show: worked out from the clock and the
/// seats each frame, so there is nothing to save and none of the simulation's dice are touched.</summary>
public static class TableLife
{
    /// <summary>Seconds one person holds the floor, and how far away (in tiles) somebody still counts as company.</summary>
    public const float Turn = 3.4f, Earshot = 3.2f;

    public static CrewAction Act(TankScene t, CrewMember c, Facing facing)
    {
        // sit down and pick up the mug first
        if (!c.Anim.Seated || c.Anim.Action == CrewAction.EatDrink && c.Anim.Clock < 1f) return CrewAction.EatDrink;
        var seats = t.StationById("dining").Access;
        var table = t.Crew.Where(o => o.IsHuman && !o.IsDead && !o.IsMoving && o.Deck == CrewPoses.Habitat && seats.Contains(o.Cell)).ToList();
        int turn = (int)(t.Anim / Turn);
        foreach (var (speaker, to) in Talks(t, table, turn))
        {
            if (c == speaker) return Aside(c, to, facing) ? CrewAction.TalkAside : CrewAction.Talk;
            if (c != to) continue;
            bool funny = Hash(turn, speaker.Id) % 4 == 0 && t.Anim / Turn - turn > 0.6f && c.Stress < 60f;
            return funny ? CrewAction.Laugh : Aside(c, speaker, facing) ? CrewAction.ListenAside : CrewAction.Listen;
        }
        // on the food, or on the coffee; everybody changes over in their own time
        int bite = (int)(t.Anim / 7f + Hash(0, c.Id) % 7 / 7f);
        return Hash(bite, c.Id) % 3 == 0 ? CrewAction.EatDrink : CrewAction.Eat;
    }

    /// <summary>Who is talking to whom: one pair, two when the table is full enough. Never a person with nobody near them.</summary>
    static IEnumerable<(CrewMember speaker, CrewMember to)> Talks(TankScene t, List<CrewMember> table, int turn)
    {
        if (table.Count < 2) yield break;
        var up = t.Cycle.Phase == DayPhase.Briefing && t.Voice is { On: true } v ? v.Who : null;
        var first = up != null && table.Contains(up) ? up : table[Hash(turn, "a") % table.Count];
        // a line at breakfast is meant for the Commander, wherever they sit
        var to = first == up && table.FirstOrDefault(o => o.IsCommander && o != up) is { } boss ? boss : Company(table, first, turn, null, null);
        if (to != null) yield return (first, to);
        if (up != null || table.Count < 5) yield break;
        var others = table.Where(o => o != first && o != to).ToList();
        var second = others[Hash(turn, "b") % others.Count];
        if (Company(others, second, turn, first, to) is { } also) yield return (second, also);
    }

    static CrewMember Company(List<CrewMember> table, CrewMember who, int turn, CrewMember busy, CrewMember busyToo)
    {
        var near = table.Where(o => o != who && o != busy && o != busyToo && ((Vector2)o.Cell).DistanceTo(who.Cell) <= Earshot).ToList();
        return near.Count == 0 ? null : near[Hash(turn, who.Id) % near.Count];
    }

    /// <summary>The other person sits on the side they are not already looking towards.</summary>
    static bool Aside(CrewMember c, CrewMember other, Facing facing) => Iso.ToScreen(other.Cell).X < Iso.ToScreen(c.Cell).X != facing.IsLeft();

    static int Hash(int n, string salt)
    {
        uint h = 2166136261;
        foreach (char ch in salt) h = (h ^ ch) * 16777619;
        h = (h ^ (uint)n) * 16777619;
        return (int)((h ^ h >> 13) * 2654435761 >> 8 & 0xFFFFFF);
    }
}
