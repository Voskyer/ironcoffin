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

    /// <summary>Mission 1 until the test is done: there is nobody else in the world. No voices on the radio, nobody through the hatch, no other people
    /// at the halts or in the scope. The Small Mercy is the first.</summary>
    public bool Alone => AtStations && March.Done.Count == 0;

    /// <summary>Battle stations until further notice. Everybody has a post on this list, so nobody is off duty.</summary>
    public void HoldStations()
    {
        March.Stations = true;
        Care.Clear();
        foreach (var c in Living)
            if (TankScene.BattlePost(c.Id) is { } post && AutoDuty.ZoneOf(post) is { } zone) c.Zone = zone;
    }

    /// <summary>The course is set and the work is done: halt, eat, sleep. What is left of today is theirs.</summary>
    public void StandDown()
    {
        March.Stations = false;
        if (Watch >= WatchesPerDay) TurnDay();
        March.RestFrom = Watch;
        foreach (var c in Living)
        {
            c.AssignedStation = c.Forced = null; c.Post = null; c.OnStation = false;
            if (CrewRoster.Crewmates().FirstOrDefault(h => h.Id == c.Id) is { } home) c.Zone = home.Zone; // back to where they normally work
        }
        Say("STAND DOWN. The hull is halted and the course is set. First hot meal aboard, then sleep.");
    }

    /// <summary>The first ordinary morning: the ship's own clothes come out of the stores. The words, or "" on every other day.</summary>
    public string IssueUniforms()
    {
        if (Day < 2 || AtStations || StandingDown || !Wardrobe.Issue(Humans)) return "";
        if (!Story.Flags.Add("uniforms_issued")) return ""; // somebody came back aboard later and was given theirs
        Overnight.Add("uniform");
        if (StoryData.Event("uniform_issue") is not { } e) return "";
        Effects.Apply(this, e.Effects);
        return $"{Fill(e.Title)}: {Fill(e.Text)}";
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
    bool Belongs(Encounter e) => March.Mission is { Peaceful: true } or { Own: true } ? e.Missions.Contains(March.MissionId) : e.Missions.Length == 0 || e.Missions.Contains(March.MissionId);

    /// <summary>Something on the road, or nothing. At most one a watch, and every journey has at least as many as its mission asks for.</summary>
    void Meet(Terrain ground)
    {
        if (Events.Count > 0) return;
        var m = March;
        int owed = m.Mission.Least - m.Met;
        bool sure = owed > 0 && m.WatchesLeft <= owed + 1 || !m.Down; // what takes her down does not wait for the dice
        if (Roll() >= ground.Risk * m.RiskFactor * Ward.Risk(this) * (m.Calm > 0 ? 0.35f : 1f) && !sure) return;
        var met = RouteData.Encounters.FirstOrDefault(e => !m.Down && e.Id == m.Mission.Lure) ?? m.Mission.First.Where(id => !m.Used.Contains(id)).Select(id => RouteData.Encounters.First(e => e.Id == id)).FirstOrDefault()
            ?? StoryData.Pick(this, RouteData.Encounters.Where(e => Belongs(e) && !m.Used.Contains(e.Id) && (e.Ground.Length == 0 || e.Ground.Contains(ground.Id)) && !(e.Kind == "enemy" && Threat.Active) && e.Fits(this)));
        if (met == null) return;
        m.Used.Add(met.Id);
        m.Met++;
        if (met.Vista != "") m.Vista = met.Vista;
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

    /// <summary>The card of something met on the road. In a fight it holds only what can be done WITHOUT a gun, and one way to the guns: from there
    /// it is a contact like any other, on the radar and in the scope, and the written shots wait behind the firing keys.</summary>
    public GameEvent EncounterCard(Encounter e)
    {
        bool fight = e.Foe != "";
        var card = new GameEvent { Kind = e.Kind == "enemy" ? "ambush" : e.Kind, Title = Fill(e.Title), Body = Fill(e.Text), Picture = e.Picture, ShowOutcome = !fight };
        if (fight) card.Add(RouteData.Line("fight"), () => { SpawnContact(e.Foe, e.FoeRange, e.Id); return ""; }, RouteData.Line("fight_hint"));
        var kept = e.Options.Where(o => o.Gun == "").ToList();
        foreach (var o in kept)
            Offer(card, o, () =>
            {
                string said = Fill(o.Text);
                Effects.Apply(this, o.Effects);
                if (StoryData.Next(this, o) is { } next) card.Then = StoryData.Card(this, next); // v0.30: a road event may lead straight into a written scene
                return said;
            });
        // a voice for one of the guns is a voice for the fight
        return Council.Weigh(this, card, e.Voices.Select(v => v with { Favours = e.Options[v.Favours].Gun != "" ? 0 : kept.IndexOf(e.Options[v.Favours]) + (fight ? 1 : 0) }));
    }

    /// <summary>Open a written scene as soon as the present card is closed.</summary>
    public void Raise(string id)
    {
        if (StoryData.Event(id) is not { } e) return;
        Effects.Apply(this, e.Effects);
        Events.Enqueue(StoryData.Card(this, e));
    }

    // ---------- who has to run where in an ambush ----------
    /// <summary>Where the crew have to run to for each weapon.</summary>
    static string[] PostsOf(string gun) => gun switch { "bolters" => new[] { "mgport", "mgstar" }, "salvo" => Breeches, _ => new[] { gun } };
    bool Manned(string gun) => gun is "cannon" or "cannon2" ? GunCrewed : gun == "salvo" ? BothCrewed : PostsOf(gun).Any(Staffed);

    string SnapReason(string gun) =>
        PostsOf(gun).All(Story.Locked.Contains) ? "That station is sealed" : Shells < N(gun, "shells") ? $"Needs {N(gun, "shells"):0} shell{(N(gun, "shells") > 1f ? "s" : "")}" : Ammo < N(gun, "ammo") ? $"Needs {N(gun, "ammo"):0} ammo"
        : SilentRunning && gun is "cannon" or "cannon2" or "salvo" or "mortar" ? "No power" : "";

    string SnapCost(string gun) => string.Join(" and ", new[] { N(gun, "shells") is > 0f and var s ? $"{s:0} shell{(s > 1f ? "s" : "")}" : "", N(gun, "ammo") is > 0f and var a ? $"{a:0} ammo" : "" }.Where(x => x != "")) + (Manned(gun) ? "" : ", crew scrambling");

    // ---------- sectors where the instruments fail ----------
    /// <summary>Is the radar drowned in interference this watch? Settled by the sector and the hour, so it is the same after loading a save.</summary>
    public bool RadarJammed => March.Mission is { Blind: > 0 } m && March.Down && March.Mix(March.RunSeed, "blind", Day * 4 + Watch) / 11 % 100 < m.Blind;
    bool _wasJammed;

    /// <summary>Tell the crew when the picture goes and when it comes back.</summary>
    void WatchTheGlass()
    {
        if (RadarJammed != _wasJammed) Say(RadarJammed ? "RADAR: the picture has gone to snow. Interference. Nobody is at fault and nobody can see." : "RADAR: the picture is back.");
        _wasJammed = RadarJammed;
    }
}
