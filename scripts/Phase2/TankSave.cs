using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

// What each Phase 2 system writes into the save, and how it takes it back. See Core/SaveGame.cs for the file itself.

public sealed partial class TankSim
{
    public Dict Capture()
    {
        // re-seed as we save: the loaded game and the game that kept running roll the same dice from here
        int seed = NextSeed();
        Reseed(seed);
        var care = new Dict();
        foreach (var g in Care.All.GroupBy(k => k.kind)) care[g.Key.ToString()] = Sv.Strings(g.Select(k => k.who.Id));
        return new Dict
        {
            ["seed"] = seed, ["day"] = Day, ["watch"] = Watch, ["silent"] = SilentRunning, ["sabotaged"] = _sabotagedToday,
            ["power"] = Power, ["noise"] = Noise, ["heat"] = Heat, ["hull"] = Hull, ["compliance"] = Compliance, ["cold"] = Cold,
            ["noise_spike"] = NoiseSpike, ["quota_days"] = QuotaDays, ["suit_days"] = SuitDays, ["packed_day"] = PackedDay, ["drilled_day"] = DrilledDay, ["talks"] = Talks.Capture(),
            ["rations"] = Rations, ["water"] = Water, ["pucks"] = Pucks, ["coolant"] = Coolant, ["shells"] = Shells, ["medkits"] = Medkits,
            ["batteries"] = Batteries, ["tapes"] = Tapes, ["ammo"] = Ammo, ["rifles"] = Rifles, ["spares"] = SpareParts, ["fuel"] = Fuel,
            ["threat"] = new Dict { ["active"] = Threat.Active, ["distance"] = Threat.Distance, ["bearing"] = Threat.Bearing, ["kind"] = Threat.Kind, ["scene"] = Threat.Scene }, ["sights"] = Sights.Capture(),
            ["log"] = Sv.Strings(Log), ["report"] = Sv.Strings(DayReport), ["overnight"] = Sv.Strings(Overnight),
            ["staffed_today"] = Sv.Strings(StaffedToday), ["care"] = care, ["recent"] = Sv.Strings(Recent), ["gunlog"] = Gunlog.Capture(),
            ["story"] = Story.Capture(), ["rooms"] = Used(), ["doors"] = DoorQuests.Capture(this), ["lift"] = Lift.Capture(), ["away"] = Away.Capture(), ["march"] = March.Capture(), ["guests"] = CaptureGuests(), ["lab"] = Lab.Capture(), ["shutdown"] = Shutdown.Capture(),
            ["promises"] = new Godot.Collections.Array(Promises.Where(p => p.Rule != "").Select(p =>
                (Variant)new Dict { ["to"] = p.To.Id, ["text"] = p.Text, ["rule"] = p.Rule })),
        };
    }

    Dict Used()
    {
        var used = new Dict();
        foreach (var (key, day) in RoomUses) used[key] = day;
        return used;
    }

    public void Restore(Dict d, Func<string, CrewMember> who)
    {
        Reseed(Sv.I(d, "seed", 1337));
        Day = Sv.I(d, "day", 1); Watch = Sv.I(d, "watch"); SilentRunning = Sv.B(d, "silent"); _sabotagedToday = Sv.B(d, "sabotaged");
        Power = Sv.F(d, "power"); Noise = Sv.F(d, "noise"); Heat = Sv.F(d, "heat"); Hull = Sv.F(d, "hull");
        _compliance = Sv.F(d, "compliance"); Cold = Sv.F(d, "cold"); NoiseSpike = Sv.F(d, "noise_spike"); QuotaDays = Sv.I(d, "quota_days");
        SuitDays = Sv.I(d, "suit_days"); PackedDay = Sv.I(d, "packed_day"); DrilledDay = Sv.I(d, "drilled_day"); Talks.Restore(Sv.D(d, "talks"));
        Rations = Sv.F(d, "rations"); Water = Sv.F(d, "water"); Pucks = Sv.F(d, "pucks"); Coolant = Sv.F(d, "coolant");
        Shells = Sv.F(d, "shells"); Medkits = Sv.F(d, "medkits"); Batteries = Sv.F(d, "batteries"); Tapes = Sv.F(d, "tapes");
        Ammo = Sv.F(d, "ammo"); Rifles = Sv.F(d, "rifles"); SpareParts = Sv.F(d, "spares"); Fuel = Sv.F(d, "fuel", 1f);
        var t = Sv.D(d, "threat");
        Threat.Active = Sv.B(t, "active"); Threat.Distance = Sv.F(t, "distance"); Threat.Bearing = Sv.F(t, "bearing"); Threat.Kind = Sv.S(t, "kind"); Threat.Scene = Sv.S(t, "scene"); Sights.Restore(Sv.D(d, "sights"));
        Log.Clear(); Log.AddRange(Sv.Strings(d, "log"));
        DayReport.Clear(); DayReport.AddRange(Sv.Strings(d, "report"));
        Overnight.Clear(); Overnight.UnionWith(Sv.Strings(d, "overnight"));
        Recent.Clear(); Recent.UnionWith(Sv.Strings(d, "recent"));
        Gunlog.Restore(Sv.D(d, "gunlog"));
        StaffedToday.Clear(); StaffedToday.UnionWith(Sv.Strings(d, "staffed_today"));
        Care.Clear();
        foreach (var (kind, ids) in Sv.D(d, "care"))
            if (Enum.TryParse<CareKind>(kind.AsString(), out var k))
                foreach (var name in ids.AsGodotArray()) if (who(name.AsString()) is { } c) Care.Give(k, c);
        Story.Restore(Sv.D(d, "story"));
        March.Restore(Sv.D(d, "march"));
        DoorQuests.Restore(this, Sv.D(d, "doors"));
        Lift.Restore(Sv.D(d, "lift"));
        Hideout.Moved(this);
        RestoreGuests(Sv.D(d, "guests"));
        Lab.Restore(Sv.D(d, "lab"));
        Away.Restore(Sv.D(d, "away")); // none in a save from before v0.34: nobody is off the hull
        Shutdown.Restore(Sv.D(d, "shutdown"));
        RoomUses.Clear();
        foreach (var (key, day) in Sv.D(d, "rooms")) RoomUses[key.AsString()] = day.AsInt32();
        Promises.Clear();
        if (!d.ContainsKey("promises")) return;
        foreach (var entry in d["promises"].AsGodotArray())
        {
            var p = entry.AsGodotDictionary();
            if (who(Sv.S(p, "to")) is { } to) Promises.Add(new Promise { To = to, Text = Sv.S(p, "text"), Rule = Sv.S(p, "rule") });
        }
    }
}

public sealed partial class AegisTerminal
{
    public Dict Capture() => new()
    {
        ["pending"] = Pending?.Code ?? "", ["deferrals"] = Deferrals, ["used"] = Sv.Strings(_used.OrderBy(u => u, StringComparer.Ordinal)),
        ["comms"] = MorningComms, ["comms_line"] = _commsLine, ["deferred_today"] = _deferredToday, ["traffic"] = Sv.Strings(Traffic),
        ["obeyed"] = Obeyed, ["defied"] = Defied, ["deferred"] = Deferred, ["last_reply"] = LastReply is { } r ? (int)r : -1,
    };

    public void Restore(Dict d)
    {
        _used.Clear(); _used.UnionWith(Sv.Strings(d, "used"));
        Pending = StoryData.Order(Sv.S(d, "pending"));
        Deferrals = Sv.I(d, "deferrals");
        Traffic.Clear(); Traffic.AddRange(Sv.Strings(d, "traffic"));
        MorningComms = Sv.S(d, "comms"); _commsLine = Sv.I(d, "comms_line"); _deferredToday = Sv.B(d, "deferred_today");
        Obeyed = Sv.I(d, "obeyed"); Defied = Sv.I(d, "defied"); Deferred = Sv.I(d, "deferred");
        int reply = Sv.I(d, "last_reply", -1);
        LastReply = reply < 0 ? null : (OrderReply)reply;
    }
}

public sealed partial class DayCycle
{
    public static bool Savable(DayPhase p) => p is DayPhase.Morning or DayPhase.Briefing or DayPhase.Planning;
    /// <summary>A party is off the hull and one of the story's cards is open in front of them, and the day underneath is one that can be saved (v0.34).</summary>
    bool HeldCard => Phase == DayPhase.Event && Savable(_back) && _sim.Away.Run != null && Current is { Id: not "" };
    /// <summary>Saving is offered at the terminal, at breakfast and while planning; never in the middle of a watch.</summary>
    public bool CanSave => Savable(Phase) || HeldCard;
    /// <summary>The phase a save is written as: a card held open over a party off the hull is saved as the planning it broke into.</summary>
    public DayPhase SavedPhase => HeldCard ? _back : Phase;

    public Dict Capture()
    {
        var d = new Dict { ["phase"] = SavedPhase.ToString(), ["last_outcome"] = LastOutcome, ["road_part"] = RoadPart, ["briefing"] = Briefing.Capture() };
        if (HeldCard) d["card"] = new Dict { ["id"] = Current.Id, ["after"] = Current.After, ["title"] = Current.Title, ["body"] = Current.Body, ["then"] = Current.Then?.Id ?? "" };
        return d;
    }

    /// <summary>Put the day back where it was saved. No start-of-phase events fire: their effects are already in the save.</summary>
    public void Restore(Dict d, Func<string, CrewMember> who)
    {
        Phase = Enum.TryParse<DayPhase>(Sv.S(d, "phase"), out var p) && Savable(p) ? p : DayPhase.Planning;
        LastOutcome = Sv.S(d, "last_outcome");
        RoadPart = Math.Clamp(Sv.F(d, "road_part"), 0f, 1f); // none in a save from before v0.24
        Current = null;
        Briefing.Restore(Sv.D(d, "briefing"), who);
        // the card that lay open in front of a party off the hull is put back in front of them
        var c = Sv.D(d, "card");
        if (c.Count == 0 || _sim.Away.Run == null) return;
        GameEvent Made(string id) => StoryData.Event(id) is { } e ? StoryData.Card(_sim, e) : null;
        var card = Sv.B(c, "after")
            ? new GameEvent { Kind = "story_after", Title = Sv.S(c, "title"), Body = Sv.S(c, "body"), Id = Sv.S(c, "id"), After = true, Then = Made(Sv.S(c, "then")) }.Add("CONTINUE", () => "")
            : Made(Sv.S(c, "id"));
        if (card == null) return;
        Current = card; _back = Phase; Phase = DayPhase.Event;
    }
}

public sealed partial class Briefing
{
    public Dict Capture()
    {
        var last = new Dict();
        foreach (var (id, topic) in _lastTopic.OrderBy(k => k.Key, StringComparer.Ordinal)) last[id] = topic;
        var said = new Dict();
        foreach (var (key, n) in _said.OrderBy(k => k.Key, StringComparer.Ordinal)) said[key] = n;
        return new Dict
        {
            ["last_topic"] = last, ["said"] = said, ["thought"] = Thought,
            ["lines"] = new Godot.Collections.Array(Lines.Select(l => (Variant)new Dict { ["who"] = l.Who.Id, ["topic"] = l.Topic, ["text"] = l.Text, ["outcome"] = l.Outcome })),
        };
    }

    /// <summary>Rebuild the table from who was talking about what; answered lines stay answered.</summary>
    public void Restore(Dict d, Func<string, CrewMember> who)
    {
        _lastTopic.Clear();
        foreach (var (id, topic) in Sv.D(d, "last_topic")) _lastTopic[id.AsString()] = topic.AsString();
        _said.Clear();
        foreach (var (key, n) in Sv.D(d, "said")) _said[key.AsString()] = n.AsInt32();
        Thought = Sv.S(d, "thought");
        Lines.Clear();
        if (!d.ContainsKey("lines")) return;
        foreach (var entry in d["lines"].AsGodotArray())
        {
            var rec = entry.AsGodotDictionary();
            if (who(Sv.S(rec, "who")) is not { } c) continue;
            var line = Compose(c, Sv.S(rec, "topic"), Sv.S(rec, "text"));
            line.Outcome = Sv.S(rec, "outcome");
            Lines.Add(line);
        }
    }
}

public sealed partial class RadioSet
{
    public Dict Capture() => new()
    {
        ["freq"] = Frequency, ["noise_today"] = NoiseToday, ["heat_today"] = HeatToday, ["swept"] = Swept,
        ["log"] = new Godot.Collections.Array(Log.Select(i => (Variant)new Dict { ["id"] = i.Tx.Id, ["day"] = i.Day, ["freq"] = i.Freq })),
    };

    public void Restore(Dict d)
    {
        SetFrequency(Sv.F(d, "freq", 100f));
        NoiseToday = Sv.F(d, "noise_today"); HeatToday = Sv.F(d, "heat_today"); Swept = Sv.F(d, "swept");
        Log.Clear();
        if (!d.ContainsKey("log")) return;
        foreach (var entry in d["log"].AsGodotArray())
        {
            var rec = entry.AsGodotDictionary();
            if (_all.FirstOrDefault(t => t.Id == Sv.S(rec, "id")) is { } tx) Log.Add(new Intercept { Tx = tx, Day = Sv.I(rec, "day"), Freq = Sv.F(rec, "freq") });
        }
    }
}

public sealed partial class Periscope
{
    public Dict Capture() => new()
    {
        ["bearing"] = Bearing, ["charge"] = Charge, ["noise_today"] = NoiseToday,
        ["field"] = new Godot.Collections.Array(Field.Select(f => (Variant)new Dict { ["id"] = f.What.Id, ["bearing"] = f.Bearing })),
    };

    public void Restore(Dict d)
    {
        Bearing = Sv.F(d, "bearing"); Charge = Sv.F(d, "charge", 100f); NoiseToday = Sv.F(d, "noise_today");
        Field.Clear();
        foreach (var f in DataFile.Objects(d, "field"))
            if (All.FirstOrDefault(s => s.Id == Sv.S(f, "id")) is { } what) Field.Add(new Fix { What = what, Bearing = Sv.F(f, "bearing"), Range = RangeAt(Sv.F(f, "bearing")) });
    }
}

public sealed partial class HullHatch
{
    public Dict Capture() => new() { ["opened_day"] = OpenedDay, ["used"] = Sv.Strings(_used.OrderBy(u => u, StringComparer.Ordinal)) };
    public void Restore(Dict d) { OpenedDay = Sv.I(d, "opened_day"); _used.Clear(); _used.UnionWith(Sv.Strings(d, "used")); }
}
