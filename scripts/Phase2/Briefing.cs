using System;
using System.Collections.Generic;
using System.Linq;
using IronCoffin.Core;
using static IronCoffin.Phase2.TankSim;

namespace IronCoffin.Phase2;

public sealed class BriefingLine
{
    public CrewMember Who;
    public string Topic, Tag, Text, Outcome = "";
    public readonly List<EventOption> Options = new();
    public bool Answered => Outcome != "";

    public BriefingLine Add(string label, string hint, Func<string> apply)
    {
        Options.Add(new EventOption { Label = label, Hint = hint, Apply = apply });
        return this;
    }
}

/// <summary>Breakfast at the galley table. Every surviving crewmate says one thing, picked from how they are doing,
/// what they believe and what happened overnight. Replies move trust and can become promises checked at lights out.</summary>
public sealed class Briefing
{
    public readonly List<BriefingLine> Lines = new();
    readonly TankSim _sim;
    readonly AegisTerminal _aegis;
    readonly Dictionary<string, string> _lastTopic = new();

    public Briefing(TankSim sim, AegisTerminal aegis) { _sim = sim; _aegis = aegis; }

    public BriefingLine Current => Lines.FirstOrDefault(l => !l.Answered);
    public int Unanswered => Lines.Count(l => !l.Answered);

    public void Build()
    {
        Lines.Clear();
        var used = new List<string>();
        foreach (var c in _sim.Living.Where(c => !c.IsCommander))
        {
            string last = _lastTopic.GetValueOrDefault(c.Id, "");
            var topic = Candidates(c)
                .Select(t => (t.topic, score: t.score - (t.topic == last ? 30f : 0f) - 40f * used.Count(u => u == t.topic)))
                .OrderByDescending(t => t.score).First().topic;
            used.Add(topic);
            _lastTopic[c.Id] = topic;
            Lines.Add(Compose(c, topic));
        }
        _sim.Overnight.Clear();
    }

    /// <summary>Everything on this person's mind, weighted by need, events and belief.</summary>
    IEnumerable<(string topic, float score)> Candidates(CrewMember c)
    {
        yield return ($"idea{_sim.Day % 2}", 35f);
        if (c.Hunger >= 45f) yield return ("hunger", c.Hunger + 10f);
        if (c.Thirst >= 45f) yield return ("thirst", c.Thirst + 15f);
        if (c.Hygiene <= 40f) yield return ("hygiene", 100f - c.Hygiene);
        if (c.Fatigue >= 60f) yield return ("fatigue", c.Fatigue + 5f);
        if (c.Health < 65f) yield return ("health", 135f - c.Health);
        if (c.Resentment >= 35f) yield return ("grudge", 50f + c.Resentment / 2f + (c.Flaw == "Paranoid" ? 10f : 0f));
        if (_sim.Overnight.Contains("impact")) yield return ("impact", 72f + (c.Belief == "Shoot first" ? 15f : 0f));
        if (_aegis.MorningComms != "" || _sim.Overnight.Contains("broadcast"))
            yield return ("comms", 60f + (c.Belief == "Every life counts" ? 15f : 0f));
        if (_sim.StewardState != "DOCILE" || _sim.Overnight.Contains("steward")) yield return ("steward", 66f);
        if (_sim.Heat >= 60f) yield return ("reactor", _sim.Heat + (c.Belief == "Machines don't lie" ? 15f : 0f));
        if (_sim.SilentRunning) yield return ("dark", 58f);
        bool cares = c.Belief is "Orders are sacred" or "Command abandoned us";
        if (_aegis.LastReply == OrderReply.Obey) yield return ("obeyed", cares ? 70f : 50f);
        if (_aegis.LastReply == OrderReply.Defy) yield return ("defied", cares ? 70f : 50f);
    }

    public string Answer(BriefingLine line, int index)
    {
        if (line == null || line.Answered || index < 0 || index >= line.Options.Count) return "";
        line.Outcome = line.Options[index].Apply();
        _sim.Say($"BREAKFAST - {line.Who.Name}: {line.Outcome}", false);
        return line.Outcome;
    }

    /// <summary>Stand up from the table. Anyone you didn't answer remembers it.</summary>
    public void Finish()
    {
        foreach (var l in Lines.Where(l => !l.Answered))
        {
            Mood(l.Who, trust: -4f, resentment: 4f);
            l.Outcome = "You left the table without answering.";
        }
    }

    void Promise(CrewMember to, string text, Func<bool> kept) => _sim.Promises.Add(new Promise { To = to, Text = text, Kept = kept });
    void PromiseStation(CrewMember to, string id, string text) => Promise(to, text, () => _sim.StaffedToday.Contains(id));
    void PromiseCare(CrewMember to, CareKind kind, string text)
    {
        _sim.SetCare(kind, to, toggle: false);
        Promise(to, text, () => kind == CareKind.Shower ? to.ShoweredToday : _sim.Care.GetValueOrDefault(kind) == to);
    }

    BriefingLine Compose(CrewMember c, string topic)
    {
        var l = new BriefingLine { Who = c, Topic = topic, Text = BriefingVoices.Get(topic, c.Id) };
        l.Tag = topic.StartsWith("idea") ? "SUGGESTION" : topic is "hunger" or "thirst" or "hygiene" or "grudge" ? "COMPLAINT"
            : topic is "obeyed" or "defied" ? "OPINION" : "CONCERN";
        var boss = _sim.Humans.First(h => h.IsCommander);
        switch (topic)
        {
            case "hunger":
            case "thirst":
                bool food = topic == "hunger";
                void Give() { if (food) c.Food = Share.Extra; else c.Water = Share.Extra; }
                string what = food ? "extra food" : "extra water";
                bool Got() => (food ? c.Food : c.Water) == Share.Extra;
                l.Add($"YOU GET {what.ToUpper()} TODAY", "Promise. Others will see the plate.", () => { Give(); Promise(c, what, Got); return $"Promised {what}."; });
                l.Add("TAKE IT FROM MINE", "Promise. You go on a reduced share.", () =>
                {
                    Give();
                    if (food) boss.Food = Share.Reduced; else boss.Water = Share.Reduced;
                    Mood(c, trust: 6f, resentment: -5f);
                    Promise(c, what, Got);
                    return $"You pushed your own {(food ? "plate" : "cup")} across the table.";
                });
                l.Add("WE'RE ALL SHORT", "+stress, +resentment", () => { Mood(c, stress: 4f, resentment: 4f); return "Nobody said anything for a while."; });
                break;
            case "hygiene":
                l.Add("SHOWER IS YOURS TODAY", "Promise. Uses the one shower slot.", () => { PromiseCare(c, CareKind.Shower, "a shower"); return "Promised the shower."; });
                l.Add("DRINKING WATER COMES FIRST", "+stress", () => { Mood(c, stress: 3f, resentment: 3f); return "They wiped their hands on the tablecloth."; });
                break;
            case "fatigue":
                l.Add("TAKE THE QUIET BUNK", "Promise. Uses the one rest slot.", () => { PromiseCare(c, CareKind.Rest, "proper rest"); return "Promised proper rest."; });
                l.Add("MORE COFFEE. BACK TO IT", "-10 fatigue, +stress", () => { c.Fatigue -= 10f; Mood(c, stress: 6f, trust: -2f); return "They drank it like medicine."; });
                break;
            case "health":
                l.Add("MEDBAY, TODAY", "Promise. Uses the one med slot.", () => { PromiseCare(c, CareKind.Med, "medbay treatment"); return "Promised treatment."; });
                l.Add("WALK IT OFF", "-trust, +resentment", () => { Mood(c, trust: -6f, resentment: 6f); return "They laughed, then winced."; });
                break;
            case "grudge":
                l.Add("YOU'RE RIGHT. I'M SORRY", "-resentment, +trust, -2 compliance", () => { Mood(c, trust: 8f, resentment: -18f); _sim.Compliance -= 2f; return "It cost you something. It helped."; });
                l.Add("HERE ARE THE NUMBERS", "-some resentment", () => { Mood(c, resentment: -8f, stress: 2f); return "They checked your sums. Twice."; });
                l.Add("DROP IT", "+2 compliance, +resentment", () => { Mood(c, trust: -6f, resentment: 8f); _sim.Compliance += 2f; return "They dropped it. For now."; });
                break;
            case "impact":
                l.Add("RADAR WILL BE MANNED", "Promise: staff RADAR today", () => { PromiseStation(c, "radar", "radar manned"); return "Promised eyes on the radar."; });
                l.Add("WE PATCH THE HULL", "Promise: staff HULL HATCH today", () => { PromiseStation(c, "hullhatch", "the hull patched"); return "Promised a repair shift."; });
                l.Add("IT'S GONE. EAT", "+stress", () => { Mood(c, stress: 4f); return "Everybody looked at the ceiling."; });
                break;
            case "comms":
                l.Add("SAY THEIR NAMES", "Crew -5 stress, -3 compliance", () => { foreach (var h in _sim.Living) Mood(h, stress: -5f); Mood(c, trust: 4f); _sim.Compliance -= 3f; return "You said the names, one by one."; });
                l.Add("THAT ISN'T THEM ANYMORE", "+2 compliance, -trust", () => { Mood(c, trust: -3f, stress: 2f); _sim.Compliance += 2f; return "Nobody quite believed you."; });
                break;
            case "steward":
                l.Add("BOTH GOLEMS STAY DOCKED", "Promise: leave both in their bays today", () =>
                {
                    Promise(c, "the golems kept in their bays", () => _sim.Stewards.All(s => s.Dormant || s.AssignedStation is "bay1" or "bay2"));
                    return "Promised the golems stay bolted in.";
                });
                l.Add("THEY KEEP US ALIVE", "+resentment", () => { Mood(c, resentment: 4f, stress: 2f); return "'Us,' they said. 'Or it?'"; });
                break;
            case "reactor":
                l.Add("SOMEONE'S ON THE CORE TODAY", "Promise: staff CONTAINMENT CORE", () => { PromiseStation(c, "reactor", "the core manned"); return "Promised hands on the core."; });
                l.Add("IT'LL HOLD", "+stress", () => { Mood(c, stress: 5f); return "The deck hummed under the table."; });
                break;
            case "dark":
                l.Add("POWER COMES BACK TODAY", "Promise: end Silent Running", () => { Promise(c, "the lights back on", () => !_sim.SilentRunning); return "Promised light and heat."; });
                l.Add("THE DARK KEEPS US ALIVE", "+stress", () => { Mood(c, stress: 3f); return "They pulled the blanket tighter."; });
                break;
            case "obeyed":
                bool loyal = c.Belief == "Orders are sacred";
                l.Add("IT KEEPS US SUPPLIED", loyal ? "+trust" : "+resentment", () => { Mood(c, trust: loyal ? 5f : -2f, resentment: loyal ? 0f : 3f); return loyal ? "A small nod." : "A long look at the terminal lift."; });
                l.Add("I HATED DOING IT", "+trust, -2 compliance", () => { Mood(c, trust: loyal ? -2f : 6f); _sim.Compliance -= 2f; return "You said it loud enough for the speaker to hear."; });
                break;
            case "defied":
                bool shocked = c.Belief == "Orders are sacred";
                l.Add("WE ANSWER TO EACH OTHER", shocked ? "-trust" : "+trust, -2 compliance", () => { Mood(c, trust: shocked ? -5f : 6f); _sim.Compliance -= 2f; return shocked ? "They stared at their plate." : "Somebody raised a mug."; });
                l.Add("IT WAS A BAD ORDER, ONCE", "Calms the table", () => { Mood(c, trust: shocked ? 3f : 0f, stress: -2f); return "That seemed to settle it."; });
                break;
            default:
                Idea(l, c, topic == "idea1");
                break;
        }
        return l;
    }

    void Idea(BriefingLine l, CrewMember c, bool second)
    {
        void Station(string id, string name) =>
            l.Add("GOOD. WE'LL DO IT", $"Promise: staff {name} today", () => { PromiseStation(c, id, $"{name.ToLower()} staffed"); return $"Agreed: {name.ToLower()} gets someone today."; });
        switch (c.Id)
        {
            case "okafor" when second:
                l.Add("READ IT OUT", "Crew -3 stress", () => { foreach (var h in _sim.Living) Mood(h, stress: -3f); Mood(c, trust: 4f); return "They read the log. It was steadying."; }); break;
            case "okafor": Station("radar", "RADAR"); break;
            case "brandt": Station(second ? "entertainment" : "scope", second ? "ENTERTAINMENT" : "GUNNER'S SCOPE"); break;
            case "reyes" when second:
                l.Add("DO IT", "+10 coolant, Reyes +15 fatigue, dirty", () => { _sim.Coolant += 10f; c.Fatigue += 15f; c.Hygiene -= 15f; Mood(c, trust: 4f); return "Back in an hour, black to the elbows. +10 coolant."; }); break;
            case "reyes": Station("coolant", "COOLANT / VENTING"); break;
            case "tanaka": Station(second ? "washroom" : "dining", second ? "WASHROOM" : "DINING TABLE"); break;
            case "volkova" when second:
                l.Add("COUNT IT", "+1 ration, others uneasy", () =>
                {
                    _sim.Rations += 1f;
                    Mood(c, trust: 5f);
                    foreach (var h in _sim.Living.Where(h => h != c)) Mood(h, resentment: 2f);
                    return "They found a tin behind the pipes. Nobody asked how they knew.";
                }); break;
            default: Station("replicator", "FOOD REPLICATOR"); break;
        }
        l.Add("NOT TODAY", "-trust", () => { Mood(c, trust: -2f); return "A shrug. They'll remember asking."; });
    }
}
