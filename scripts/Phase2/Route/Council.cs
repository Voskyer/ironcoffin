using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>What somebody at the map or at a decision card says. Side: for the proposal (+1), against it (-1), or neither (0). Favours: the option they want.</summary>
public sealed record Counsel(CrewMember Who, string Text, int Side = 0, int Favours = -1);

/// <summary>The crew weighing in before the Commander commits. Who speaks depends on trade, mood and trust: the bitter will not help, the
/// broken cannot, everybody else says what they think. No dice.</summary>
public static class Council
{
    public const int Speakers = 3;
    const float SulkAt = 60f;

    static IEnumerable<CrewMember> Mates(TankSim s) => s.Living.Where(c => !c.IsCommander);
    /// <summary>How much somebody has to say today: strain, resentment and very high trust all loosen the tongue.</summary>
    static float Heat(CrewMember c) => c.Stress * 0.5f + c.Resentment * 0.6f + Mathf.Abs(c.Trust - 50f) * 0.4f;

    /// <summary>What the crew would notice about a road, by the words used in opinions.json.</summary>
    public static HashSet<string> Traits(RouteMap map, IReadOnlyList<int> road, HashSet<int> halts)
    {
        var tags = new HashSet<string>();
        if (road.Count < 2) return tags;
        var all = map.Roads(road[0]).Select(r => map.Sum(r)).ToList();
        var sum = map.Sum(road);
        if (all.Count > 1 && sum.Watches == all.Min(r => r.Watches) && sum.Watches < all.Max(r => r.Watches)) tags.Add("short");
        if (all.Count > 1 && sum.Watches == all.Max(r => r.Watches) && sum.Watches > all.Min(r => r.Watches)) tags.Add("long");
        if (sum.Risk >= 0.72f) tags.Add("risky");
        if (sum.Risk <= Mathf.Max(0.5f, all.Min(r => r.Risk) + 0.05f) && sum.Risk < 0.72f) tags.Add("quiet");
        if (sum.Rad) tags.Add("rad");
        if (sum.Heat / sum.Watches >= 3.5f) tags.Add("hot");
        if (sum.Wear / sum.Watches >= 1.2f) tags.Add("rough");
        if (halts.Any(h => map.Node(h).Halt == "market")) tags.Add("market");
        tags.Add(halts.Count > 0 ? "stops" : "nostops");
        return tags;
    }

    /// <summary>Up to three voices on the road as it is drawn: one for it and one against it if there is anybody on either side.</summary>
    public static List<Counsel> Hear(TankSim s, March m)
    {
        var said = new List<Counsel>();
        if (!m.Complete) return said;
        var tags = Traits(m.Map, m.Plan, m.Halts);
        foreach (var c in Mates(s).OrderByDescending(Heat).ThenBy(c => c.Id, System.StringComparer.Ordinal))
        {
            var words = RouteData.Opinions.Where(o => o.Who == c.Id && tags.Contains(o.About)).ToList();
            if (words.Count == 0) continue;
            if (Closed(s, c) is { } line) { said.Add(new Counsel(c, line)); continue; }
            // trust colours it: somebody who believes in you leads with the good, somebody who does not leads with the bad
            var o = words.FirstOrDefault(w => w.For == c.Trust >= 50f) ?? words[0];
            said.Add(new Counsel(c, o.Text, o.For ? 1 : -1));
        }
        return Balance(said);
    }

    /// <summary>Not everybody at once: keep the first voice on each side, then whoever feels it most.</summary>
    static List<Counsel> Balance(List<Counsel> said)
    {
        var keep = new List<Counsel>();
        if (said.FirstOrDefault(v => v.Side > 0) is { } pro) keep.Add(pro);
        if (said.FirstOrDefault(v => v.Side < 0) is { } con) keep.Add(con);
        keep.AddRange(said.Where(v => !keep.Contains(v)).Take(Speakers - keep.Count));
        return said.Where(keep.Contains).ToList();
    }

    /// <summary>What somebody says who will not, or cannot, give an opinion. Null = ask them.</summary>
    static string Closed(TankSim s, CrewMember c)
    {
        string key = MoodSense.Of(s, c).Mood == CrewMood.Fractured ? "shaken" : c.Resentment >= SulkAt || c.Trust < 20f ? "sulk" : "";
        var pool = key == "" ? System.Array.Empty<string>() : RouteData.Pool(key);
        return pool.Length == 0 ? null : pool[Mathf.PosMod(c.Id[0] + s.Day, pool.Length)];
    }

    /// <summary>The road is set: those who wanted it are pleased, those who did not have been overruled.</summary>
    public static void Settle(IEnumerable<Counsel> said)
    {
        foreach (var v in said.Where(v => v.Side != 0)) TankSim.Mood(v.Who, v.Side > 0 ? 2f : -1f, v.Side > 0 ? 0f : 1f);
    }

    /// <summary>Put voices on a decision card, and let whoever was listened to (or was not) remember it.</summary>
    public static GameEvent Weigh(TankSim s, GameEvent card, IEnumerable<RoadVoice> voices)
    {
        foreach (var v in voices.Where(v => Conditions.All(v.Requires, s)).Select(v => (v, who: Mates(s).FirstOrDefault(c => c.Id == v.Who))).Where(x => x.who != null)
                     .OrderByDescending(x => Heat(x.who)).Take(Speakers))
            card.Voices.Add(Closed(s, v.who) is { } line ? new Counsel(v.who, line) : new Counsel(v.who, s.Fill(v.v.Text), 0, v.v.Favours));
        for (int i = 0; i < card.Options.Count; i++)
        {
            int pick = i;
            card.With(i, c => { foreach (var x in c.Voices.Where(x => x.Favours >= 0)) TankSim.Mood(x.Who, x.Favours == pick ? 1f : -1f, x.Favours == pick ? 0f : 0.5f); });
        }
        return card;
    }
}
