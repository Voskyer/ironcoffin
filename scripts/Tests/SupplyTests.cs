using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>Smoke part `supply` (v0.33): what comes in for 11, 15 and 20 mouths. Eleven are fed exactly as before; more than that are fed worse, and are fed.</summary>
public static class SupplyTests
{
    const string On = "bone_yard";
    /// <summary>The galley's book for so many people over five missions of four days: a drop each, one search and one pump at a halt, the kitchen manned
    /// two watches a day, everybody on a normal plate. The real rules do the sums; nobody walks anywhere.</summary>
    static (float low, int cuts, float health, float left) Ledger(int people)
    {
        var s = Hull(people);
        s.Rations = s.Water = people * 2f; s.Pucks = 6f;
        float low = 99f; int cuts = 0;
        for (int m = 0; m < 5; m++)
        {
            Effects.Apply(s, Supply.For(s, RouteData.Mission(On).D("accept")));
            for (int d = 0; d < 4; d++)
            {
                if (d == 1) Effects.Apply(s, Supply.For(s, Service("search")));
                if (d == 2) Effects.Apply(s, Supply.For(s, Service("fill")));
                for (int w = 0; w < 2 && s.Rations < Supply.Table(s) * 4f; w++) { float fed = Mathf.Floor(Supply.Hopper(s)); s.Pucks -= fed; s.Rations += 2f * fed; s.Water += fed; }
                if (s.Rations < s.FoodIssue - 0.01f || s.Water < s.WaterIssue - 0.01f) cuts++;
                foreach (var h in s.Living) h.Resentment = 0f; // no thefts: this is about the sums
                s.CloseDay();
                low = Mathf.Min(low, Food() / Mathf.Max(1f, s.FoodIssue));
            }
        }
        return (low, cuts, s.Living.Min(h => h.Health), Food() / s.FoodIssue);
        float Food() => s.Rations + 2f * s.Pucks; // a puck is two plates that nobody has cooked yet
    }

    static Godot.Collections.Dictionary Service(string id) => RouteData.Services.First(x => x.Id == id).Option.Effects;

    static TankSim Hull(int people)
    {
        CrewRoster.More = people > 11 ? () => CapTests.Strangers().Take(people - 11) : null;
        try { return DescentTests.At(On); } finally { CrewRoster.More = null; }
    }

    public static void Run()
    {
        var drop = RouteData.Mission(On).D("accept");
        var eleven = Hull(11);
        Check("supply: eleven get what is written, to the crate (Days 1 to 10 and everything measured so far stand)", eleven.Living.Count() == 11 && Supply.Factor(eleven) == 1f && Supply.For(eleven, drop) == drop && Supply.Hopper(eleven) == 1f && Supply.Table(eleven) == 11f);
        var few = Hull(11); foreach (var h in few.Humans.Where(h => !h.IsCommander).Take(4)) h.Health = 0f;
        Check("supply: fewer than eleven are not punished for it", Supply.Factor(few) == 1f && Supply.Table(few) == 7f);
        float each = 99f; bool less = true, more = true; float total = 0f;
        for (int n = 11; n <= 20; n++) { float f = Supply.Factor(n), head = f / n; less &= head < each; more &= f > total; (each, total) = (head, f); }
        Check("supply: every mouth more brings more in all, and a little less a head", less && more && Supply.Factor(20) / 20f * 11f is > 0.9f and < 0.97f, $"x{Supply.Factor(15):0.00} for 15, x{Supply.Factor(20):0.00} for 20");
        var twenty = Hull(20);
        var got = Supply.For(twenty, drop);
        Check("supply: only food, water and pucks grow, not shells or plate", Sv.F(got, "rations") > Sv.F(drop, "rations") && Sv.F(got, "water") > Sv.F(drop, "water") && Sv.F(got, "pucks") > Sv.F(drop, "pucks") && Sv.F(got, "shells") == Sv.F(drop, "shells") && Sv.F(got, "hull") == Sv.F(drop, "hull"), $"{Sv.F(drop, "rations")}/{Sv.F(drop, "water")}/{Sv.F(drop, "pucks")} -> {Sv.F(got, "rations")}/{Sv.F(got, "water")}/{Sv.F(got, "pucks")}");
        Check("supply: the galley runs the second hopper for a full hull, never on pucks it has not got", Supply.Hopper(twenty) == 2f && Hopper(1f) == 1f && Hopper(0f) == 0f);
        float Hopper(float pucks) { twenty.Pucks = pucks; return Supply.Hopper(twenty); }

        var search = RouteData.Services.First(x => x.Id == "search").Option;
        var trade = RouteData.Services.First(x => x.Id == "trade_water").Option;
        string hint = Supply.Hint(twenty, search.Effects, search.Hint);
        Check("supply: the small print at a halt says the figure that is really given, and a swap stays a swap", hint.StartsWith($"+{Sv.F(Supply.For(twenty, search.Effects), "rations"):0} rations") && hint != search.Hint && Supply.Hint(eleven, search.Effects, search.Hint) == search.Hint && Supply.For(twenty, trade.Effects) == trade.Effects, hint);
        var pumped = Hull(20); float water = pumped.Water;
        var card = pumped.HaltCard(new RouteNode(0, 0, 0, 0f, 0f, "THE PUMP", RouteData.Halts.First(h => h.Services.Contains("fill")).Id), new());
        var fill = card.Options.First(o => o.Label == pumped.Fill(RouteData.Services.First(x => x.Id == "fill").Option.Label));
        fill.Apply();
        Check("supply: the real halt card gives it", fill.Hint.Contains($"+{pumped.Water - water:0} water") && pumped.Water - water > Sv.F(Service("fill"), "water"), fill.Hint);

        var guests = Hull(11); guests.Story.Flags.Add("stow_here");
        float open = Supply.Mouths(guests); guests.Story.Flags.Add("stow_hidden");
        Check("supply: whoever is taken in counts at the table; whoever is hidden does not, and nobody packs for them", open == 13f && Supply.Mouths(guests) == 11f, $"{open} / {Supply.Mouths(guests)}");
        Check("supply: the crew are told that the drop was packed for more, and not for enough", twenty.Log.Any(l => l.Contains("something for 20")) && !eleven.Log.Any(l => l.Contains("DROP COUNTED")));

        Shelves(drop);

        var (a, b, c) = (Ledger(11), Ledger(15), Ledger(20));
        string sums = $"days of food left at the worst / at the end, days cut: 11: {a.low:0.0}/{a.left:0.0}, {a.cuts}   15: {b.low:0.0}/{b.left:0.0}, {b.cuts}   20: {c.low:0.0}/{c.left:0.0}, {c.cuts}";
        GD.Print("  " + sums);
        Check("supply: on paper nobody starves at 11, 15 or 20 on ordinary plates, and the bigger the crew the thinner it gets", a.cuts == 0 && b.cuts <= 2 && c.cuts <= 5 && a.health > 60f && b.health > 60f && c.health > 60f && a.left > b.left && b.left > c.left, sums);
    }

    /// <summary>v0.35: from Circle III down full shelves take less, bare ones are sent more, and nothing of it is felt in the first ten days.</summary>
    static void Shelves(Godot.Collections.Dictionary drop)
    {
        TankSim With(int people, float days, int day = 20)
        {
            var s = Hull(people);
            s.Day = day; s.Rations = s.Water = days * people; s.Pucks = 0f; s.Ammo = 10f; s.Fuel = 1f; s.Coolant = 20f;
            return s;
        }
        float Got(TankSim s, string k) => Sv.F(Supply.For(s, drop), k);
        var bad = new System.Collections.Generic.List<string>();
        foreach (int n in new[] { 11, 15, 20 })
        {
            float full = Got(With(n, 12f), "rations"), some = Got(With(n, 5f), "rations"), bare = Got(With(n, 1f), "rations");
            if (!(full < some && some < bare && full >= 1f)) bad.Add($"{n}: food {full}/{some}/{bare}");
            if (!(Got(With(n, 12f), "water") < Got(With(n, 3f), "water") && Got(With(n, 3f), "water") < Got(With(n, 1f), "water"))) bad.Add($"{n}: water");
            if (!Supply.Left(With(n, 12f), drop) || Supply.Left(With(n, 1f), drop)) bad.Add($"{n}: left on the ground");
        }
        Check("supply: down below a full shelf takes a part of a drop and a bare one is sent more, for 11, 15 and 20", bad.Count == 0, string.Join("; ", bad));
        var early = With(11, 30f, 10);
        var shelf = RouteData.Mission("relay_mast").D("accept");
        var above = DescentTests.At("relay_mast"); above.Day = 30; above.Rations = above.Water = 500f;
        Check("supply: on Days 1 to 10, and above Circle III on any day, everything written is given however full the shelves are (lock 45)", Supply.For(early, drop) == drop && Supply.For(above, shelf) == shelf);
        var racks = With(11, 5f); racks.Ammo = racks.Fuel = racks.Coolant = 400f;
        var given = Supply.For(racks, drop);
        Check("supply: full racks of ammo, fuel and coolant take less too, and shells and plate are never cut", Sv.F(given, "ammo") < Sv.F(drop, "ammo") && Sv.F(given, "fuel") < Sv.F(drop, "fuel") && Sv.F(given, "coolant") < Sv.F(drop, "coolant") && Sv.F(given, "shells") == Sv.F(drop, "shells") && Sv.F(given, "hull") == Sv.F(drop, "hull"));
        var salvage = RouteData.Services.First(x => x.Id == "salvage").Option;
        var recast = RouteData.Services.First(x => x.Id == "recast").Option;
        string said = Supply.Hint(racks, salvage.Effects, salvage.Hint);
        Check("supply: the small print at a halt follows, and a swap stays as written on full shelves", said.Contains($"+{Sv.F(Supply.For(racks, salvage.Effects), "ammo"):0} ammo") && said != salvage.Hint && Supply.For(racks, recast.Effects) == recast.Effects, said);
        var loaf = With(20, 5f); loaf.Story.Flags.Add("rig_spawn");
        float grows = loaf.Lab.Crop; loaf.Rations = 20 * 30f;
        Check("supply: the loaf feeds a hull that needs it, and is left growing while the shelves are full", grows >= 9f && loaf.Lab.Crop == 0f, $"{grows} / {loaf.Lab.Crop}");
        var loader = With(11, 5f); loader.StaffCount = id => id == "magazine" ? 1 : 0;
        float Packed(float ammo) { (loader.Ammo, loader.Shells, loader.PackedDay, loader.Threat.Active, loader.ContactChance) = (ammo, 0f, 0, false, 0f); loader.ResolveWatch(); return loader.Shells; }
        Check("supply: a loader packs one shell from a thin rack and three from a deep one", Packed(20f) == 1f && Packed(GunTable.Stores("ammo_deep")) == GunTable.Stores("packed_when_deep"), $"{Packed(20f)} / {Packed(60f)}");
    }
}
