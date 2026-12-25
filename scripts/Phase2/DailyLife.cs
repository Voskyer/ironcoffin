using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>Something the Commander told a crewmate at breakfast. Checked at lights out.</summary>
public sealed class Promise
{
    public CrewMember To;
    public string Text;
    /// <summary>What must be true at lights out: food, water, care:Shower|Rest|Med, station:<id>, docked, lights.</summary>
    public string Rule = "";
    /// <summary>Optional custom check (tests). Rules are what get saved.</summary>
    public Func<bool> Kept;
}

/// <summary>The living half of the tank: shifts, sleep, washing, meals, per-crew shares, care priority, trust and resentment.</summary>
public sealed partial class TankSim
{
    public const float QuotaFactor = 0.75f;
    public int QuotaDays; // days left on an obeyed A.E.G.I.S. ration-cut order
    public readonly CareBook Care = new();
    public readonly List<Promise> Promises = new();
    public readonly HashSet<string> StaffedToday = new();
    static readonly string[] LivingRooms = { "dining", "entertainment", "washroom", "bunks" };

    public IEnumerable<CrewMember> Living => Humans.Where(h => !h.IsDead);
    public float FoodIssue => Living.Sum(h => h.Food.Amount()) + GuestPlates;
    public float WaterIssue => Living.Sum(h => h.Water.Amount()) + GuestPlates - MercyPlates + MercyCups;
    public float FoodQuota => Living.Count() * QuotaFactor;
    public bool OverQuota => QuotaDays > 0 && FoodIssue - (Story.Has("stow_hidden") ? GuestPlates - MercyPlates - Vetting.Plates : 0f) > FoodQuota + 0.01f;
    public bool HasCare(CrewMember c) => Care.Any(c);

    // ---------- Shifts ----------
    public static bool WorksWatch(ShiftKind s, int watch) => s switch
    {
        ShiftKind.Day => watch < 2, ShiftKind.Night => watch >= 2, _ => true,
    };

    /// <summary>On shift = working in their zone (or on an emergency order). A double shift gives up its last watch if care was promised.</summary>
    public bool OnShift(CrewMember c, int watch) =>
        !c.IsDead && !StandingDown && (AtStations || c.CalledOut && watch == Watch || (c.AssignedStation != null || c.Zone != Zone.OffDuty && c.Resentment < AutoDuty.RefuseAt) && WorksWatch(c.Shift, watch) &&
        !(c.Shift == ShiftKind.Double && watch == WatchesPerDay - 1 && HasCare(c)));

    /// <summary>On shift with nothing urgent to hold: walking the zone, checking gauges, tidying.</summary>
    public bool OnRounds(CrewMember c, int watch) => c.AssignedStation == null && OnShift(c, watch);
    public bool RoundsIn(Zone zone) => Living.Any(h => h.Zone == zone && h.Activity == Activity.Rounds);

    /// <summary>What a crewmate does in a watch: their post, or living time (care first, then meals, then sleep).</summary>
    public Activity ActivityFor(CrewMember c, int watch)
    {
        if (OnShift(c, watch))
            return c.AssignedStation switch
            {
                "bunks" => Activity.Sleeping, "washroom" => Activity.Showering, "dining" => Activity.Eating,
                "entertainment" => Activity.Downtime, null => Activity.Rounds, _ => Activity.Duty,
            };
        if (StandingDown) return watch == WatchesPerDay - 1 ? Activity.Sleeping : watch == March.RestFrom ? Activity.Eating : Activity.Downtime;
        var free = Enumerable.Range(0, WatchesPerDay).Where(w => !OnShift(c, w)).ToList();
        int slot = free.IndexOf(watch);
        bool shower = Care.Has(CareKind.Shower, c), med = Care.Has(CareKind.Med, c);
        if (slot == free.Count - 1 && free.Count > 1) return Activity.Sleeping;
        if (slot == 0 && med) return Activity.Treatment;
        if (shower && slot == (med && free.Count > 2 ? 1 : 0)) return Activity.Showering;
        if (free.Count == 1) return Activity.Sleeping;
        if (c.Zone == Zone.OffDuty && c.Forced == null) // a whole day off: do whatever the body asks for first
        {
            if (c.Hygiene < 45f && !c.ShoweredToday && Water >= 2f && Living.Count(o => o != c && o.Activity == Activity.Showering) < CareBook.Slots(CareKind.Shower)) return Activity.Showering;
            if (c.Fatigue >= 60f && c.Hunger < 60f) return Activity.Sleeping;
        }
        return slot == 0 ? Activity.Eating : Activity.Downtime;
    }

    public void BeginWatch()
    {
        WatchTheGlass();
        AutoDuty.Plan(this, Watch);
        foreach (var h in Living) h.Activity = Activity.Idle;
        foreach (var h in Living) h.Activity = ActivityFor(h, Watch);
        var out_ = Living.Where(h => h.CalledOut).Select(Last).ToList();
        if (out_.Count > 0) Say(AutoDuty.ReactorCrisis(this) ? $"CORE CRITICAL: {string.Join(" and ", out_)} called out of bed for the core." : $"{string.Join(" and ", out_)} called out to cover {string.Join(" and ", Living.Where(h => h.CalledOut && h.AssignedStation != null).Select(h => TankLayout.NameOf(h.AssignedStation)))}.");
    }

    void ResolveCrew()
    {
        bool medic = Staffed("medbay");
        if (medic && Medkits > 0f && Living.OrderBy(h => h.Health).FirstOrDefault(h => h.Health < 100f) is { } worst)
        {
            worst.Health += 15f;
            Medkits = Mathf.Max(0f, Medkits - 0.25f);
        }
        bool tidy = RoundsIn(Zone.Habitat); // somebody made coffee, somebody mended the lamp
        foreach (var h in Living.ToList())
        {
            float ds = 3f; // the tank wears on everyone; rest, meals and tapes push back
            if (SilentRunning) ds += 5f;
            if (Cold > 50f) ds += 4f;
            if (Heat > 85f && Rooms.Main(h.Deck) == 2) { ds += 8f; h.Health -= RadiationDose; }
            switch (h.Activity)
            {
                case Activity.Duty:
                    h.Fatigue += h.Shift == ShiftKind.Double ? 14f : 11f;
                    h.Hygiene -= h.AssignedStation is "reactor" or "coolant" or "hullhatch" ? 8f : 4f;
                    if (h.Fatigue > 85f) { ds += 4f; h.Health -= 3f; }
                    break;
                case Activity.Rounds: h.Fatigue += h.Shift == ShiftKind.Double ? 10f : 7f; h.Hygiene -= 3f; break;
                case Activity.Sleeping: h.Fatigue -= 22f; h.Health += 2f; ds -= 7f; break;
                case Activity.Showering: ds -= TakeShower(h) ? 6f : 0f; break;
                case Activity.Eating: h.Hygiene -= 1f; ds -= 4f; break;
                case Activity.Downtime: ds -= Tapes > 0 ? 11f : 7f; break;
                case Activity.Treatment: ds -= 2f; break;
            }
            if (h.CalledOut) ds += 3f;
            if (tidy) ds -= 1f;
            if (AtStations) h.Fatigue = Mathf.Min(70f, h.Fatigue); // running on nerves
            if (h.Hygiene < 25f) ds += 2f;
            h.Stress += Steeled && ds > 0f ? ds * 0.8f : ds;
            ClampNeeds(h);
        }
        foreach (var c in Humans.Concat(Stewards))
            if (c.OnStation && c.AssignedStation != null && !c.Inert && !Story.Locked.Contains(c.AssignedStation)) StaffedToday.Add(c.AssignedStation);
        if (Living.Any(h => h.Zone == Zone.OffDuty && h.Forced == null)) StaffedToday.UnionWith(LivingRooms); // somebody with the day off uses all of them
    }

    bool TakeShower(CrewMember h)
    {
        if (h.ShoweredToday || Water < 0.5f) return false;
        Water -= 0.5f;
        h.Hygiene += 60f;
        h.ShoweredToday = true;
        return true;
    }

    public static void ClampNeeds(CrewMember h)
    {
        h.Stress = Mathf.Clamp(h.Stress, 0f, 100f); h.Health = Mathf.Clamp(h.Health, 0f, 100f);
        h.Hunger = Mathf.Clamp(h.Hunger, 0f, 100f); h.Thirst = Mathf.Clamp(h.Thirst, 0f, 100f);
        h.Fatigue = Mathf.Clamp(h.Fatigue, 0f, 100f); h.Hygiene = Mathf.Clamp(h.Hygiene, 0f, 100f);
        h.Trust = Mathf.Clamp(h.Trust, 0f, 100f); h.Resentment = Mathf.Clamp(h.Resentment, 0f, 100f);
    }

    /// <summary>Nudge how someone feels. The Commander does not trust or resent themselves.</summary>
    public static void Mood(CrewMember c, float trust = 0f, float resentment = 0f, float stress = 0f)
    {
        if (!c.IsCommander) { c.Trust += trust; c.Resentment += resentment; }
        c.Stress += stress;
        ClampNeeds(c);
    }

    /// <summary>Give someone one of the day's shower / rest / med slots (same person again clears it).</summary>
    public void SetCare(CareKind kind, CrewMember c, bool toggle = true)
    {
        if (toggle && Care.Has(kind, c)) Care.Take(kind, c);
        else if (c is { IsSteward: false, IsDead: false }) Care.Give(kind, c);
    }

    // ---------- Lights out ----------
    /// <summary>End of the day: issue each person's share, spend care slots, settle promises, then roll the calendar.</summary>
    public void CloseDay()
    {
        IssueShares();
        SpendCare();
        SettlePromises();
        SettleFriction();
        var thief = Living.Where(h => !h.IsCommander && h.Resentment >= 70f).OrderByDescending(h => h.Resentment).FirstOrDefault();
        Story.ThiefId = "";
        if (thief != null && Rations >= 1f)
        {
            Rations -= 1f;
            thief.Hunger = Mathf.Max(0f, thief.Hunger - 20f);
            Story.ThiefId = thief.Id;
            Overnight.Add("theft");
            Say("Somebody forced the galley lockers overnight. 1 ration is missing.");
        }
        Hideout.Night(this);
        Mercy.MercyBook.Night(this);
        Galley.Night();
        Lab.Night();
        Vetting.Night();
        Ward.Night(this);
        TurnDay();
    }

    /// <summary>Midnight: whatever only counts for one day is wiped, and the calendar moves on.</summary>
    void TurnDay()
    {
        March.RestFrom = -1;
        foreach (var h in Humans) h.ShoweredToday = false;
        foreach (var c in Humans.Concat(Stewards).Where(c => c.Forced != null)) { c.Forced = null; c.AssignedStation = null; c.Post = null; } // emergency orders last one day
        foreach (var c in Humans) c.CalledOut = false;
        Care.Clear();
        StaffedToday.Clear();
        if (SuitDays > 0) SuitDays--;
        Day++;
        Watch = 0;
        _sabotagedToday = false;
    }

    void IssueShares()
    {
        var crew = Living.ToList();
        if (crew.Count == 0) return;
        float needF = FoodIssue, needW = WaterIssue;
        float cutF = needF > 0f ? Mathf.Min(1f, Rations / needF) : 1f, cutW = needW > 0f ? Mathf.Min(1f, Water / needW) : 1f;
        bool over = OverQuota;
        Rations = Mathf.Max(0f, Rations - needF);
        Water = Mathf.Max(0f, Water - needW);

        float best = crew.Max(PlateOf);
        foreach (var h in crew)
        {
            float f = h.Food.Amount() * cutF, w = h.Water.Amount() * cutW;
            h.Hunger += 35f - f * 40f; // none +35, reduced +15, normal -5, extra -25
            h.Thirst += 45f - w * 50f; // none +45, reduced +20, normal -5, extra -30
            float stress = (1f - Mathf.Min(1f, (f + w) / 2f)) * 14f;
            if (h.Hunger >= 70f) { h.Health -= 8f; stress += 6f; }
            if (h.Thirst >= 70f) { h.Health -= 12f; stress += 6f; }

            // Everyone can see everyone else's plate.
            float gap = best - PlateOf(h);
            float others = crew.Count > 1 ? crew.Where(o => o != h).Average(PlateOf) : PlateOf(h);
            float lead = PlateOf(h) - others;
            if (gap > 0.01f)
            {
                bool bossAteBest = crew.Any(o => o.IsCommander && PlateOf(o) >= best - 0.01f);
                float grudge = gap * 12f * (bossAteBest ? 1.5f : 1f) * (h.Flaw == "Paranoid" ? 1.5f : 1f);
                Mood(h, trust: -gap * 6f, resentment: grudge);
            }
            if (lead > 0.01f) Mood(h, trust: lead * 10f, resentment: -lead * 10f, stress: -lead * 8f);
            h.Stress += stress;
            ClampNeeds(h);
        }
        // the best-fed and the worst-fed at the same table start to dislike each other, not just you
        var mates = crew.Where(h => !h.IsCommander).ToList();
        if (mates.Count >= 2 && mates.MaxBy(PlateOf) is { } fed && mates.MinBy(PlateOf) is { } thin && PlateOf(fed) - PlateOf(thin) >= 0.5f)
            Story.AddFriction(fed.Id, thin.Id, 8f);
        Say($"Issued {needF:0.#} food and {needW:0.#} water across {crew.Count + (Story.Has("stow_hidden") ? 0 : Guests) + Passengers.Count()} plates." +
            $"{(cutF < 1f ? " NOT ENOUGH FOOD: every plate cut." : "")}{(cutW < 1f ? " NOT ENOUGH WATER: every cup cut." : "")}");
        foreach (var h in crew.Where(h => h.Food == Share.None || h.Water == Share.None))
            Say($"{h.Name} got {(h.Food == Share.None ? "no food" : "no water")} today. Everyone saw it.");

        FeedGuests(cutF, cutW);

        if (QuotaDays <= 0) return;
        Compliance = Mathf.Clamp(Compliance + (over ? -8f : 2f), 0f, 100f);
        Say(over ? "A.E.G.I.S. AUDIT: food issue OVER QUOTA. (-8 compliance)" : "A.E.G.I.S. AUDIT: food issue within quota. (+2 compliance)");
        QuotaDays--;
    }

    static float PlateOf(CrewMember c) => (c.Food.Amount() + c.Water.Amount()) / 2f;

    void SpendCare()
    {
        foreach (var (kind, c) in Care.All.ToList())
        {
            if (c.IsDead) continue;
            float chosen = NeedFor(kind, c) + 10f;
            switch (kind)
            {
                case CareKind.Shower: break; // the shower itself happened during a watch
                case CareKind.Rest: c.Fatigue -= 35f; Mood(c, trust: 3f, stress: -8f); break;
                case CareKind.Med:
                    if (Medkits >= 0.5f) { Medkits -= 0.5f; c.Health += 30f; } else c.Health += 8f;
                    Mood(c, trust: 3f, stress: -4f);
                    break;
            }
            ClampNeeds(c);
            // people who needed it more, and know it
            foreach (var o in Living.Where(o => !Care.Has(kind, o) && !o.IsCommander && NeedFor(kind, o) > 60f && NeedFor(kind, o) > chosen))
                Mood(o, trust: -2f, resentment: 5f);
        }
    }

    public static float NeedFor(CareKind kind, CrewMember c) => kind switch
    {
        CareKind.Shower => 100f - c.Hygiene, CareKind.Rest => c.Fatigue, _ => 100f - c.Health,
    };

    public bool IsKept(Promise p)
    {
        if (p.Kept != null) return p.Kept();
        var rule = p.Rule.Split(':');
        switch (rule[0])
        {
            case "food": return p.To.Food == Share.Extra;
            case "water": return p.To.Water == Share.Extra;
            case "care":
                var kind = Enum.Parse<CareKind>(rule[1]);
                return kind == CareKind.Shower ? p.To.ShoweredToday : Care.Has(kind, p.To);
            case "station": return StaffedToday.Contains(rule[1]);
            case "docked": return Stewards.All(s => s.Dormant || s.Deactivated || s.Zone == Zone.OffDuty && s.Forced is null or "bay1" or "bay2");
            case "lights": return !SilentRunning;
            default: return true;
        }
    }

    void SettlePromises()
    {
        foreach (var p in Promises.Where(p => !p.To.IsDead))
        {
            bool kept = IsKept(p);
            if (kept) Mood(p.To, trust: 8f, resentment: -6f, stress: -4f);
            else Mood(p.To, trust: -12f, resentment: 10f, stress: 3f);
            Say(kept ? $"You kept your word to {p.To.Name}: {p.Text}." : $"You BROKE your word to {p.To.Name}: {p.Text}.");
        }
        Promises.Clear();
    }
}
