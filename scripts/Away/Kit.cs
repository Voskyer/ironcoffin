using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Away;

/// <summary>Dice of the expedition's own, so that nothing done off the hull moves the run's dice. A save keeps the seed and how many have been thrown.</summary>
public sealed class Dice
{
    public int Seed { get; private set; }
    public int Thrown { get; private set; }
    System.Random _rng;
    public Dice(int seed, int thrown = 0) { Seed = seed; _rng = new System.Random(seed); for (int i = 0; i < thrown; i++) _rng.NextDouble(); Thrown = thrown; }
    public double Next() { Thrown++; return _rng.NextDouble(); }
    public int Between(int min, int max) => max <= min ? min : min + (int)(Next() * (max - min + 1));
    public bool Chance(float percent) => Next() * 100.0 < percent;
}

/// <summary>Somebody who goes down on the cargo lift: one of the crew in a suit, or a machine. What they wear and carry, the air they have left, and how whole the suit is.</summary>
public sealed class Member
{
    public string Id = "", Name = "";
    public bool Commander;
    public SuitDef Suit; public TankDef Tank; public WeaponDef Gun, Hand;
    /// <summary>Set for a machine: it has no suit, no bottle and no name of its own.</summary>
    public RobotDef Bot;
    public bool Robot => Bot != null;
    public float O2, O2Max;
    public int Seal, Patches, Hp, HpMax;
    /// <summary>Sent up the line or carried out: no longer in the room / stopped in a fight / a machine that will not be coming back.</summary>
    public bool Out, Down, Lost;
    public readonly List<string> Carry = new(), Spool = new();
    /// <summary>The person aboard (null for a machine), and the body that is drawn off the hull.</summary>
    public CrewMember Real;
    public CrewMember Body;

    public bool Breached => !Robot && Seal <= 0;
    public bool Here => !Out && !Lost;
    public bool Able => Here && !Down;
    public int Armour => Robot ? Bot.Armour : Suit.Armour;
    public int Move => Mathf.Max(1, Robot ? Bot.Move : Suit.Move + Tank.Move);
    public int Slots => Robot ? Bot.Carry : (int)AwayData.Rule("carry");
    public int Free => Slots - Carry.Sum(i => Items.Get(i).Slots);
    public WeaponDef Strike => Robot ? Bot.Melee : Gun is { Reach: true } ? Gun : Hand;
    public string Look => Robot ? Bot.Look : Suit.Look;

    public static Member Of(TankSim s, CrewMember c, string[] kit)
    {
        var m = new Member { Id = c.Id, Name = c.Surname.ToUpper(), Commander = c.IsCommander, Real = c, Suit = AwayData.Suit(kit[0]), Tank = AwayData.Tank(kit[1]), Gun = AwayData.Gun(kit[2]), Hand = AwayData.Hand(kit[3]) };
        m.O2 = m.O2Max = m.Tank.O2; m.Seal = m.Suit.Seal; m.Patches = m.Suit.Patches;
        m.Hp = m.HpMax = Mathf.Max(4, Mathf.RoundToInt(AwayData.Rule("hp_base") + c.Health * AwayData.Rule("hp_per_health")));
        m.Dress();
        return m;
    }

    public static Member Of(TankSim s, RobotDef r)
    {
        var m = new Member { Id = r.Id, Name = RobotMemory.Name(s, r), Bot = r, Hp = r.Hp, HpMax = r.Hp, Seal = 100 };
        m.Dress();
        return m;
    }

    /// <summary>The body for the picture: a suit has no face, so one set of sheets serves everybody who wears it.</summary>
    void Dress() => Body = new CrewMember { Id = Robot ? Bot.Look : "away_" + Suit.Look, Name = Name, IsSteward = Robot && Bot.Role == "heavy", Speed = 3f, Color = Robot ? new Color("8a7443") : new Color("6f7750") };

    public Dict Capture() => new()
    {
        ["id"] = Id, ["robot"] = Robot, ["suit"] = Suit?.Id ?? "", ["tank"] = Tank?.Id ?? "", ["gun"] = Gun?.Id ?? "", ["hand"] = Hand?.Id ?? "", ["o2"] = O2, ["seal"] = Seal, ["patches"] = Patches, ["hp"] = Hp, ["hp_max"] = HpMax,
        ["out"] = Out, ["down"] = Down, ["lost"] = Lost, ["carry"] = Sv.Strings(Carry), ["spool"] = Sv.Strings(Spool), ["at"] = new Godot.Collections.Array { Body.Pos.X, Body.Pos.Y },
    };

    public static Member Restore(TankSim s, Dict d)
    {
        Member m;
        if (Sv.B(d, "robot")) { if (AwayData.Robot(Sv.S(d, "id")) is not { } bot) return null; m = Of(s, bot); }
        else { if (s.Humans.FirstOrDefault(c => c.Id == Sv.S(d, "id")) is not { } c) return null; m = Of(s, c, new[] { Sv.S(d, "suit"), Sv.S(d, "tank"), Sv.S(d, "gun"), Sv.S(d, "hand") }); }
        m.O2 = Sv.F(d, "o2"); m.Seal = Sv.I(d, "seal"); m.Patches = Sv.I(d, "patches"); m.Hp = Sv.I(d, "hp"); m.HpMax = Sv.I(d, "hp_max", m.HpMax);
        m.Out = Sv.B(d, "out"); m.Down = Sv.B(d, "down"); m.Lost = Sv.B(d, "lost");
        m.Carry.AddRange(Sv.Strings(d, "carry")); m.Spool.AddRange(Sv.Strings(d, "spool"));
        if (d.ContainsKey("at")) { var a = d["at"].AsGodotArray(); m.Body.Pos = new Vector2(a[0].AsSingle(), a[1].AsSingle()); }
        return m;
    }
}

/// <summary>Who goes and with what: one line of the sheet at the suit lockers. Nothing is drawn from the stores until the lift goes down.</summary>
public sealed class Loadout
{
    public string Id = "";
    public bool Robot, Going;
    public string Suit = "hazmat", Tank = "single", Gun = "", Hand = "wrench";
    public string[] Kit => new[] { Suit, Tank, Gun, Hand };
}

/// <summary>The sheet at the suit lockers, filled in already (the default party and what each trade takes), and what it costs the stores.</summary>
public static class Kitting
{
    /// <summary>Robots that are aboard, in working order and willing.</summary>
    public static IEnumerable<RobotDef> Machines(TankSim s) => AwayData.Robots.Where(r => !s.Away.Gone.Contains(r.Id) && Conditions.All(r.Requires, s) && (r.Role != "heavy" || s.Stewards.Any(u => u.Id == r.Id && !u.Inert)));

    public static List<Loadout> Sheet(TankSim s, SiteDef site)
    {
        var list = new List<Loadout>();
        var crew = s.Living.ToList();
        var order = AwayData.Order.Select(id => crew.FirstOrDefault(c => c.Id == id)).Where(c => c != null).ToList();
        var first = order.Where(c => c.Health >= 35f).Take((int)AwayData.Rule("party") - 1).ToList();
        foreach (var c in crew.Where(c => c.IsCommander).Concat(order))
        {
            var kit = AwayData.Default(c.Id);
            list.Add(new Loadout { Id = c.Id, Going = c.IsCommander || first.Contains(c), Suit = kit[0], Tank = kit[1], Gun = kit[2], Hand = kit[3] });
        }
        foreach (var r in Machines(s)) list.Add(new Loadout { Id = r.Id, Robot = true, Going = r.Role == "recon" });
        Afford(s, list);
        return list;
    }

    public static (float ammo, float fuel, float rifles, float batteries) Cost(IEnumerable<Loadout> going)
    {
        float ammo = 0f, fuel = 0f, rifles = 0f, batteries = 0f;
        foreach (var l in going.Where(l => l.Going))
        {
            if (l.Robot) { batteries += AwayData.Robot(l.Id)?.Battery ?? 0f; continue; }
            if (AwayData.Gun(l.Gun) is not { } g) continue;
            ammo += g.Ammo; fuel += g.Fuel;
            if (g.Store == "rifles") rifles += 1f;
        }
        return (ammo, fuel, rifles, batteries);
    }

    public static bool Affordable(TankSim s, IEnumerable<Loadout> sheet)
    {
        var (ammo, fuel, rifles, batteries) = Cost(sheet);
        return ammo <= s.Ammo + 0.001f && fuel <= s.Fuel + 0.001f && rifles <= s.Rifles + 0.001f && batteries <= s.Batteries + 0.001f;
    }

    /// <summary>Whoever the stores cannot arm goes with what everybody has: there is always a way down with empty lockers.</summary>
    public static void Afford(TankSim s, List<Loadout> sheet)
    {
        foreach (var l in sheet.Where(l => l.Going).Reverse())
        {
            if (Affordable(s, sheet)) return;
            if (l.Robot) l.Going = false; else l.Gun = "";
        }
    }

    /// <summary>Why this sheet cannot go down, or "".</summary>
    public static string Problem(TankSim s, SiteDef site, List<Loadout> sheet)
    {
        var going = sheet.Where(l => l.Going).ToList();
        if (going.Count == 0) return "NOBODY IS GOING";
        if (going.Count(l => !l.Robot) > (int)AwayData.Rule("party")) return $"THE LIFT TAKES {(int)AwayData.Rule("party")} IN SUITS";
        if (going.Count(l => l.Robot) > (int)AwayData.Rule("robots")) return $"THE LIFT TAKES {(int)AwayData.Rule("robots")} MACHINES";
        if (site.Story && !going.Any(l => s.Living.Any(c => c.IsCommander && c.Id == l.Id))) return "THIS ONE THE COMMANDER HAS TO SEE";
        return Affordable(s, sheet) ? "" : "THE STORES DO NOT HOLD THAT";
    }

    /// <summary>The lift goes down: what was signed for leaves the stores, and the party is made.</summary>
    public static List<Member> Issue(TankSim s, List<Loadout> sheet)
    {
        var (ammo, fuel, _, batteries) = Cost(sheet);
        s.Ammo = Mathf.Max(0f, s.Ammo - ammo); s.Fuel = Mathf.Max(0f, s.Fuel - fuel); s.Batteries = Mathf.Max(0f, s.Batteries - batteries);
        var party = new List<Member>();
        foreach (var l in sheet.Where(l => l.Going))
            if (l.Robot) { if (AwayData.Robot(l.Id) is { } bot) party.Add(Member.Of(s, bot)); }
            else if (s.Living.FirstOrDefault(c => c.Id == l.Id) is { } c) party.Add(Member.Of(s, c, l.Kit));
        return party.OrderByDescending(m => m.Commander).ThenBy(m => m.Robot).ToList();
    }
}
