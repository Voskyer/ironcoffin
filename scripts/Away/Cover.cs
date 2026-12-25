using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Away;

/// <summary>What a shot is worth before it is fired, line by line, so that the screen can show the same sum the dice are thrown against.</summary>
public readonly record struct Odds(int Aim, int Range, CoverTier Tier, int Mitigated, int Flank, int Hunker, int Final, bool Sight)
{
    public string Sum => !Sight ? "NO LINE OF SIGHT" : $"{Final}%  =  AIM {Aim}{(Range != 0 ? $"  RANGE -{Range}" : "")}{(Mitigated != 0 ? $"  {Tier.Name} -{Mitigated}" : Flank != 0 ? $"  FLANKED +{Flank}" : $"  {Tier.Name}")}{(Hunker != 0 ? $"  HEAD DOWN -{Hunker}" : "")}";
}

/// <summary>Cover in a fight (v0.34). Three tiers and a penalty, each with its number in data/away/kit.json:
/// EXPOSED stops nothing, LIGHT a quarter, HEAVY a half, and whoever is FLANKED (cover beside them, but not between them and the muzzle) is easier to hit than in the open.
/// Pure sums: the dice are thrown elsewhere.</summary>
public static class Cover
{
    static readonly Vector2I[] Sides = { new(1, 0), new(0, 1), new(-1, 0), new(0, -1) };

    /// <summary>The tier that counts for somebody standing at `at` and shot at from `from`: the best cover on a side that faces the muzzle.</summary>
    public static CoverTier Between(IReadOnlyDictionary<Vector2I, string> cover, Vector2I at, Vector2I from)
    {
        var d = from - at;
        var facing = new List<Vector2I>();
        // a side counts when the shot comes in over it: within 45 degrees of that side, so a shot along the diagonal is covered from both
        if (d.X != 0 && Mathf.Abs(d.X) >= Mathf.Abs(d.Y)) facing.Add(new Vector2I(Mathf.Sign(d.X), 0));
        if (d.Y != 0 && Mathf.Abs(d.Y) >= Mathf.Abs(d.X)) facing.Add(new Vector2I(0, Mathf.Sign(d.Y)));
        var best = facing.Select(f => cover.TryGetValue(at + f, out string id) ? AwayData.Tier(id) : null).Where(t => t != null).OrderByDescending(t => t.Mitigation).FirstOrDefault();
        if (best != null) return best;
        return Sides.Any(s => cover.ContainsKey(at + s)) ? AwayData.Tier("flanked") : AwayData.Tier("exposed");
    }

    /// <summary>Percent chance that `gun` fired from `from` hits somebody at `at`. `hunkered` = they spent their turn keeping their head down behind something.</summary>
    public static Odds Shot(WeaponDef gun, Vector2I from, Vector2I at, IReadOnlyDictionary<Vector2I, string> cover, bool hunkered, bool sight = true, int bonus = 0)
    {
        int dist = Distance(from, at);
        if (gun == null || !sight || dist > gun.Range) return new Odds(gun?.Aim ?? 0, 0, AwayData.Tier("exposed"), 0, 0, 0, 0, false);
        int range = gun.Falloff * Mathf.Max(0, dist - gun.Near);
        var tier = gun.Reach ? AwayData.Tier("exposed") : Between(cover, at, from); // at arm's length nothing is in the way
        float kept = Mathf.Max(0f, gun.Aim + bonus - range);
        int mitigated = tier.Mitigation > 0 ? Mathf.RoundToInt(kept * tier.Mitigation / 100f * (1f - gun.Pierce)) : 0;
        int flank = tier.Mitigation < 0 ? -tier.Mitigation : 0;
        int hunker = hunkered && tier.Mitigation > 0 ? (int)AwayData.Rule("hunker_bonus") : 0;
        int final = Mathf.Clamp(Mathf.RoundToInt(kept) - mitigated + flank - hunker, (int)AwayData.Rule("least_chance"), (int)AwayData.Rule("most_chance"));
        return new Odds(gun.Aim + bonus, range, tier, mitigated, flank, hunker, final, true);
    }

    /// <summary>Steps on the grid, diagonals counting one: what a range is measured in.</summary>
    public static int Distance(Vector2I a, Vector2I b) => Mathf.Max(Mathf.Abs(a.X - b.X), Mathf.Abs(a.Y - b.Y));

    /// <summary>Can one cell be seen from another? Walls and tall machines stop it; low cover does not.</summary>
    public static bool Sight(System.Func<Vector2I, bool> blocks, Vector2I a, Vector2I b)
    {
        int dx = Mathf.Abs(b.X - a.X), dy = Mathf.Abs(b.Y - a.Y), sx = a.X < b.X ? 1 : -1, sy = a.Y < b.Y ? 1 : -1, err = dx - dy;
        var c = a;
        while (c != b)
        {
            int e2 = 2 * err;
            if (e2 > -dy) { err -= dy; c.X += sx; }
            if (e2 < dx) { err += dx; c.Y += sy; }
            if (c != b && blocks(c)) return false;
        }
        return true;
    }
}
