using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Away;

/// <summary>Somebody in a fight: one of the party, or one of theirs.</summary>
public sealed class Unit
{
    public Member M; public FoeDef F;
    public string Name = "";
    public Vector2I At;
    public int Hp, HpMax, Ap, Work = -1, Turns;
    public bool Down, Gone, Hunkered;
    /// <summary>For the picture: what they are seen doing, and for how long yet.</summary>
    public string Emote = ""; public float EmoteT; public Vector2I Aim;
    public CrewMember Body;
    public bool Ours => M != null;
    public bool Active => !Down && !Gone;
    public bool Robot => M is { Robot: true };
    public int Armour => Ours ? M.Armour : F.Armour;
    public int Move => Ours ? M.Move : F.Move;
    /// <summary>What they fire across a room, if anything.</summary>
    public WeaponDef Gun => Ours ? M.Gun is { Reach: false } g ? g : null : F.Gun;
    /// <summary>What they use at arm's length, if anything.</summary>
    public WeaponDef Hand => Ours ? M.Strike : F.Melee;
    public string Look => Ours ? M.Look : F.Look;
}

/// <summary>Something that happened in a fight, for the log and for the picture.</summary>
public sealed record Beat(Unit Who, string Kind, Vector2I From, Vector2I To, bool Hit = false, int Dmg = 0, Unit At = null, string Text = "");

/// <summary>A fight off the hull, in turns (v0.34): our side moves, then theirs. Two actions a turn; moving is one, and anything else ends the turn.
/// No clock, no nodes; the dice are the expedition's own. Nobody of the crew dies here: at nothing they are DOWN and carried.</summary>
public sealed partial class Skirmish
{
    public readonly FightDef Def; public readonly RoomDef Room; public readonly Dice Dice;
    public readonly List<Unit> Units = new();
    public readonly Dictionary<Vector2I, string> Cover = new();
    public readonly HashSet<Vector2I> Broken = new();
    /// <summary>Caches that are empty now.</summary>
    public readonly HashSet<int> Opened = new();
    public readonly List<Beat> Feed = new();
    public readonly List<string> Log = new();
    public int Round = 1;
    /// <summary>"" while it goes on; then won, held or driven.</summary>
    public string Result = "";
    public bool Scouted;
    readonly char[,] _cells;
    readonly int _w, _h, _foes;
    static readonly Vector2I[] Steps = { new(1, 0), new(0, 1), new(-1, 0), new(0, -1) };

    public bool Over => Result != "";
    public IEnumerable<Unit> Ours => Units.Where(u => u.Ours && u.Active);
    public IEnumerable<Unit> Theirs => Units.Where(u => !u.Ours && u.Active);
    public int Ap => (int)AwayData.Rule("ap");
    public int Bonus => Scouted && Round == 1 ? (int)AwayData.Rule("flank_bonus") : 0;

    /// <summary>`fighters` = whoever of the party could still stand when it began.</summary>
    public Skirmish(FightDef def, RoomDef room, List<Member> fighters, Dice dice, bool scouted)
    {
        Def = def; Room = room; Dice = dice; Scouted = scouted;
        _h = room.Rows.Length; _w = room.Rows.Max(r => r.Length);
        _cells = new char[_w, _h];
        for (int y = 0; y < _h; y++)
            for (int x = 0; x < _w; x++)
            {
                char ch = x < room.Rows[y].Length ? room.Rows[y][x] : ' ';
                _cells[x, y] = ch;
                if (room.Cover.TryGetValue(ch, out string tier)) Cover[new Vector2I(x, y)] = tier;
            }
        int i = 0;
        foreach (var m in fighters)
            Units.Add(new Unit { M = m, Name = m.Name, At = Spot(def.Ours, i++), Hp = m.Hp, HpMax = m.HpMax, Body = m.Body });
        int n = 0;
        foreach (var (kind, at) in def.Foes)
            if (AwayData.Foe(kind) is { } f)
                Units.Add(new Unit { F = f, Name = f.Name, At = at, Hp = f.Hp, HpMax = f.Hp, Body = new CrewMember { Id = "away_" + f.Look, Name = f.Name + " " + ++n, Color = new Color("a52522"), Speed = 3f } });
        _foes = Units.Count(u => !u.Ours);
        foreach (var u in Units) { u.Body.Pos = u.At; u.Ap = u.Ours ? Ap : 0; }
        if (def.Intro != "") Log.Add(def.Intro);
        if (scouted) Log.Add("They have not seen us yet: the first shots are ours to place.");
    }

    Vector2I Spot(List<Vector2I> wanted, int i)
    {
        if (i < wanted.Count && Free(wanted[i])) return wanted[i];
        var from = wanted.Count > 0 ? wanted[0] : Room.Entry;
        return Flood(from, 99, true).Keys.Where(Free).OrderBy(c => (c - from).LengthSquared()).ThenBy(c => c.Y * 100 + c.X).First();
    }

    public char At(Vector2I c) => c.X >= 0 && c.Y >= 0 && c.X < _w && c.Y < _h ? _cells[c.X, c.Y] : ' ';
    public bool Floor(Vector2I c) => At(c) is '.' or ',';
    /// <summary>Stops a line of sight: a wall, or a machine as tall as a person. Low cover does not.</summary>
    public bool Blocks(Vector2I c) => At(c) is var ch && ch != '.' && ch != ',' && !Cover.ContainsKey(c) && !Broken.Contains(c);
    public Unit On(Vector2I c) => Units.FirstOrDefault(u => u.Active && u.At == c);
    public bool Free(Vector2I c) => Floor(c) && On(c) == null;
    public bool Sees(Vector2I a, Vector2I b) => Away.Cover.Sight(Blocks, a, b);
    public Cache CacheBy(Unit u) => Def.Caches.Where((c, i) => !Opened.Contains(i) && Away.Cover.Distance(c.At, u.At) <= 1).FirstOrDefault();

    /// <summary>Every cell that can be walked to in that many steps, and how many it takes.</summary>
    public Dictionary<Vector2I, int> Flood(Vector2I from, int steps, bool through = false)
    {
        var seen = new Dictionary<Vector2I, int> { [from] = 0 };
        var open = new Queue<Vector2I>();
        open.Enqueue(from);
        while (open.Count > 0)
        {
            var c = open.Dequeue();
            if (seen[c] >= steps) continue;
            foreach (var d in Steps)
            {
                var n = c + d;
                if (seen.ContainsKey(n) || !Floor(n) || !through && On(n) != null) continue;
                seen[n] = seen[c] + 1;
                open.Enqueue(n);
            }
        }
        return seen;
    }

    public Dictionary<Vector2I, int> Reach(Unit u) => u.Ap <= 0 || !u.Active ? new() : Flood(u.At, u.Move);

    public Odds OddsOf(Unit u, Unit target, Vector2I? from = null)
    {
        var at = from ?? u.At;
        return Away.Cover.Shot(u.Gun, at, target.At, Cover, target.Hunkered, Sees(at, target.At), u.Ours ? Bonus : 0);
    }

    public bool Move(Unit u, Vector2I to)
    {
        if (Over || !Reach(u).TryGetValue(to, out int steps) || steps == 0) return false;
        Feed.Add(new Beat(u, "move", u.At, to));
        u.At = to; u.Ap--; u.Hunkered = false; u.Work = -1;
        return true;
    }

    public bool Shoot(Unit u, Unit target)
    {
        if (Over || u.Ap <= 0 || u.Gun == null || target == null || !target.Active || target.Ours == u.Ours) return false;
        var odds = OddsOf(u, target);
        if (!odds.Sight) return false;
        bool hit = Dice.Chance(odds.Final);
        int dmg = hit ? Hurt(u, u.Gun, target) : 0;
        Feed.Add(new Beat(u, "shoot", u.At, target.At, hit, dmg, target));
        Log.Add($"{u.Name} fires the {u.Gun.Name.ToLower()} at {target.Name}: {odds.Final}%. {(hit ? $"HIT, {dmg}." : "Miss.")}{Fallen(target)}");
        // the short gun takes the bed or the crate with it, hit or miss
        if (u.Gun.Breaks != "" && Away.Cover.Between(Cover, target.At, u.At) is { Mitigation: > 0 } tier && tier.Id == u.Gun.Breaks) Smash(target.At, u.At);
        Spend(u, "shoot", target.At);
        return true;
    }

    public bool Strike(Unit u, Unit target)
    {
        if (Over || u.Ap <= 0 || u.Hand == null || target == null || !target.Active || target.Ours == u.Ours || Away.Cover.Distance(u.At, target.At) > 1) return false;
        bool hit = Dice.Chance(Mathf.Clamp(u.Hand.Aim + (u.Ours ? Bonus : 0), AwayData.Rule("least_chance"), AwayData.Rule("most_chance")));
        int dmg = hit ? Hurt(u, u.Hand, target) : 0;
        Feed.Add(new Beat(u, "strike", u.At, target.At, hit, dmg, target));
        Log.Add($"{u.Name} goes at {target.Name} with the {u.Hand.Name.ToLower()}: {(hit ? $"HIT, {dmg}." : "wide.")}{Fallen(target)}");
        Spend(u, "strike", target.At);
        return true;
    }

    /// <summary>Head down behind whatever there is: harder to hit until they next move.</summary>
    public bool Hunker(Unit u)
    {
        if (Over || u.Ap <= 0 || !u.Active) return false;
        u.Hunkered = true;
        Feed.Add(new Beat(u, "hunker", u.At, u.At));
        Spend(u, "hunker", u.At);
        return true;
    }

    /// <summary>Go through a locker or a body, or strip a machine, with the room still being shot at. A search is one turn; stripping is two, or one with the right tool or a hauler.</summary>
    public bool Search(Unit u)
    {
        if (Over || u.Ap <= 0 || !u.Ours || CacheBy(u) is not { } cache) return false;
        int index = Def.Caches.IndexOf(cache);
        bool strip = cache.Kind == "salvage";
        int need = strip && (u.M.Gun?.Salvage ?? 0) + (u.M.Bot?.Salvage ?? 0) == 0 ? 2 : 1;
        u.Turns = u.Work == index ? u.Turns + 1 : 1;
        u.Work = index;
        string kind = strip ? "salvage" : "search";
        if (u.Turns < need) { Log.Add($"{u.Name} is stripping the {cache.Name.ToLower()}: one more turn."); Feed.Add(new Beat(u, kind, u.At, cache.At)); Spend(u, kind, cache.At); return true; }
        Opened.Add(index); u.Work = -1;
        var took = new List<string>();
        foreach (string item in cache.Loot)
            if (u.M.Free >= Items.Get(item).Slots) { u.M.Carry.Add(item); took.Add(Items.Get(item).Name); }
        Log.Add($"{u.Name} {(strip ? "strips" : "goes through")} the {cache.Name.ToLower()}: {(took.Count > 0 ? string.Join(", ", took) : "nothing that can be carried")}.{(cache.Text != "" ? " " + cache.Text : "")}");
        Feed.Add(new Beat(u, kind, u.At, cache.At, true, 0, null, string.Join(", ", took)));
        Spend(u, kind, cache.At);
        return true;
    }

    public bool Patch(Unit u)
    {
        if (Over || u.Ap <= 0 || !u.Ours || u.Robot || !u.M.Breached || u.M.Patches <= 0) return false;
        u.M.Patches--; u.M.Seal = (int)AwayData.Rule("patch_seal");
        Log.Add(AwayData.Line("patched", u.Name));
        Feed.Add(new Beat(u, "patch", u.At, u.At));
        Spend(u, "patch", u.At);
        return true;
    }

    /// <summary>Out by the way they came in. Whoever is down is not left: they go when the last one standing goes.</summary>
    public bool FallBack(Unit u)
    {
        if (Over || !u.Ours || !u.Active || !Def.Exits.Contains(u.At)) return false;
        u.Gone = true; u.Ap = 0;
        Log.Add($"{u.Name} falls back to the lift.");
        Feed.Add(new Beat(u, "leave", u.At, u.At));
        Check();
        return true;
    }

    void Spend(Unit u, string emote, Vector2I aim) { u.Ap = 0; u.Emote = emote; u.EmoteT = 0.9f; u.Aim = aim; Check(); }

    int Hurt(Unit by, WeaponDef with, Unit target)
    {
        int dmg = Mathf.Max(1, Dice.Between(with.Min, with.Max) - target.Armour);
        target.Hp = Mathf.Max(0, target.Hp - dmg);
        target.Emote = "hit"; target.EmoteT = 0.5f;
        if (target.Ours) { target.M.Hp = target.Hp; if (!target.Robot) Tear(target, dmg); }
        if (target.Hp <= 0) { target.Down = true; if (target.Robot) target.M.Down = true; else if (target.Ours) target.M.Down = true; }
        return dmg;
    }

    /// <summary>A hit on a suit: it may open outright, and it is never as whole as it was.</summary>
    void Tear(Unit u, int dmg)
    {
        bool was = u.M.Breached;
        u.M.Seal = Dice.Chance(u.M.Suit.Breach) ? 0 : Mathf.Max(0, u.M.Seal - dmg * 3);
        if (!was && u.M.Breached) Log.Add(AwayData.Line("breach", u.Name));
    }

    string Fallen(Unit t) => !t.Down ? "" : t.Ours ? " " + AwayData.Line(t.Robot ? "robot_down" : "down", t.Name) : $" {t.Name} is down.";

    void Smash(Vector2I at, Vector2I from)
    {
        foreach (var d in Steps)
            if (Cover.TryGetValue(at + d, out string id) && AwayData.Tier(id).Mitigation > 0 && Away.Cover.Between(new Dictionary<Vector2I, string> { [at + d] = id }, at, from).Mitigation > 0)
            { Cover.Remove(at + d); Broken.Add(at + d); Feed.Add(new Beat(null, "smash", at + d, at + d)); Log.Add("What they were behind is matchwood."); }
    }

    /// <summary>Our side has done what it means to: theirs moves, the air is counted, and the next round begins.</summary>
    public void EndTurn()
    {
        if (Over) return;
        SkirmishBot.Foes(this);
        if (Over) return;
        Air();
        Round++;
        foreach (var u in Units.Where(u => u.Active)) u.Ap = u.Ours ? Ap : 0;
        Check();
    }

    void Air()
    {
        if (!Room.Foul) return;
        foreach (var u in Ours.Where(u => !u.Robot))
        {
            float drain = AwayData.Rule("round_o2") + (u.M.Breached ? AwayData.Rule("leak_o2") : 0f);
            u.M.O2 = Mathf.Max(0f, u.M.O2 - drain);
            if (u.M.O2 <= 0f && !u.Down) { u.Down = u.M.Down = true; Log.Add(AwayData.Line("no_air", u.Name)); }
        }
    }

    void Check()
    {
        if (Over) return;
        var theirs = Theirs.ToList();
        // enough of them are down: whoever can still walk, goes
        float nerve = Units.Where(u => !u.Ours).Average(u => u.F.Nerve);
        if (theirs.Count > 0 && theirs.Count <= Mathf.FloorToInt(nerve * _foes) && theirs.Any(u => u.Move > 0))
        {
            foreach (var u in theirs.Where(u => u.Move > 0)) { u.Gone = true; Feed.Add(new Beat(u, "leave", u.At, u.At)); }
            Log.Add("The ones still on their feet break and run.");
            theirs = Theirs.ToList();
        }
        if (theirs.Count == 0) Result = "won";
        else if (!Ours.Any()) Result = "driven";
        else if (Def.Goal == "hold" && Round > Def.Rounds) Result = "held";
        if (Over) Log.Add(AwayData.Line("fight_" + Result));
    }
}
