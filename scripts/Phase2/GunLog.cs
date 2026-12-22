using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>One use of one weapon. Chance is what the dice were given (1 = certain, no dice). Range is before and after; -1 after = gone.</summary>
public sealed record Shot(int Day, int Watch, string Weapon, float Chance, bool Hit, float Shells, float Ammo, float Noise, float From, float To, string Result)
{
    public bool Kill => To < 0f;
    public string Cost => string.Join(", ", new[] { Shells > 0f ? $"{Shells:0} shell{(Shells > 1f ? "s" : "")}" : "", Ammo > 0f ? $"{Ammo:0} ammo" : "", $"noise +{Noise:0}" }.Where(s => s != ""));
    public string Range => From < 0f ? "range unknown" : Kill ? $"range {From:0}, gone" : $"range {From:0} to {To:0}";
    public string Odds => Chance >= 1f ? "certain" : $"{Chance * 100f:0}%";
    /// <summary>The line under the outcome of a card.</summary>
    public string AfterAction => $"AFTER ACTION  {GunTable.Name(Weapon)}: {Result} at {Odds}. {Cost}. {char.ToUpper(Range[0])}{Range[1..]}.";
}

/// <summary>What one weapon has done over the whole run.</summary>
public sealed class GunTally
{
    public int Shots, Hits, Kills;
    /// <summary>The hits the odds promised: the sum of every chance. Compare with Hits to see luck, not skill.</summary>
    public float Promised;
    public float Shells, Ammo, Noise;
    public string Actual => Shots == 0 ? "-" : $"{100f * Hits / Shots:0}%";
    public string Expected => Shots == 0 ? "-" : $"{100f * Promised / Shots:0}%";
    public string PerKill => Kills == 0 ? "-" : Shells > 0f ? $"{Shells / Kills:0.0} SHELLS" : $"{Ammo / Kills:0.0} AMMO";
}

/// <summary>The gunnery log: the last shots one by one, and totals per weapon since the run began. Kept in the save.</summary>
public sealed class GunLog
{
    public const int Keep = 40;
    /// <summary>Newest last.</summary>
    public readonly List<Shot> Shots = new();
    readonly Dictionary<string, GunTally> _totals = new();
    /// <summary>The shot fired by the option just picked, if any (cleared before every pick).</summary>
    public Shot Latest;

    public GunTally Of(string weapon) => _totals.TryGetValue(weapon, out var t) ? t : _totals[weapon] = new GunTally();

    public void Add(Shot s)
    {
        Latest = s;
        Shots.Add(s);
        if (Shots.Count > Keep) Shots.RemoveAt(0);
        var t = Of(s.Weapon);
        t.Shots++; t.Promised += s.Chance; t.Shells += s.Shells; t.Ammo += s.Ammo; t.Noise += s.Noise;
        if (s.Hit) t.Hits++;
        if (s.Kill) t.Kills++;
    }

    public Dict Capture()
    {
        var totals = new Dict();
        foreach (var (id, _) in GunTable.Weapons)
            if (_totals.TryGetValue(id, out var t) && t.Shots > 0)
                totals[id] = new Dict { ["shots"] = t.Shots, ["hits"] = t.Hits, ["kills"] = t.Kills, ["promised"] = t.Promised, ["shells"] = t.Shells, ["ammo"] = t.Ammo, ["noise"] = t.Noise };
        return new Dict
        {
            ["totals"] = totals,
            ["shots"] = new Godot.Collections.Array(Shots.Select(s => (Variant)new Dict
            {
                ["day"] = s.Day, ["watch"] = s.Watch, ["weapon"] = s.Weapon, ["chance"] = s.Chance, ["hit"] = s.Hit, ["shells"] = s.Shells,
                ["ammo"] = s.Ammo, ["noise"] = s.Noise, ["from"] = s.From, ["to"] = s.To, ["result"] = s.Result,
            })),
        };
    }

    public void Restore(Dict d)
    {
        Shots.Clear(); _totals.Clear(); Latest = null;
        foreach (var s in DataFile.Objects(d, "shots"))
            Shots.Add(new Shot(Sv.I(s, "day"), Sv.I(s, "watch"), Sv.S(s, "weapon"), Sv.F(s, "chance"), Sv.B(s, "hit"), Sv.F(s, "shells"), Sv.F(s, "ammo"), Sv.F(s, "noise"), Sv.F(s, "from"), Sv.F(s, "to"), Sv.S(s, "result")));
        foreach (var (id, v) in Sv.D(d, "totals"))
        {
            var t = v.AsGodotDictionary();
            _totals[id.AsString()] = new GunTally { Shots = Sv.I(t, "shots"), Hits = Sv.I(t, "hits"), Kills = Sv.I(t, "kills"), Promised = Sv.F(t, "promised"), Shells = Sv.F(t, "shells"), Ammo = Sv.F(t, "ammo"), Noise = Sv.F(t, "noise") };
        }
    }
}
