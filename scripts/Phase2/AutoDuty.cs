using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>Zone work. The Commander puts people in a zone; every watch this decides what each of them does there, from what the hull
/// needs and what they are good at. Nothing urgent = rounds. A crisis pulls people off rest. An emergency order beats all of it.</summary>
public static class AutoDuty
{
    public static readonly Zone[] WorkZones = { Zone.Command, Zone.Habitat, Zone.Engineering };

    /// <summary>The posts of each zone. The hull hatch is deliberately not one of them: nobody touches it without an emergency order.</summary>
    public static readonly Dictionary<Zone, string[]> Jobs = new()
    {
        [Zone.Command] = new[] { "radar", "scope", "radio", "terminal", "wartable", "cannon", "cannon2", "magazine", "mortar", "mgport", "mgstar" },
        [Zone.Habitat] = new[] { "replicator", "medbay", Lab.Bench, Vetting.Rig },
        [Zone.Engineering] = new[] { "reactor", "coolant", "mgbelly", "torpedo", "mines", "cbrn" },
    };

    /// <summary>Core heat at which the engineers stop their rounds and man the core / open the coolant / run for it, off shift or not.</summary>
    public const float ManHeat = 45f, CoolantHeat = 65f, CrisisHeat = 80f;
    /// <summary>A post this urgent wakes people up when nobody on shift can take it.</summary>
    public const float Critical = 90f;
    /// <summary>Above this resentment people will not work for you.</summary>
    public const float RefuseAt = 85f;

    static readonly Dictionary<string, Station> Stations = TankLayout.BuildStations().ToDictionary(s => s.Id);

    static readonly Dictionary<string, string[]> Skills = new()
    {
        ["hale"] = new[] { "terminal", "wartable", "radio" }, ["okafor"] = new[] { "radar", "radio" }, ["brandt"] = new[] { "cannon", "scope", "cannon2", SimBay.Id },
        ["kessler"] = new[] { "radio", "mgport", "mgstar" }, ["reyes"] = new[] { "reactor", "coolant", "torpedo", CargoLift.Id }, ["novak"] = new[] { "coolant", "reactor", CargoLift.Id, "mgbelly" },
        ["tanaka"] = new[] { "medbay" }, ["volkova"] = new[] { "replicator", "magazine", "cannon2" }, ["pereira"] = new[] { "replicator" },
        ["ashdown"] = new[] { Vetting.Rig, "medbay" }, ["rook"] = new[] { Lab.Bench, "replicator" },
    };

    /// <summary>How well someone fits a post: 3 = their trade, down to 0.</summary>
    public static int Skill(CrewMember c, string station) =>
        Skills.TryGetValue(c.Id, out var good) && System.Array.IndexOf(good, station) is var i and >= 0 ? Mathf.Max(1, 3 - i) : 0;

    public static Zone? ZoneOf(string station) => station == SimBay.Id ? Zone.Command : station == CargoLift.Id ? Zone.Engineering : WorkZones.Cast<Zone?>().FirstOrDefault(z => Jobs[z.Value].Contains(station));

    /// <summary>How badly a post needs somebody right now, 0-100. 0 = leave it. The crew go by the gauge, which is not always the truth.</summary>
    public static float Need(TankSim s, string id)
    {
        bool fight = s.Threat.Active || s.OnRange || s.AtStations;
        float need = id switch
        {
            "radar" => s.SilentRunning ? 0f : 75f,
            "scope" => s.SilentRunning ? 0f : s.Threat.Active ? (s.Threat.Distance < 60f ? 95f : 85f) : 55f,
            "radio" => s.SilentRunning ? 0f : 45f,
            "terminal" => s.Dark ? 62f : 40f, // with A.E.G.I.S. out, whoever sits here is what keeps the log and trims the core
            "wartable" => fight ? 70f : 30f,
            "replicator" => s.SilentRunning || s.AtStations || s.Pucks < 1f ? 0f : s.Rations < s.Living.Count() * 2f ? 85f : s.Rations < s.Living.Count() * 4f ? 50f : 0f,
            "medbay" => s.AtStations ? Mathf.Max(60f, Medical(s)) : Medical(s),
            "reactor" => s.GaugeHeat >= CrisisHeat ? 100f : s.GaugeHeat >= ManHeat ? 40f + s.GaugeHeat / 2f : 0f,
            "coolant" => s.Coolant <= 0f || s.GaugeHeat < CoolantHeat ? 0f : s.GaugeHeat >= CrisisHeat ? 98f : 60f,
            // battle posts are empty until there is something to shoot at. The radar and the scope still come first.
            "cannon" => fight && !s.SilentRunning && s.Shells >= 1f ? 72f : 0f,
            "cannon2" => fight && !s.SilentRunning && s.Shells >= 2f ? 71f : 0f,
            "mortar" => s.Threat.Active && !s.SilentRunning && s.Shells >= 1f && s.Threat.Distance >= TankSim.MortarRange ? 52f : 0f,
            "mines" => s.Threat.Active && s.Threat.Distance <= TankSim.MineTo + 20f && s.Ammo >= TankSim.AmmoPerMine ? 56f : 0f,
            "mgport" or "mgstar" => InArc(s, id, 80f) ? 65f : 0f,
            "mgbelly" => s.Threat.Active && s.Threat.Distance < 35f && s.Ammo >= 1f ? 58f : 0f,
            "torpedo" => s.Threat.Active && s.Threat.Distance < TankSim.TorpedoRange && s.Shells >= 2f ? 55f : 0f,
            "magazine" => s.CanPack && s.Shells < 6f ? 42f : fight && !s.SilentRunning && s.Shells >= 1f ? 50f : 0f,
            SimBay.Id => SimBay.Need(s),
            CargoLift.Id => s.Lift.Working && s.Lift.Reached && !fight && !s.SilentRunning ? 63f : 0f,
            Lab.Bench => s.Lab.Need, Vetting.Rig => s.Vetting.RigNeed,
            "cbrn" => s.SuitDays <= 0 ? 38f : 0f,
            _ => 0f,
        };
        // a post you gave your word on is looked after
        bool works = !s.SilentRunning && id switch { "coolant" => s.Coolant > 0f, "replicator" => s.Pucks >= 1f, _ => true } || id is "reactor" or "medbay";
        if (works && !fight && DoorQuests.Wants(s, id)) need = Mathf.Max(need, 62f); // the crew have a door to open
        return works && s.Promises.Any(p => p.Rule == "station:" + id) ? Mathf.Max(need, 80f) : need;
    }

    static bool InArc(TankSim s, string bolter, float range) =>
        s.Threat.Active && s.Threat.Distance < range && s.Ammo >= 1f && !s.SilentRunning && TankSim.BolterFor(s.Threat.Bearing) == bolter;

    static float Medical(TankSim s)
    {
        float worst = s.Living.Any() ? s.Living.Min(h => h.Health) : 100f;
        return s.Medkits <= 0f || worst >= 95f ? 0f : worst < 30f ? 95f : Mathf.Clamp(120f - worst, 25f, 85f);
    }

    /// <summary>Core over the red line: everybody posted to Engineering goes, awake or not.</summary>
    public static bool ReactorCrisis(TankSim s) => s.GaugeHeat >= CrisisHeat;

    /// <summary>Decide who holds which post for this watch. Writes AssignedStation / Post / CalledOut; the scene does the walking.</summary>
    public static void Plan(TankSim s, int watch)
    {
        var taken = new HashSet<GridPos>();
        var people = s.Living.Concat(s.Stewards).ToList();
        foreach (var c in people)
        {
            c.CalledOut = false;
            if (c.Forced != null && s.Story.Locked.Contains(c.Forced)) c.Forced = null;
            if (c.Forced != null) { if (c.Post is { } p && (c.IsSteward || TankSim.WorksWatch(c.Shift, watch))) taken.Add(p); }
            else if (c.IsSteward || c.Zone != Zone.OffDuty) { c.AssignedStation = null; c.Post = null; }
        }
        foreach (var unit in s.Stewards.Where(u => u.Forced == null && !u.Deactivated))
        {
            string job = unit.Zone == Zone.OffDuty || unit.Dormant ? TankSim.BayOf(unit) : s.StewardJob(unit, watch, id => Free(id, taken) != null && !s.Story.Locked.Contains(id));
            if (job != null) Give(unit, job, taken);
        }
        foreach (var zone in WorkZones) PlanZone(s, zone, watch, taken);
    }

    /// <summary>The posts people look after, plus the drill pods. Drill is for the crew: a Steward has nothing to learn in one, so it is not on their list.</summary>
    static IEnumerable<string> Posts(Zone zone) => zone switch { Zone.Command => Jobs[zone].Append(SimBay.Id), Zone.Engineering => Jobs[zone].Append(CargoLift.Id), _ => Jobs[zone] };

    static void PlanZone(TankSim s, Zone zone, int watch, HashSet<GridPos> taken)
    {
        var mine = s.Living.Where(c => c.Zone == zone && c.Forced == null && c.Resentment < RefuseAt).ToList();
        var ready = mine.Where(c => s.OnShift(c, watch)).ToList();
        var resting = mine.Where(c => !ready.Contains(c) && !s.HasCare(c)).ToList();
        if (zone == Zone.Engineering && ReactorCrisis(s))
        {
            foreach (var c in resting) { c.CalledOut = true; ready.Add(c); }
            resting.Clear();
        }
        foreach (var (id, need) in Posts(zone).Where(id => !s.Story.Locked.Contains(id)).Select(id => (id, need: Need(s, id))).Where(j => j.need > 0f).OrderByDescending(j => j.need))
        {
            if (Free(id, taken) == null || taken.Any(p => Stations[id].Deck == p.Deck && Stations[id].Access.Contains(p.Cell))) continue; // already held
            var best = ready.OrderByDescending(c => Skill(c, id)).ThenBy(c => c.Fatigue).FirstOrDefault();
            if (best == null && need >= Critical && resting.Count > 0)
            {
                best = resting.OrderByDescending(c => Skill(c, id)).ThenBy(c => c.Fatigue).First();
                best.CalledOut = true;
                resting.Remove(best);
            }
            if (best == null) continue;
            ready.Remove(best);
            Give(best, id, taken);
            // nobody drills alone: one lays the gun, the other calls the shot
            if (id == SimBay.Id && ready.OrderByDescending(c => Skill(c, id)).ThenBy(c => c.Fatigue).FirstOrDefault() is { } second) { ready.Remove(second); Give(second, id, taken); }
        }
        // a crisis has room for more hands on the core; otherwise whoever is left walks their rounds
        if (zone == Zone.Engineering && ReactorCrisis(s))
            foreach (var c in ready.Where(_ => Free("reactor", taken) != null).ToList()) Give(c, "reactor", taken);
    }

    static Vector2I? Free(string id, HashSet<GridPos> taken)
    {
        var st = Stations[id];
        foreach (var a in st.Access) if (!taken.Contains(GridPos.Of(st.Deck, a))) return a;
        return null;
    }

    static void Give(CrewMember c, string id, HashSet<GridPos> taken)
    {
        if (Free(id, taken) is not { } cell) return;
        c.AssignedStation = id;
        c.Post = GridPos.Of(Stations[id].Deck, cell);
        taken.Add(c.Post.Value);
    }

    /// <summary>What the Commander should know about the way the zones are staffed. Shown on the Duty Board and in the log.</summary>
    public static List<string> Notes(TankSim s)
    {
        var said = new List<string>();
        bool Any(Zone z) => s.Living.Any(c => c.Zone == z && c.Resentment < RefuseAt) || s.Stewards.Any(u => !u.Inert && u.Zone == z);
        if (!Any(Zone.Engineering)) said.Add("Nobody is posted to ENGINEERING: the core will run hot.");
        if (!Any(Zone.Command)) said.Add("Nobody is posted to COMMAND: no radar, no gun.");
        if (!Any(Zone.Habitat)) said.Add("Nobody is posted to HABITAT: no cooking, no medic.");
        if (ReactorCrisis(s) && Any(Zone.Engineering)) said.Add("CORE CRITICAL: every engineer will be called out.");
        if (s.Hull < 70f && s.Living.Concat(s.Stewards).All(c => c.Forced != "hullhatch")) said.Add($"Hull {s.Hull:0}%. Only an emergency order sends anyone to patch it at the hatch.");
        if (s.Promises.Any(p => p.Rule == "station:hullhatch") && s.Living.Concat(s.Stewards).All(c => c.Forced != "hullhatch")) said.Add("You promised to have the hull patched: that takes an emergency order.");
        foreach (var c in s.Living.Where(c => c.Resentment >= RefuseAt && c.Zone != Zone.OffDuty)) said.Add($"{c.Name} refuses to work for you.");
        return said;
    }
}
