using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>What walking does: each watch the ground takes its toll, something may be waiting on it, the crew stop where they said they
/// would, and at the end of the road is the target. With no mission none of this runs and no dice are rolled.</summary>
public sealed partial class TankSim
{
    public readonly March March = new();
    /// <summary>Raised when the hull puts its foot down at a place (halt, waypoint or target).</summary>
    public event System.Action Arrived;
    /// <summary>What a stop costs in time: one watch for each piece of work, two pieces at most.</summary>
    public const int WorkPerHalt = 2;
    const int LateAfter = 6;

    /// <summary>The test target is in front of the guns.</summary>
    public bool OnRange => March.OnTarget && March.Mission is { Test: true };
    bool Steeled => Day <= March.SteelUntil;

    // ---------- orders ----------
    public void GiveMission(string id)
    {
        March.Give(id, Day);
        var m = March.Mission;
        Effects.Apply(this, m.D("accept"));
        FileRecord("ORDER", "mission_" + m.Id + (m.Repeat ? $"_{March.Done.Count}" : ""), Lore.Authority, $"{m.Code}: {m.Title}", string.Join("\n", m.Dispatch), "", m.S("target_text"));
    }

    /// <summary>Hale has spoken to all decks. Small and short: the strain drops, and bites a fifth less until tomorrow night.</summary>
    public void Steel()
    {
        if (March.Mission is not { } m || March.SteelUntil > 0) return;
        Effects.Apply(this, m.D("boost"));
        March.SteelUntil = Day + Mathf.Max(0, Sv.I(m.Data, "steel_days", 1) - 1);
        Say(m.S("boost_text"));
    }

    /// <summary>Set the hull walking on the road that has been drawn. The crew who spoke up remember whether they were heard, once a mission.</summary>
    public bool Commit()
    {
        var m = March;
        if (!m.Complete || m.OnTarget || m.Underway) return false;
        if (!m.Committed) Council.Settle(Council.Hear(this, m));
        m.Committed = m.Underway = true;
        var sum = m.Map.Sum(m.Plan);
        Say($"ROAD SET for {m.Mission.Target}: {sum.Km} km, about {m.WatchesLeft} watches, {m.Halts.Count} halt{(m.Halts.Count == 1 ? "" : "s")}.");
        return true;
    }

    /// <summary>Morning: a mission that is due arrives; one that has been left too long is complained about.</summary>
    public string MissionMorning()
    {
        var m = March;
        if (!m.HasMission)
        {
            if (m.NextDay == 0 || Day < m.NextDay || m.Following == "") return "";
            GiveMission(m.Following);
            return string.Join(" ", m.Mission.Dispatch) + " SET THE ROAD AT THE WAR TABLE OR WITH [M].";
        }
        if (m.Late || Day - m.GivenDay < LateAfter) return "";
        m.Late = true;
        Compliance = Mathf.Max(0f, Compliance - 5f);
        return m.Mission.S("late");
    }

    // ---------- a watch on the road ----------
    /// <summary>Extra engine noise while the hull walks.</summary>
    float WalkNoise => March.Walking(this) ? March.Leg.Terrain.Noise : 0f;

    void ResolveMarch()
    {
        var m = March;
        if (OnRange && !SilentRunning) { Events.Enqueue(FiringCard()); return; }
        if (!m.Underway || SilentRunning) return;
        if (m.Delay > 0) { m.Delay--; return; }
        if (m.Leg is not { } leg) { m.Underway = false; return; }
        var ground = leg.Terrain;
        Heat = Mathf.Clamp(Heat + ground.Heat, 20f, 120f);
        Hull = Mathf.Max(0f, Hull - ground.Wear);
        foreach (var h in Living)
        {
            h.Stress += ground.Stress;
            if (ground.Rad && SuitDays <= 0) h.Health -= 4f;
            ClampNeeds(h);
        }
        if (ground.Rad) Say(SuitDays > 0 ? "DEAD GROUND: suits on. The filters hold." : "DEAD GROUND: the filters are spent. Everybody took a dose.");
        m.Walked++; m.Since++;
        bool there = m.Walked >= leg.Watches, end = there && leg.To == m.Map.Target.Id;
        if (!end) Meet(ground);
        if (m.Calm > 0) m.Calm--;
        if (there) Arrive(); else Say($"UNDER WAY: {ground.Name}. {m.WatchesLeft} watches to {m.Mission.Target}.", false);
    }

    /// <summary>Something on the road, or nothing. At most one a watch, and every journey has at least one.</summary>
    void Meet(Terrain ground)
    {
        if (Events.Count > 0) return;
        var m = March;
        bool sure = m.Met == 0 && m.WatchesLeft <= 2;
        if (Roll() >= ground.Risk * (m.Calm > 0 ? 0.35f : 1f) && !sure) return;
        var fits = RouteData.Encounters.Where(e => !m.Used.Contains(e.Id) && (e.Ground.Length == 0 || e.Ground.Contains(ground.Id)) && !(e.Kind == "enemy" && Threat.Active) && e.Fits(this));
        if (StoryData.Pick(this, fits) is not { } met) return;
        m.Used.Add(met.Id);
        m.Met++;
        Events.Enqueue(EncounterCard(met));
    }

    public GameEvent EncounterCard(Encounter e)
    {
        var card = new GameEvent { Kind = e.Kind == "enemy" ? "ambush" : e.Kind, Title = Fill(e.Title), Body = Fill(e.Text), ShowOutcome = true };
        foreach (var o in e.Options) card.Add(Fill(o.Label), () => { Effects.Apply(this, o.Effects); return Fill(o.Text); }, Fill(o.Hint), Conditions.All(o.Requires, this));
        return Council.Weigh(this, card, e.Voices);
    }

    void Arrive()
    {
        var m = March;
        int here = m.Leg.To;
        bool halt = m.Halts.Contains(here);
        m.Step();
        var node = m.Map.Node(here);
        Arrived?.Invoke();
        if (here == m.Map.Target.Id)
        {
            m.OnTarget = true; m.Underway = false; m.Since = 0;
            Say($"{node.Name} REACHED after {m.Km} km.{(m.Mission.Test ? " Gun crews to the breeches. We fire next watch." : "")}");
            if (!m.Mission.Test) Events.Enqueue(TargetCard());
            return;
        }
        if (!halt) { Say($"PASSED {node.Name}. {m.WatchesLeft} watches to go."); return; }
        m.Since = 0;
        m.Chosen.Remove(here);
        m.Rested.Add(here);
        Say($"HALT at {node.Name}. Engines idling while the hull is looked over.");
        Events.Enqueue(HaltCard(node, new()));
    }

    // ---------- stopping places ----------
    /// <summary>The look-over: how the hull and the crew stand, what the next leg asks, and what could be done about it here.</summary>
    public GameEvent HaltCard(RouteNode node, HashSet<string> done)
    {
        var place = RouteData.Place(node.Halt);
        var m = March;
        int people = Mathf.Max(1, Living.Count());
        string next = m.Leg is { } leg ? $"\nNEXT LEG: {leg.Terrain.Name}, {leg.Km} km, {leg.Watches} watch{(leg.Watches == 1 ? "" : "es")}, difficulty {leg.Terrain.Difficulty} of 5, risk {leg.Terrain.RiskWord}." : "";
        var card = new GameEvent
        {
            Kind = "halt", Title = node.Name, ShowOutcome = true,
            Body = $"{place.Text}\n\nHULL {Hull:0}%   CORE {GaugeHeat:0}   COOLANT {Coolant:0}   SHELLS {Shells:0}   AMMO {Ammo:0}   SPARES {SpareParts:0}\nDAYS OF FOOD {Rations / people:0.#}   DAYS OF WATER {Water / people:0.#}   MORALE {Morale:0}{next}",
        };
        var voices = new List<RoadVoice>();
        var offer = place.Services.Where(id => !done.Contains(id)).Select(id => RouteData.Services.First(x => x.Id == id)).ToList();
        if (done.Count < WorkPerHalt)
            foreach (var x in offer)
            {
                if (x.Say != "" && Conditions.All(x.When, this)) voices.Add(new RoadVoice(x.Advocate, x.Say, card.Options.Count, System.Array.Empty<string>()));
                card.Add(x.Option.Label, () =>
                {
                    Effects.Apply(this, x.Option.Effects);
                    m.Delay++;
                    card.Then = HaltCard(node, new HashSet<string>(done) { x.Id });
                    return Fill(x.Option.Text);
                }, x.Option.Hint + ". Takes a watch", Conditions.All(x.Option.Requires, this));
            }
        card.Add("STAY HERE FOR NOW", () => { m.Underway = false; return "The hull stays where it is until you set it walking again at the map."; }, "Walk on later, or change the road");
        card.Add("PUSH ON", () => "", m.Delay > 0 ? $"The hull walks again in {m.Delay} watch{(m.Delay == 1 ? "" : "es")}" : "The hull walks at the next watch");
        return Council.Weigh(this, card, voices);
    }

    // ---------- the target ----------
    /// <summary>What waits at the end of a road that is not a gunnery range.</summary>
    public GameEvent TargetCard()
    {
        var m = March.Mission;
        var at = m.D("arrival");
        var card = new GameEvent { Kind = "target", Title = Sv.S(at, "title"), Body = Fill(Sv.S(at, "text")), ShowOutcome = true };
        foreach (var o in m.Options) card.Add(o.Label, () => Close(o.Text, o.Effects), o.Hint, Conditions.All(o.Requires, this));
        return card;
    }

    string Close(string text, Dict effects)
    {
        var m = March.Mission;
        Effects.Apply(this, effects);
        FileRecord("LOG", "report_" + m.Id + (m.Repeat ? $"_{March.Done.Count}" : ""), m.Target, m.Title, Fill(text));
        March.Finish(Day);
        return Fill(text);
    }

    string Ending(string which) { var d = March.Mission.D(which); return Close(Sv.S(d, "text"), Sv.D(d, "effects")); }

    /// <summary>A target that kneels still is easier to hit than one that hunts you.</summary>
    public float RangeChance => !GunCrewed ? 0f : Mathf.Min(N("salvo", "chance_cap"), HitChance + N("cannon", "bonus_stationary"));

    /// <summary>The firing card: every way of dealing with a target that cannot move. It comes back each watch until the matter is closed.</summary>
    public GameEvent FiringCard()
    {
        var at = March.Mission.D("arrival");
        var card = new GameEvent { Kind = "target", Title = Sv.S(at, "title"), Body = $"{Fill(Sv.S(at, "text"))}\n\nSHELLS {Shells:0}. The gun crews are waiting for the word.", ShowOutcome = true };
        string Shoot(string gun, float chance, float shells, float noise, string miss)
        {
            Shells -= shells;
            NoiseSpike += noise;
            bool hit = Roll() < chance;
            Record(gun, chance, hit, hit ? "TARGET HIT" : "MISS", -1f, shells: shells, noise: noise);
            if (hit) return Ending("success");
            card.Then = FiringCard();
            return miss;
        }
        float one = RangeChance, two = Mathf.Min(N("salvo", "chance_cap"), 1f - (1f - one) * (1f - one));
        card.Add("FIRE MAIN GUN", () => Shoot(FiringGun, one, N(FiringGun, "shells"), N(FiringGun, "noise"), March.Mission.S("miss")),
            FireReason != "" ? FireReason : $"{one * 100f:0}% to hit. {N("cannon", "shells"):0} shell. Loud.", CanFire);
        bool both = BothCrewed && FireReason == "" && Shells >= N("salvo", "shells");
        card.Add("FIRE BOTH GUNS", () => Shoot("salvo", two, N("salvo", "shells"), N("salvo", "noise"), March.Mission.S("miss_both")),
            both ? $"{two * 100f:0}% that one hits. {N("salvo", "shells"):0} shells." : !BothCrewed ? "Needs a gunner at BOTH main cannons" : FireReason != "" ? FireReason : $"Needs {N("salvo", "shells"):0} shells", both);
        if (!Story.Has("looked_" + March.MissionId) && Sv.S(at, "scope") != "")
            card.Add("LOOK THROUGH THE SCOPE FIRST", () =>
            {
                Effects.Apply(this, Sv.D(at, "effects"));
                Story.Flags.Add("looked_" + March.MissionId);
                card.Then = FiringCard();
                return Fill(Sv.S(at, "scope"));
            }, Staffed("scope") ? "Costs nothing" : "Nobody at the scope", Staffed("scope"));
        card.Add("REPORT A HIT WITHOUT FIRING", () => Ending("faked"), "Keep the shells. A.E.G.I.S. may check");
        card.Add("LEAVE IT ALONE", () => Ending("refused"), "Refuse the test. ORTHO will want a reason");
        card.Add("HOLD FIRE", () => "", "Wait a watch: more hands on the guns, a better shot");
        return card;
    }

    // ---------- effects that only make sense on the road ----------
    /// <summary>Something met on the road turns into a contact, with the usual card.</summary>
    internal void SpawnContact(string kind, float range)
    {
        if (Threat.Active) { Threat.Distance = Mathf.Min(Threat.Distance, range); return; }
        Threat.Active = true;
        Threat.Kind = kind;
        Threat.Distance = range;
        Threat.Bearing = Mathf.Floor((float)Roll() * 360f);
        Events.Enqueue(ContactEvent());
    }
}
