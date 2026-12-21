using System;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase1;
using IronCoffin.Phase2;

namespace IronCoffin.Tests;

/// <summary>Headless smoke checks: `godot --headless --path . -- --smoke`. Exit code 0 = all pass.</summary>
public static class SmokeTests
{
    static int _fail, _pass;

    static void Check(string name, bool ok, string detail = "")
    {
        if (ok) _pass++; else _fail++;
        GD.Print($"[{(ok ? "PASS" : "FAIL")}] {name}{(detail != "" ? "  (" + detail + ")" : "")}");
    }

    static void Run(Action<double> tick, float seconds, Func<bool> until = null)
    {
        const double dt = 1.0 / 30.0;
        for (double t = 0; t < seconds; t += dt)
        {
            tick(dt);
            if (until != null && until()) return;
        }
    }

    public static int Run(Main main)
    {
        GD.Print("=== IRON COFFIN SMOKE TESTS ===");
        try
        {
            CarryMath();
            Layouts();
            Scramble(main);
            Tank(main);
        }
        catch (Exception e)
        {
            Check("no exceptions", false, e.ToString());
        }
        GD.Print($"=== {_pass} passed, {_fail} failed ===");
        return _fail;
    }

    static void CarryMath()
    {
        var inv = new CarryInventory();
        for (int i = 0; i < 6; i++) inv.TryAdd(Items.Get("ration"));
        Check("carry: six small items fill 6 slots", inv.UsedSlots == 6);
        Check("carry: 7th small item rejected", !inv.TryAdd(Items.Get("water")));

        inv = new CarryInventory();
        bool ok = inv.TryAdd(Items.Get("shells")) && inv.TryAdd(Items.Get("coolant")) && inv.TryAdd(Items.Get("tape"));
        Check("carry: large(3)+medium(2)+small(1) = 6", ok && inv.UsedSlots == 6 && inv.FreeSlots == 0);

        inv = new CarryInventory();
        inv.TryAdd(Items.Get("puckcrate")); inv.TryAdd(Items.Get("rifle"));
        Check("carry: medium rejected with only 1 slot free", !inv.TryAdd(Items.Get("battery")) && inv.FreeSlots == 1);
        Check("carry: small still fits the last slot", inv.TryAdd(Items.Get("ammo")) && inv.UsedSlots == 6);

        inv = new CarryInventory();
        inv.TryAdd(Items.Get("traumakit")); inv.TryAdd(Items.Get("radarcoil"));
        Check("carry: two large items = 6, third rejected", inv.UsedSlots == 6 && !inv.TryAdd(Items.Get("shells")));
        Check("carry: slot view maps 6 cells", inv.SlotView().Count(s => s != null) == 6);
        Check("carry: bank empties the bar", inv.TakeAll().Count == 2 && inv.UsedSlots == 0);
    }

    static void Layouts()
    {
        var ship = ShipLayout.Build();
        var decks = new[] { ship };
        Check("ship: all loot on walkable cells", ShipLayout.Loot.All(l => ship.Walkable(l.cell)));
        foreach (var c in CrewRoster.Crewmates())
        {
            var path = Pathfinder.FindPath(decks, GridPos.Of(0, ShipLayout.CrewSpawn(c.Id)), GridPos.Of(0, ShipLayout.HatchSlots[0]));
            Check($"ship: A* path {c.Name} -> hatch", path.Count > 0, $"{path.Count} steps");
        }
        var tank = TankLayout.BuildDecks();
        var from = GridPos.Of(2, TankLayout.ArrivalCells[0]);
        foreach (var s in TankLayout.BuildStations())
            Check($"tank: {s.Name} reachable from Deck 3 hatch",
                s.Access.All(a => tank[s.Deck].Walkable(a) && Pathfinder.FindPath(tank, from, GridPos.Of(s.Deck, a)).Count > 0));
    }

    static void Scramble(Main main)
    {
        main.StartScramble();
        var ship = main.Ship;
        var st = main.State;
        Check("phase 1: timer starts at 60", Mathf.IsEqualApprox(ship.TimeLeft, 60f));

        // movement + wall collision
        var start = st.Commander.Pos;
        ship.DebugMove = new Vector2(0, 1);
        Run(ship.Tick, 1f);
        Check("phase 1: commander moves", st.Commander.Pos.DistanceTo(start) > 0.5f);
        Run(ship.Tick, 3f);
        Check("phase 1: walls block the commander", ship.Grid.Walkable(st.Commander.Cell));
        ship.DebugMove = null;

        // wake two crewmates by walking up to them and pressing [E]
        var okafor = st.Crew.First(c => c.Id == "okafor");
        var reyes = st.Crew.First(c => c.Id == "reyes");
        st.Commander.Pos = okafor.Pos + new Vector2(1, 0);
        ship.Interact();
        Check("phase 1: [E] wakes Okafor", okafor.Status == CrewStatus.Waking);
        st.Commander.Pos = reyes.Pos + new Vector2(0, -1);
        ship.Interact();
        Check("phase 1: [E] wakes Reyes", reyes.Status == CrewStatus.Waking);

        // grab a large item, then bank it at the hatch
        var crate = ship.Loot.First(l => l.Def.Id == "puckcrate");
        st.Commander.Pos = new Vector2(crate.Cell.X, crate.Cell.Y);
        ship.Interact();
        Check("phase 1: picked up Bulk Puck Crate (3 slots)", ship.Carry.UsedSlots == 3);
        st.Commander.Pos = new Vector2(27, 8);
        Run(ship.Tick, 0.1f);
        Check("phase 1: stepping into the hatch banks cargo", ship.Carry.UsedSlots == 0 && st.BankedCount("puckcrate") == 1);

        Run(ship.Tick, 25f, () => okafor.Status == CrewStatus.Boarded && reyes.Status == CrewStatus.Boarded);
        Check("phase 1: woken crew path to the hatch and board", okafor.Status == CrewStatus.Boarded && reyes.Status == CrewStatus.Boarded);

        Run(ship.Tick, 61f, () => main.State.Phase == GamePhase.Tank);
        Check("phase 1: 60s timer expires and hatch seals", ship.Done && ship.TimeLeft <= 0f);
        Check("phase 1 -> phase 2 transition", st.Phase == GamePhase.Tank && main.Tank != null);
        var lost = st.Abandoned.Select(c => c.Id).OrderBy(x => x).ToArray();
        Check("phase 1: sleepers flagged ABANDONED", lost.SequenceEqual(new[] { "brandt", "tanaka", "volkova" }), string.Join(",", lost));
    }

    static void Tank(Main main)
    {
        var t = main.Tank;
        var sim = t.Sim;
        Check("phase 2: boarded crew + commander + 2 Stewards", t.Crew.Count == 5 && t.Crew.Count(c => c.IsSteward) == 2);
        Check("phase 2: Stewards start docked in their bays", sim.Staffed("bay1") && sim.Staffed("bay2"));
        Check("phase 2: banked crate became pucks", sim.Pucks >= 24);

        foreach (var (key, deck) in new[] { (Key.Key1, 0), (Key.Key3, 2), (Key.Key2, 1), (Key.Up, 0), (Key.Down, 1) })
        {
            t._UnhandledInput(new InputEventKey { PhysicalKeycode = key, Pressed = true });
            Check($"phase 2: floor toggle {key} -> deck {deck + 1}", t.CurrentDeck == deck);
        }

        // reactor heat drift (nobody on the reactor)
        sim.Heat = 40f;
        Run(t.Tick, 20f);
        Check("phase 2: unmanned reactor heat climbs", sim.Heat > 48f, $"heat {sim.Heat:0.0}");

        // cross-deck assignment: Deck 3 -> Deck 1 radar
        var okafor = t.Crew.First(c => c.Id == "okafor");
        Check("phase 2: radar blind while unmanned", !sim.RadarOnline);
        Check("phase 2: assign Okafor to radar (deck 3 -> deck 1)", t.Assign(okafor, t.StationById("radar")));
        Run(t.Tick, 40f, () => okafor.OnStation);
        Check("phase 2: Okafor paths via the lift and staffs radar", okafor.OnStation && okafor.Deck == 0 && sim.RadarOnline);

        var reyes = t.Crew.First(c => c.Id == "reyes");
        t.Assign(reyes, t.StationById("reactor"));
        Run(t.Tick, 20f, () => reyes.OnStation);
        float h0 = sim.Heat = 70f;
        Run(t.Tick, 10f);
        Check("phase 2: manned reactor cools", reyes.OnStation && sim.Heat < h0, $"heat {sim.Heat:0.0}");

        Check("phase 2: scope unmanned -> cannot fire", !sim.CanFire && sim.Fire().StartsWith("SCOPE"));
        var steward = t.Crew.First(c => c.IsSteward);
        t.Assign(steward, t.StationById("scope"));
        Run(t.Tick, 40f, () => steward.OnStation);
        Check("phase 2: Steward staffs the scope; gun can fire", steward.OnStation && sim.CanFire);

        float noise = sim.Noise;
        t._UnhandledInput(new InputEventKey { PhysicalKeycode = Key.Space, Pressed = true });
        Run(t.Tick, 8f);
        Check("phase 2: Silent Running cuts power + noise", sim.SilentRunning && sim.Power <= 20f && sim.Noise < noise);
        Check("phase 2: Silent Running blinds radar and guns", !sim.RadarOnline && !sim.CanFire);
        sim.ToggleSilentRunning();
        Check("phase 2: Silent Running toggles back", !sim.SilentRunning);

        t.Mother.NextOrderIn = 0f;
        t.Tick(0.1);
        float comp = sim.Compliance;
        Check("phase 2: M.O.T.H.E.R. prints an order", t.Mother.Pending != null);
        t.Mother.Answer(false);
        Check("phase 2: defying lowers Compliance", sim.Compliance < comp);
        Check("phase 2: abandoned crew harass comms", sim.Log.Any(l => l.Contains("[COMMS")));

        sim.Compliance = 10f;
        Check("phase 2: rogue Stewards refuse the Commander", !t.Assign(t.Crew.Last(), t.StationById("reactor")));
        Check("phase 2: shift clock advances", sim.ShiftClock > 0f || sim.Shift > 0);
    }
}
