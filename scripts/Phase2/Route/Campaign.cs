using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>The campaign's side of the simulation: the crew held at stations through Mission 1 and the stand-down that ends it, what turns up
/// on the road and at a halt, shots fired from a card, and sectors where the radar comes and goes.</summary>
public sealed partial class TankSim
{
    // ---------- held at stations, then stood down ----------
    /// <summary>Nobody leaves their post: no galley, no table, no bunks. True from the first dispatch until the next course is set.</summary>
    public bool AtStations => March.Stations;
    /// <summary>The hull is halted and nobody is on duty until morning.</summary>
    public bool StandingDown => March.Resting;
    /// <summary>The test is behind us and the hull is standing in the open: nothing goes on until the next road is set.</summary>
    public bool MustPlot => AtStations && March.Done.Count > 0 && March.HasMission && !March.Underway;

    /// <summary>Battle stations until further notice. Everybody has a post on this list, so nobody is off duty.</summary>
    public void HoldStations()
    {
        March.Stations = true;
        Care.Clear();
        foreach (var c in Living)
            if (TankScene.BattlePost(c.Id) is { } post && AutoDuty.ZoneOf(post) is { } zone) c.Zone = zone;
    }

    /// <summary>The course is set and the work is done: halt, eat, sleep. With less than two watches of the day left it takes the whole of the next.</summary>
    public void StandDown()
    {
        March.Stations = false;
        if (WatchesPerDay - Watch < 2) TurnDay();
        March.RestFrom = Watch;
        foreach (var c in Living)
        {
            c.AssignedStation = c.Forced = null; c.Post = null; c.OnStation = false;
            if (CrewRoster.Crewmates().FirstOrDefault(h => h.Id == c.Id) is { } home) c.Zone = home.Zone; // back to where they normally work
        }
        Say("STAND DOWN. The hull is halted and the course is set. First hot meal aboard, then sleep.");
    }

    /// <summary>Midnight at battle stations: a mouthful from the canteens where they stand. No plates, no washing, nobody's bunk.</summary>
    public void CloseStations()
    {
        foreach (var c in Living)
        {
            c.Hunger = Mathf.Max(c.Hunger, Mathf.Min(55f, c.Hunger + 12f));
            c.Thirst = Mathf.Max(c.Thirst, Mathf.Min(55f, c.Thirst + 15f));
        }
        Say("Midnight at stations. The galley stays shut until the job is done.");
        TurnDay();
    }

    // ---------- on the road ----------
    bool Belongs(Encounter e) => March.Mission is { Peaceful: true } ? e.Missions.Contains(March.MissionId) : e.Missions.Length == 0 || e.Missions.Contains(March.MissionId);

    /// <summary>Something on the road, or nothing. At most one a watch, and every journey has at least as many as its mission asks for.</summary>
    void Meet(Terrain ground)
    {
        if (Events.Count > 0) return;
        var m = March;
        int owed = m.Mission.Least - m.Met;
        bool sure = owed > 0 && m.WatchesLeft <= owed + 1;
        if (Roll() >= ground.Risk * m.RiskFactor * (m.Calm > 0 ? 0.35f : 1f) && !sure) return;
        var met = m.Mission.First.Where(id => !m.Used.Contains(id)).Select(id => RouteData.Encounters.First(e => e.Id == id)).FirstOrDefault()
            ?? StoryData.Pick(this, RouteData.Encounters.Where(e => Belongs(e) && !m.Used.Contains(e.Id) && (e.Ground.Length == 0 || e.Ground.Contains(ground.Id)) && !(e.Kind == "enemy" && Threat.Active) && e.Fits(this)));
        if (met == null) return;
        m.Used.Add(met.Id);
        m.Met++;
        if (met.Kind == "enemy") Overnight.Add("ambush");
        Events.Enqueue(EncounterCard(met));
    }

    /// <summary>Something that comes up while the hull stands at a stopping place. One at most, each once a journey.</summary>
    GameEvent AtHalt(string place)
    {
        var fits = RouteData.HaltEvents.Where(e => Belongs(e) && !March.Used.Contains(e.Id) && (e.Places.Length == 0 || e.Places.Contains(place)) && e.Fits(this));
        if (StoryData.Pick(this, fits) is not { } stir) return null;
        March.Used.Add(stir.Id);
        return EncounterCard(stir);
    }

    public GameEvent EncounterCard(Encounter e)
    {
        var card = new GameEvent { Kind = e.Kind == "enemy" ? "ambush" : e.Kind, Title = Fill(e.Title), Body = Fill(e.Text), ShowOutcome = true };
        foreach (var o in e.Options)
        {
            string shut = o.Gun == "" ? "" : SnapReason(o.Gun), odds = o.Gun == "" ? "" : shut != "" ? shut : $"{SnapChance(o.Gun) * 100f:0}%, {SnapCost(o.Gun)}";
            card.Add(Fill(o.Label), () =>
            {
                bool good = o.Gun == "" || Snap(o.Gun);
                Effects.Apply(this, good ? o.Effects : o.MissEffects);
                return Fill(good ? o.Text : o.MissText);
            }, odds == "" ? Fill(o.Hint) : o.Hint == "" ? odds : $"{odds}. {Fill(o.Hint)}", shut == "" && Conditions.All(o.Requires, this));
        }
        return Council.Weigh(this, card, e.Voices);
    }

    /// <summary>Open a written scene as soon as the present card is closed.</summary>
    public void Raise(string id)
    {
        if (StoryData.Event(id) is not { } e) return;
        Effects.Apply(this, e.Effects);
        Events.Enqueue(StoryData.Card(this, e));
    }

    // ---------- shots fired from a card ----------
    /// <summary>Where the crew have to run to for each weapon.</summary>
    static string[] PostsOf(string gun) => gun switch { "bolters" => new[] { "mgport", "mgstar" }, "salvo" => Breeches, _ => new[] { gun } };
    bool Manned(string gun) => gun is "cannon" or "cannon2" ? GunCrewed : gun == "salvo" ? BothCrewed : PostsOf(gun).Any(Staffed);

    string SnapReason(string gun) =>
        PostsOf(gun).All(Story.Locked.Contains) ? "That station is sealed" : Shells < N(gun, "shells") ? $"Needs {N(gun, "shells"):0} shell{(N(gun, "shells") > 1f ? "s" : "")}" : Ammo < N(gun, "ammo") ? $"Needs {N(gun, "ammo"):0} ammo"
        : SilentRunning && gun is "cannon" or "cannon2" or "salvo" or "mortar" ? "No power" : "";

    string SnapCost(string gun) => string.Join(" and ", new[] { N(gun, "shells") is > 0f and var s ? $"{s:0} shell{(s > 1f ? "s" : "")}" : "", N(gun, "ammo") is > 0f and var a ? $"{a:0} ammo" : "" }.Where(x => x != "")) + (Manned(gun) ? "" : ", crew scrambling");

    /// <summary>Odds of a shot in an ambush: the weapon's own, less something if its crew have to run for it or the radar is dark.</summary>
    public float SnapChance(string gun)
    {
        float one = GunCrewed ? HitChance : N("cannon", "chance_breech");
        float chance = gun switch { "cannon" or "cannon2" => one, "salvo" => 1f - (1f - one) * (1f - one), "mines" => GunTable.Ambush("mines_chance"), _ => N(gun, "chance") };
        if (!Manned(gun)) chance -= GunTable.Ambush("scramble_penalty");
        if (!RadarOnline && gun is "cannon" or "cannon2" or "salvo" or "mortar") chance -= GunTable.Ambush("blind_penalty");
        return Mathf.Clamp(chance, 0.05f, N("salvo", "chance_cap"));
    }

    bool Snap(string gun)
    {
        float chance = SnapChance(gun), shells = N(gun, "shells"), ammo = N(gun, "ammo"), noise = N(gun, "noise");
        Shells -= shells; Ammo -= ammo;
        NoiseSpike += noise;
        if (gun == "torpedo") Hull = Mathf.Max(0f, Hull - N("torpedo", "hull_cost"));
        bool hit = Roll() < chance;
        Record(gun, chance, hit, hit ? "HIT" : "MISS", -1f, shells: shells, ammo: ammo, noise: noise);
        return hit;
    }

    // ---------- sectors where the instruments fail ----------
    /// <summary>Is the radar drowned in interference this watch? Settled by the sector and the hour, so it is the same after loading a save.</summary>
    public bool RadarJammed => March.Mission is { Blind: > 0 } m && March.Mix(March.RunSeed, "blind", Day * 4 + Watch) / 11 % 100 < m.Blind;
    bool _wasJammed;

    /// <summary>Tell the crew when the picture goes and when it comes back.</summary>
    void WatchTheGlass()
    {
        if (RadarJammed != _wasJammed) Say(RadarJammed ? "RADAR: the picture has gone to snow. Interference. Nobody is at fault and nobody can see." : "RADAR: the picture is back.");
        _wasJammed = RadarJammed;
    }
}
