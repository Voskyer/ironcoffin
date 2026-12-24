using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>What the replicator is asked for (v0.31). It can lay any taste over a puck: a dish and a drink are set on the science sheet, cost a little every
/// night and lift people, those who love it twice as much, and less each time it is the same again. What goes into the hopper stays in the machine:
/// pucks made from half-cleaned stock leave a taste of their own, and the deeper she is the more of it there is. DRIFT is that taste, 0 to 100.</summary>
public sealed class Galley
{
    public const string Plain = "plain", Water = "water";
    public const float Odd = 25f, Memory = 45f, Craving = 65f;
    readonly TankSim _s;
    public Galley(TankSim s) => _s = s;

    public string Food { get; private set; } = Plain;
    public string Drink { get; private set; } = Water;
    /// <summary>Nights in a row the same thing was served.</summary>
    public int FoodRun { get; private set; }
    public int DrinkRun { get; private set; }
    /// <summary>How foreign the pucks in the hopper are, 0-100.</summary>
    public float Taint { get; private set; }
    /// <summary>Somebody who wants the wrong taste back, or "".</summary>
    public string Craver { get; private set; } = "";

    public static Dish Of(string id) => LabData.Dishes.FirstOrDefault(d => d.Id == id);
    /// <summary>Below the sixth circle (the fourth layer, before there were nine) the machine drifts by itself, a little more with each; higher up only what went into the hopper counts.</summary>
    public float Drift => Mathf.Clamp(Taint + Mathf.Max(0, _s.March.Layer - 6) * 6f, 0f, 100f);
    public string DriftWord => LabData.Line(Drift switch { < Odd => "drift_none", < Memory => "drift_odd", < Craving => "drift_memory", _ => "drift_craving" });

    public void Order(string id)
    {
        if (Of(id) is not { } d) return;
        if (d.Drink) { if (Drink != id) DrinkRun = 0; Drink = id; } else { if (Food != id) FoodRun = 0; Food = id; }
    }

    /// <summary>New pucks into the hopper: the taint is the average of what is in there.</summary>
    public void Take(float pucks, float taint)
    {
        if (pucks <= 0f) return;
        Taint = (Taint * _s.Pucks + taint * pucks) / (_s.Pucks + pucks);
        _s.Pucks += pucks;
        if (taint >= 20f) _s.Story.Flags.Add("puck_foreign");
    }

    /// <summary>For cards: something got into the hopper, or was got out of it.</summary>
    public void Taste(float by) => Taint = Mathf.Clamp(Taint + by, 0f, 100f);

    /// <summary>Boil the machine out: a quarter of the pucks and 5 coolant, and it tastes of nothing again.</summary>
    public string NoFlush => Taint < 1f ? LabData.Line("flush_clean") : _s.Coolant < 5f ? LabData.Line("flush_dry") : "";
    public bool Flush()
    {
        if (NoFlush != "") return false;
        _s.Pucks = Mathf.Floor(_s.Pucks * 0.75f); _s.Coolant -= 5f;
        Taint = 0f; Craver = "";
        _s.Story.Flags.ExceptWith(new[] { "puck_drift", "puck_craving" });
        _s.Story.Flags.Add("puck_flushed");
        _s.Say(LabData.Line("flushed"));
        return true;
    }

    /// <summary>What one more night of it is worth to somebody: a favourite counts twice, the third night running a third of the first.</summary>
    public static float Lift(Dish d, CrewMember c, int run) => d.Stress * (d.Favourite.Contains(c.Id) ? 2f : 1f) / (1 + run);

    /// <summary>Lights out: serve, and let the drift do what it does. With plain pucks and a clean machine nothing here rolls or changes anything.</summary>
    public void Night()
    {
        if (!_s.Lab.Open) return;
        FoodRun = Serve(Of(Food), FoodRun); DrinkRun = Serve(Of(Drink), DrinkRun);
        if (Drift >= Odd) _s.Story.Flags.Add("puck_drift"); else _s.Story.Flags.Remove("puck_drift");
        if (Craver != "" && (Drift < Craving || _s.Living.All(c => c.Id != Craver))) { Craver = ""; _s.Story.Flags.Remove("puck_craving"); }
        if (Drift < Odd || _s.Pucks < 1f) return;
        var eaters = _s.Living.Where(c => !c.IsCommander && c.Food != Share.None).ToList();
        if (eaters.Count == 0) return;
        if (Drift >= Memory && _s.Roll() < 0.35f)
        {
            var c = eaters[(int)(_s.Roll() * eaters.Count) % eaters.Count];
            TankSim.Mood(c, stress: 5f);
            _s.Say(_s.Fill(LabData.Line("memory"), c));
            _s.Story.Flags.Add("puck_memory");
        }
        if (Drift >= Craving && Craver == "")
        {
            Craver = eaters.OrderByDescending(c => c.Stress).First().Id;
            _s.Story.Flags.Add("puck_craving");
        }
        if (_s.Living.FirstOrDefault(c => c.Id == Craver) is { } hooked)
        {
            TankSim.Mood(hooked, stress: 4f, resentment: 2f);
            if (_s.Pucks >= 1f) _s.Pucks -= 1f;
            _s.Say(_s.Fill(LabData.Line("craving"), hooked));
        }
    }

    int Serve(Dish d, int run)
    {
        if (d == null || d.Stress == 0f) return 0;
        if (_s.SilentRunning || _s.Pucks < d.Pucks || _s.Water < d.Water + 2f) { _s.Say(LabData.Line("not_served").Replace("%NAME%", d.Name)); return run; }
        _s.Pucks -= d.Pucks; _s.Water -= d.Water;
        bool off = Drift >= Odd;
        foreach (var c in _s.Living.Where(c => c.Food != Share.None)) TankSim.Mood(c, stress: -Lift(d, c, run) * (off ? 0.5f : 1f));
        _s.Say(_s.Fill(off ? d.Drifted : d.Line));
        _s.Overnight.Add(off ? "drift" : "menu");
        return run + 1;
    }

    public Dict Capture() => new() { ["food"] = Food, ["drink"] = Drink, ["food_run"] = FoodRun, ["drink_run"] = DrinkRun, ["taint"] = Taint, ["craver"] = Craver };
    public void Restore(Dict d)
    {
        Food = Of(Sv.S(d, "food")) is { Drink: false } f ? f.Id : Plain; Drink = Of(Sv.S(d, "drink")) is { Drink: true } w ? w.Id : Water;
        FoodRun = Sv.I(d, "food_run"); DrinkRun = Sv.I(d, "drink_run"); Taint = Sv.F(d, "taint"); Craver = Sv.S(d, "craver");
    }
}
