using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>The small language used by every "requires" list in res://data/. All entries of a list must hold.
/// flag | !flag | number tests such as day>=4 | track:system | alive:okafor | lost:okafor | belief:Orders are sacred | survivor:calder=aboard | built-in words.
/// See data/README.md.</summary>
public static class Conditions
{
    static readonly Regex Test = new(@"^([a-z_]+)(<=|>=|==|<|>)(-?\d+(?:\.\d+)?)$", RegexOptions.Compiled);
    public static readonly string[] Words = { "abandoned", "no_abandoned", "rogue", "quota", "silent", "radar_contact", "stewards_awake", "stewards_asleep", "stewards_known", "last_obeyed", "last_defied", "has_radio", "has_scope", "walking", "halted", "on_range", "at_stations", "standing_down", "radar_jammed", "alone", "lift_fixed" };
    public static readonly string[] Numbers =
        { "day", "compliance", "alignment", "hull", "heat", "rations", "water", "crew", "lost", "proof", "friction", "stage", "coolant", "shells", "morale", "deferred", "medkits", "batteries", "tapes", "pucks", "ammo", "spares", "fuel", "noise", "cold", "missions", "tour", "road_left", "halts_made", "layer", "reels" };
    /// <summary>Numbers about whoever is speaking.</summary>
    public static readonly string[] Personal = { "their_trust", "their_resentment", "their_stress", "their_strain", "their_health", "their_stage" };
    static readonly string[] Prefixes = { "track", "alive", "lost", "belief", "mission", "done", "survivor" };

    public static bool All(IEnumerable<string> requires, TankSim s, CrewMember speaker = null) => requires.All(r => Met(r, s, speaker));

    public static bool Met(string c, TankSim s, CrewMember speaker = null)
    {
        if (c.StartsWith('!')) return !Met(c[1..], s, speaker);
        var m = Test.Match(c);
        if (m.Success)
        {
            float a = speaker != null && m.Groups[1].Value.StartsWith("their_") ? About(m.Groups[1].Value, s, speaker) : Number(m.Groups[1].Value, s), b = float.Parse(m.Groups[3].Value, System.Globalization.CultureInfo.InvariantCulture);
            return m.Groups[2].Value switch { "<=" => a <= b, ">=" => a >= b, "==" => a == b, "<" => a < b, _ => a > b };
        }
        int colon = c.IndexOf(':');
        if (colon > 0)
        {
            string arg = c[(colon + 1)..];
            return c[..colon] switch
            {
                "track" => s.Story.Track.ToString().ToLowerInvariant() == arg,
                "alive" => s.Living.Any(h => h.Id == arg),
                "lost" => s.Lost.Any(h => h.Id == arg),
                "belief" => speaker?.Belief == arg,
                "mission" => s.March.MissionId == arg,
                "done" => s.March.Done.Contains(arg),
                "survivor" => Survivors.Is(s, arg),
                _ => false,
            };
        }
        return c switch
        {
            "abandoned" => s.Lost.Any(),
            "no_abandoned" => !s.Lost.Any(),
            "rogue" => s.Story.Stage == StewardStage.Lockdown,
            "quota" => s.QuotaDays > 0,
            "silent" => s.SilentRunning,
            "radar_contact" => s.Threat.Active,
            "stewards_awake" => s.Story.Stage != StewardStage.Offline,
            "stewards_asleep" => s.Story.Stage == StewardStage.Offline,
            "stewards_known" => s.StewardsKnown,
            "last_obeyed" => s.LastReply?.Invoke() == OrderReply.Obey,
            "last_defied" => s.LastReply?.Invoke() == OrderReply.Defy,
            "has_radio" => s.Story.LastTitle("RADIO") != "it",
            "has_scope" => s.Story.LastTitle("SCOPE") != "it",
            "walking" => s.March.Walking(s),
            "halted" => s.March.HasMission && !s.March.Walking(s),
            "on_range" => s.OnRange,
            "at_stations" => s.AtStations,
            "standing_down" => s.StandingDown,
            "radar_jammed" => s.RadarJammed,
            "alone" => s.Alone,
            "lift_fixed" => s.Lift.Fixed,
            "steward_link_cut" => s.StewardLinkCut,
            _ => s.Story.Has(c),
        };
    }

    static float About(string name, TankSim s, CrewMember c) => name switch
    {
        "their_trust" => c.Trust, "their_resentment" => c.Resentment, "their_stress" => c.Stress, "their_health" => c.Health, "their_stage" => c.IsSteward ? (int)s.StageOf(c) : 0f,
        "their_strain" => new[] { c.Stress, c.Fatigue, c.Hunger, c.Thirst, 100f - c.Health }.Max(), _ => 0f,
    };

    static float Number(string name, TankSim s) => name switch
    {
        "day" => s.Day, "compliance" => s.Compliance, "alignment" => s.Story.Alignment, "hull" => s.Hull, "heat" => s.Heat,
        "rations" => s.Rations, "water" => s.Water, "crew" => s.Living.Count(), "lost" => s.Lost.Count(), "proof" => s.Story.Proofs,
        "friction" => s.TopRivals() is { } r ? s.Story.FrictionOf(r.a.Id, r.b.Id) : 0f, "stage" => (int)s.Story.Stage,
        "coolant" => s.Coolant, "shells" => s.Shells, "morale" => s.Morale, "medkits" => s.Medkits, "batteries" => s.Batteries, "tapes" => s.Tapes, "pucks" => s.Pucks, "ammo" => s.Ammo, "spares" => s.SpareParts, "fuel" => s.Fuel, "noise" => s.Noise, "cold" => s.Cold, "missions" => s.March.Done.Count, "tour" => s.March.Tour, "road_left" => s.March.WatchesLeft, "halts_made" => s.March.Rested.Count, "layer" => s.March.Layer, "reels" => HackLog.Read(s),
        "deferred" => s.Story.Flags.Count(f => f.StartsWith("deferred_")), _ => 0f,
    };

    /// <summary>Null if the condition is well formed, otherwise what is wrong with it. `flags` is every flag something can set.</summary>
    public static string Problem(string c, HashSet<string> flags)
    {
        if (c.StartsWith('!')) c = c[1..];
        var m = Test.Match(c);
        if (m.Success) return Numbers.Contains(m.Groups[1].Value) || Personal.Contains(m.Groups[1].Value) ? null : $"unknown number '{m.Groups[1].Value}'";
        int colon = c.IndexOf(':');
        if (colon > 0)
        {
            string head = c[..colon], arg = c[(colon + 1)..];
            if (!Prefixes.Contains(head)) return $"unknown test '{head}:'";
            var crew = CrewRoster.Crewmates().Append(CrewRoster.Commander()).ToList();
            bool ok = head switch
            {
                "track" => arg is "system" or "defiant" or "undecided", "belief" => crew.Any(k => k.Belief == arg), "mission" or "done" => RouteData.Mission(arg) != null, "survivor" => Survivors.Known(arg), _ => crew.Any(k => k.Id == arg),
            };
            return ok ? null : $"'{arg}' is not a valid {head}";
        }
        return Words.Contains(c) || flags.Contains(c) ? null : $"flag '{c}' is never set by anything";
    }
}
