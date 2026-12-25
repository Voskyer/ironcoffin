using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>The other half of the data language: every "effects" object in res://data/ is applied here. See data/README.md for the keys.</summary>
public static class Effects
{
    public static readonly string[] Numbers =
    {
        "compliance", "alignment", "steward_pressure", "rations", "water", "pucks", "coolant", "shells", "medkits", "batteries", "tapes", "spares", "fuel", "ammo",
        "noise", "heat", "hull", "cold", "quota_days", "friction_top", "march_delay", "march_calm", "guests", "taint", "spoil",
    };
    public static readonly string[] Scopes = { "speaker", "commander", "crew", "others", "worst", "random", "expendable", "rivals", "deck3" };
    public static readonly string[] Person = { "trust", "resentment", "stress", "health", "fatigue", "hunger", "thirst", "hygiene", "food", "water_share" };
    public static readonly string[] Other =
        { "who", "belief", "flags", "clear", "schedule", "cancel", "friction", "silent", "stewards", "rescue", "exile", "ghost", "threat", "promise", "promise_text", "record", "unlock", "contact", "mission", "overnight", "ping", "detour", "board", "finale", "specimen", "recruit", "shutdown" };
    public static readonly string[] StewardOrders = { "discover", "activate", "sleep", "cut" };

    public static void Apply(TankSim s, Dict e, CrewMember speaker = null)
    {
        if (e == null || e.Count == 0) return;
        float N(string k) => Sv.F(e, k);
        static float Store(float have, float d) => Mathf.Max(0f, have + d);

        // decide who is meant before anything changes who that would be
        var scoped = Scopes.Where(k => e.ContainsKey(k)).Select(k => (people: Who(s, k, speaker), change: Sv.D(e, k))).ToList();

        s.Compliance = Mathf.Clamp(s.Compliance + N("compliance"), 0f, 100f);
        s.ShiftAlignment(N("alignment"));
        s.Story.Pressure = Mathf.Max(0f, s.Story.Pressure + N("steward_pressure"));
        if (e.ContainsKey("spoil")) // the dry store is lost but for this many days of food; whoever has less than that loses nothing
        {
            float day = s.Living.Count() + s.MercyPlates, plates = Mathf.Min(s.Rations, day * N("spoil")), pucks = Mathf.Min(s.Pucks, Mathf.Ceil(day * N("spoil") / 4f));
            if (s.Rations - plates + s.Pucks - pucks >= 1f) s.Say($"DAMP IN THE DRY STORE: {s.Rations - plates:0} rations and {s.Pucks - pucks:0} pucks have gone over the side.");
            (s.Rations, s.Pucks) = (plates, pucks);
        }
        s.Rations = Store(s.Rations, N("rations")); s.Water = Store(s.Water, N("water")); s.Pucks = Store(s.Pucks, N("pucks"));
        s.Coolant = Store(s.Coolant, N("coolant")); s.Shells = Store(s.Shells, N("shells")); s.Medkits = Store(s.Medkits, N("medkits"));
        s.Batteries = Store(s.Batteries, N("batteries")); s.Tapes = Store(s.Tapes, N("tapes")); s.SpareParts = Store(s.SpareParts, N("spares")); s.Ammo = Store(s.Ammo, N("ammo")); s.Fuel = Store(s.Fuel, N("fuel"));
        s.March.Delay += Sv.I(e, "march_delay"); s.March.Calm = Mathf.Max(s.March.Calm, Sv.I(e, "march_calm"));
        if (e.ContainsKey("detour")) { var d = Sv.D(e, "detour"); s.March.Detour = Mathf.Max(1, Sv.I(d, "watches", 1)); s.March.DetourThen = Sv.S(d, "then"); }
        s.NoiseSpike = Store(s.NoiseSpike, N("noise"));
        s.Heat = Mathf.Clamp(s.Heat + N("heat"), 20f, 120f); s.Hull = Mathf.Clamp(s.Hull + N("hull"), 0f, 100f); s.Cold = Mathf.Clamp(s.Cold + N("cold"), 0f, 100f);
        foreach (string id in s.Passengers.ToList()) s.Cheer(id, N("guests"));
        if (e.ContainsKey("quota_days")) s.QuotaDays = Sv.I(e, "quota_days");

        foreach (var (people, change) in scoped) foreach (var c in people) Change(c, change);
        foreach (var (id, change) in Sv.D(e, "who")) foreach (var c in s.Living.Where(h => h.Id == id.AsString()).ToList()) Change(c, change.AsGodotDictionary());
        foreach (var (creed, change) in Sv.D(e, "belief")) foreach (var c in s.Living.Where(h => h.Belief == creed.AsString()).ToList()) Change(c, change.AsGodotDictionary());

        s.Story.Flags.UnionWith(Sv.Strings(e, "flags"));
        s.Story.Flags.ExceptWith(Sv.Strings(e, "clear").ToList());
        foreach (var d in DataFile.Objects(e, "schedule")) s.Story.Schedule(Sv.S(d, "id"), s.Day + Mathf.Max(1, Sv.I(d, "days", 1)));
        foreach (var id in Sv.Strings(e, "cancel").ToList()) s.Story.Due.RemoveAll(d => d.id == id);
        foreach (var (pair, v) in Sv.D(e, "friction"))
        {
            var two = pair.AsString().Split('|');
            string First(string x) => x == "speaker" ? speaker?.Id ?? "" : x;
            if (s.Living.Any(h => h.Id == First(two[0])) && s.Living.Any(h => h.Id == First(two[1]))) s.Story.AddFriction(First(two[0]), First(two[1]), v.AsSingle());
        }
        if (e.ContainsKey("friction_top") && s.TopRivals() is { } r) s.Story.AddFriction(r.a.Id, r.b.Id, N("friction_top"));
        if (e.ContainsKey("silent")) s.SetSilentRunning(Sv.B(e, "silent"));
        if (Sv.B(e, "ghost")) { s.Story.GhostDay = s.Day; s.Story.GhostBearing = Mathf.Round((float)(s.Roll() * 359.0)); }
        if (e.ContainsKey("threat")) s.NudgeThreat(N("threat"));
        if (e.ContainsKey("contact")) { var c = Sv.D(e, "contact"); s.SpawnContact(Sv.S(c, "kind"), Sv.F(c, "range", 60f)); }
        if (Sv.B(e, "ping")) s.PingNow();
        s.Overnight.UnionWith(Sv.Strings(e, "overnight"));
        if (Sv.S(e, "mission") is { Length: > 0 } go) s.GiveMission(go == "next" ? s.March.Following : go);
        switch (Sv.S(e, "stewards"))
        {
            case "discover": s.DiscoverStewards(); break;
            case "activate": s.ActivateStewards(); break;
            case "sleep": s.SleepStewards(); break;
            case "cut": s.CutStewardLink(); break;
        }
        if (Sv.B(e, "unlock")) s.Story.Locked.Clear();
        if (Sv.B(e, "rescue") && s.LostOne is { } saved) s.OnRescue?.Invoke(saved);
        if (Sv.B(e, "exile") && s.Expendable is { } gone) s.OnExile?.Invoke(gone);
        if (Sv.B(e, "board")) s.BoardMercy();
        if (Sv.S(e, "specimen") is { Length: > 0 } sample) s.Lab.Store(sample);
        if (e.ContainsKey("taint")) s.Galley.Taste(N("taint"));
        foreach (var (id, where) in Sv.D(e, "recruit")) s.Vetting.Send(id.AsString(), where.AsString());
        if (Sv.S(e, "shutdown") is { Length: > 0 } step) s.Shutdown.Do(step);
        if (Sv.S(e, "finale") is { Length: > 0 } end) s.Finale(end);
        if (e.ContainsKey("promise") && speaker != null) s.MakePromise(speaker, Sv.S(e, "promise"), Sv.S(e, "promise_text"));
        if (e.ContainsKey("record"))
        {
            var rec = Sv.D(e, "record");
            s.FileRecord(Sv.S(rec, "kind", "LOG"), Sv.S(rec, "id"), Sv.S(rec, "source"), Sv.S(rec, "title"), Sv.S(rec, "text"), Sv.S(rec, "claim"), Sv.S(rec, "note"));
        }
    }

    static List<CrewMember> Who(TankSim s, string scope, CrewMember speaker)
    {
        var crew = s.Living.ToList();
        var mates = crew.Where(c => !c.IsCommander).ToList();
        IEnumerable<CrewMember> pick = scope switch
        {
            "speaker" => crew.Where(c => c == speaker),
            "commander" => crew.Where(c => c.IsCommander),
            "crew" => crew,
            "others" => crew.Where(c => c != speaker && !c.IsCommander),
            "worst" => crew.OrderBy(c => c.Health).Take(1),
            "random" => mates.Count == 0 ? crew.Take(1) : new[] { mates[(int)(s.Roll() * mates.Count) % mates.Count] },
            "expendable" => crew.Where(c => c == s.Expendable),
            "rivals" => s.TopRivals() is { } r ? new[] { r.a, r.b } : Array.Empty<CrewMember>(),
            "deck3" => crew.Where(c => Rooms.Main(c.Deck) == 2),
            _ => Array.Empty<CrewMember>(),
        };
        return pick.ToList();
    }

    static void Change(CrewMember c, Dict d)
    {
        TankSim.Mood(c, Sv.F(d, "trust"), Sv.F(d, "resentment"), Sv.F(d, "stress"));
        c.Health += Sv.F(d, "health"); c.Fatigue += Sv.F(d, "fatigue"); c.Hunger += Sv.F(d, "hunger");
        c.Thirst += Sv.F(d, "thirst"); c.Hygiene += Sv.F(d, "hygiene");
        if (Enum.TryParse<Share>(Sv.S(d, "food"), out var f)) c.Food = f;
        if (Enum.TryParse<Share>(Sv.S(d, "water_share"), out var w)) c.Water = w;
        TankSim.ClampNeeds(c);
    }
}
