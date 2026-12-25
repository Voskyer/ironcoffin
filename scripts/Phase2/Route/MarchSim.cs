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
    public bool OnRange => March.OnTarget && March.Mission is { Test: true } && !StandingDown;
    bool Steeled => Day <= March.SteelUntil;

    // ---------- orders ----------
    public void GiveMission(string id)
    {
        March.Give(id, Day);
        var m = March.Mission;
        bool left = Supply.Left(this, m.D("accept"));
        Effects.Apply(this, Supply.For(this, m.D("accept")));
        if (left) Say(RouteData.Line("supply_left"));
        else if (Supply.Factor(this) > 1f && Sv.F(m.D("accept"), "rations") > 0f) Say(RouteData.Line(Dark ? "supply_more_dark" : "supply_more").Replace("%MOUTHS%", $"{Supply.Mouths(this):0.#}"));
        FileRecord("ORDER", "mission_" + m.Id + (m.Repeat ? $"_{March.Done.Count}" : ""), Dark ? Shutdown.Line("log_source") : Lore.Authority, $"{m.Code}: {m.Title}", string.Join("\n", Dispatch(m)), "", m.S("target_text"));
    }
    /// <summary>The order as it was sent, or what the crew wrote on the back of it when nobody sends orders any more.</summary>
    public string[] Dispatch(Mission m) => Dark && DataFile.Strings(m.Data, "dispatch_dark") is { Length: > 0 } own ? own : m.Dispatch;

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
        if (!Dark && m.Underway && m.Down && m.Mission is { Pressure: > 0f } hard) Story.Pressure += hard.Pressure;
        if (!m.HasMission)
        {
            if (m.NextDay == 0 || Day < m.NextDay || m.Following == "") return "";
            GiveMission(m.Following);
            return string.Join(" ", Dispatch(m.Mission)) + (Dark ? "" : m.Escalated > 0 ? $" SECTOR RATING {m.Escalated + 1}. EXPECT MORE OF EVERYTHING." : "") + (Dark ? " Set the road at the war table or with [M]." : " SET THE ROAD AT THE WAR TABLE OR WITH [M].");
        }
        if (Dark || m.Late || Day - m.GivenDay < LateAfter) return "";
        m.Late = true;
        Compliance = Mathf.Max(0f, Compliance - 5f);
        return m.Mission.S("late");
    }

    // ---------- a watch on the road ----------
    /// <summary>Extra engine noise while the hull walks.</summary>
    float WalkNoise => !March.Walking(this) ? 0f : March.Detour > 0 ? DetourNoise : March.Leg.Terrain.Noise;
    /// <summary>Flat out, over whatever is in the way.</summary>
    const float DetourNoise = 18f, DetourHeat = 5f, DetourWear = 1f;

    void ResolveMarch()
    {
        var m = March;
        if (m.Detour > 0) { Detour(); return; }
        if (OnRange && !SilentRunning) { Sights.Wait(); return; }
        if (!m.Underway || SilentRunning || StandingDown) return;
        if (m.Delay > 0) { m.Delay--; return; }
        if (m.Leg is not { } leg) { m.Underway = false; return; }
        var ground = leg.Terrain;
        m.Vista = ""; m.Ground = ground.Id;
        Sights.Walked();
        Heat = Mathf.Clamp(Heat + ground.Heat + Sv.F(m.Mission.Upkeep, "heat"), 20f, 120f);
        Coolant = Mathf.Max(0f, Coolant - Sv.F(m.Mission.Upkeep, "coolant"));
        // what a layer takes from her every watch stops at its floor (v0.30): it brings a sound hull down to a worn one, and never finishes a failing one
        float worn = Hull > Sv.F(m.Mission.Upkeep, "floor") ? Sv.F(m.Mission.Upkeep, "hull") : 0f;
        Hull = Mathf.Max(0f, Hull - ground.Wear * m.WearFactor * Ward.Wear(this) - worn);
        foreach (var h in Living)
        {
            h.Stress += ground.Stress + m.ExtraStress + Sv.F(m.Mission.Upkeep, "stress");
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

    /// <summary>A watch away from the road, at a run. The mission waits where it was left. Silent Running holds her, as it always does.</summary>
    void Detour()
    {
        if (SilentRunning || StandingDown) return;
        Sights.Walked();
        Heat = Mathf.Clamp(Heat + DetourHeat, 20f, 120f);
        Hull = Mathf.Max(1f, Hull - DetourWear);
        if (--March.Detour > 0) { Say($"OFF THE ROAD, FLAT OUT. {March.Detour} watch{(March.Detour == 1 ? "" : "es")} to the dry lock.", false); return; }
        if (Threat.Active) Say("RADAR: our contact has turned round. It is going away from the dry lock as fast as it can.");
        Threat.Active = false;
        _hushed = Watch; // nothing else comes near this place
        string then = March.DetourThen;
        March.DetourThen = "";
        Raise(then);
    }
    int _hushed = -1;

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
            Say($"{node.Name} REACHED after {m.Km} km.{(m.Mission.Test ? " Gun crews to the breeches." : "")}");
            m.Vista = "";
            Sights.Stopped(node.Name);
            if (m.Mission.Test) Sights.Report = $"{node.Name}\n{Fill(Sv.S(m.Mission.D("arrival"), "text"))}";
            if (!m.Mission.Test) Events.Enqueue(TargetCard());
            return;
        }
        if (!halt) { Say($"PASSED {node.Name}. {m.WatchesLeft} watches to go."); return; }
        m.Since = 0;
        m.Chosen.Remove(here);
        m.Rested.Add(here);
        Say($"HALT at {node.Name}. Engines idling while the hull is looked over.");
        if (AtHalt(node.Halt) is { } stir) Events.Enqueue(stir);
        Sights.Stopped(node.Name);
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
            Body = $"{place.Text}\n\nHULL {Hull:0}%   CORE {GaugeHeat:0}   COOLANT {Coolant:0}   SHELLS {Shells:0}   AMMO {Ammo:0}   SPARES {SpareParts:0}   CUTTING FUEL {Fuel:0}\nDAYS OF FOOD {Rations / people:0.#}   DAYS OF WATER {Water / people:0.#}   MORALE {Morale:0}{next}",
        };
        var voices = new List<RoadVoice>();
        var offer = place.Services.Where(id => !done.Contains(id)).Select(id => RouteData.Services.First(x => x.Id == id)).ToList();
        bool brisk = m.Mission.Brisk; // a one-day march: one quick job, and it costs no time
        if (done.Count < (brisk ? 1 : WorkPerHalt))
            foreach (var x in offer)
            {
                if (x.Say != "" && (!x.Option.Outside || Lift.Fixed) && Conditions.All(x.When, this)) voices.Add(new RoadVoice(x.Advocate, x.Say, card.Options.Count, System.Array.Empty<string>()));
                Offer(card, x.Option, () =>
                {
                    Effects.Apply(this, Supply.For(this, x.Option.Effects));
                    if (!brisk) m.Delay++;
                    card.Then = HaltCard(node, new HashSet<string>(done) { x.Id });
                    return Fill(x.Option.Text);
                }, Supply.Hint(this, x.Option.Effects, x.Option.Hint) + (brisk ? ". There is time for one job" : ". Takes a watch"));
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
        foreach (var o in m.Options) Offer(card, o, () => Close(o.Text, o.Effects));
        return card;
    }

    string Close(string text, Dict effects)
    {
        var m = March.Mission;
        Effects.Apply(this, effects);
        FileRecord("LOG", "report_" + m.Id + (m.Repeat ? $"_{March.Done.Count}" : ""), m.Target, m.Title, Fill(text));
        March.Finish(Day);
        Overnight.Add("mission");
        if (m.Repeat && Story.Has(DescentDone)) { Account.Write(this); Say(RouteData.Line("account_kept")); }
        if (m.Then != "") Raise(m.Then);
        foreach (string id in m.After) if (StoryData.Event(id) is { } e && Conditions.All(e.Requires, this)) Raise(id);
        return Fill(text);
    }

    string Ending(string which) { var d = March.Mission.D(which); return Close(Sv.S(d, "text"), Sv.D(d, "effects")); }

    // ---------- effects that only make sense on the road ----------
    /// <summary>Something met on the road turns into a contact, to be dealt with at the gunnery station.</summary>
    internal void SpawnContact(string kind, float range, string scene = "")
    {
        if (Threat.Active) { Threat.Distance = Mathf.Min(Threat.Distance, range); return; }
        Threat.Scene = scene;
        Threat.Active = true;
        Threat.Kind = kind;
        Threat.Distance = range;
        Threat.Bearing = Mathf.Floor((float)Roll() * 360f);
        Spotted();
    }
}
