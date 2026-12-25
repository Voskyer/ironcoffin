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
    /// <summary>`-- --smoke` on the command line. The run starts at the main menu like a player's does.</summary>
    public static readonly bool Requested = OS.GetCmdlineUserArgs().Contains("--smoke");
    /// <summary>Set by MenuTests once NEW RUN has been pressed on the real menu.</summary>
    public static bool CameFromMenu;

    internal static void Check(string name, bool ok, string detail = "")
    {
        if (ok) _pass++; else _fail++;
        GD.Print($"[{(ok ? "PASS" : "FAIL")}] {name}{(detail != "" ? "  (" + detail + ")" : "")}");
    }

    internal static void Step(Action<double> tick, float seconds, Func<bool> until = null)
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
        TankSim.FixedSeed = 1337; // the same dice every run
        CargoLift.StartsMended = true; // most checks are about what lies outside; LiftTests has the broken one
        var parts = new (string name, Action run)[]
        {
            ("data", DataTests.Run), ("layout", LayoutTests.Run), ("plates", PlateTests.Run), ("overhaul", OverhaulTests.Run), ("titan", TitanTests.Pure), ("hull", HullTests.Pure),
            ("polish", PolishTests.Pure), ("route", RouteTests.Run), ("roadmap", MapTests.Run), ("ground", GroundTests.Run), ("campaign", CampaignTests.Pure), ("holo", HoloTests.Pure), ("gait", GaitTests.Pure), ("crew", CrewAnimTests.Pure), ("looks", LookTests.Pure),
            ("stewards", StewardAnimTests.Pure), ("story", StoryTests.Run), ("duty", DutyTests.Pure), ("week", DutyTests.Week), ("minds", StewardMindTests.Run),
            ("rooms", RoomTests.Pure), ("quests", DoorTests.Pure), ("sights", SightTests.Run), ("sonar", SonarTests.Pure), ("dread", DreadTests.Run), ("mercy", MercyTests.Pure), ("wreck", MercyLootTests.Pure), ("threads", ThreadTests.Run), ("descent", DescentTests.Run), ("hel", HelTests.Run), ("circles", CircleTests.Run), ("floor", FloorTests.Run), ("lab", LabTests.Run), ("rig", RigTests.Run), ("dark", DarkTests.Run), ("ward", WardTests.Run), ("away", AwayTests.Run), ("supply", SupplyTests.Run), ("hooks", HookTests.Run), ("breaks", DataBreakTests.Run), ("lift", LiftTests.Pure), ("cage", CrewLiftTests.Pure), ("launch", () => InfraTests.Launch(main)), ("ship", () => { CarryMath(); Layouts(); Scramble(main); TankSmokeTests.Run(main); }), ("opening", () => TitanTests.Opening(main)),
            ("doors", () => RoomTests.Run(main)), ("mission", () => MissionTests.Run(main)), ("walking", () => GaitTests.Run(main)), ("mission1", () => CampaignTests.Run(main)), ("rescue", () => MercyTests.Run(main)), ("travel", () => TravelTests.Run(main)), ("crewlift", () => CrewLiftTests.Run(main)), ("jobs", () => JobTests.Run(main)), ("liftrun", () => LiftTests.Run(main)), ("sonarrun", () => SonarTests.Run(main)), ("hush", () => SonarTests.Hush(main)), ("labrun", () => LabSceneTests.Run(main)), ("awayrun", () => AwaySceneTests.Run(main)), ("darkrun", () => DarkRunTests.Run(main)), ("cap20", () => CapTests.Run(main)), ("saves", () => SaveSoakTests.Run(main)), ("soak", () => Soak.SoakRun.Smoke(main)),
        };
        // `--only=route,campaign` runs those parts alone, for working on one thing; the whole list is what counts
        string only = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--only="))?["--only=".Length..];
        foreach (var (name, run) in parts)
        {
            if (only != null && !only.Split(',').Contains(name)) continue;
            try { run(); }
            catch (Exception e) { Check($"no exceptions in '{name}'", false, e.ToString()); }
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
        foreach (var s in TankLayout.BuildStations().Where(s => !Rooms.Is(s.Deck))) // the cargo lift is behind a locked door: RoomTests and LiftTests walk there
            Check($"tank: {s.Name} reachable from Deck 3 hatch",
                s.Access.All(a => tank[s.Deck].Walkable(a) && Pathfinder.FindPath(tank, from, GridPos.Of(s.Deck, a)).Count > 0));
    }

    static void Scramble(Main main)
    {
        main.StartScramble();
        var ship = main.Ship;
        var st = main.State;
        Check("phase 1: timer starts at 90", Mathf.IsEqualApprox(ship.TimeLeft, 90f));

        // movement + wall collision
        var start = st.Commander.Pos;
        ship.DebugMove = new Vector2(0, 1);
        Step(ship.Tick, 1f);
        Check("phase 1: commander moves", st.Commander.Pos.DistanceTo(start) > 0.5f);
        Step(ship.Tick, 3f);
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
        Step(ship.Tick, 0.1f);
        Check("phase 1: stepping into the hatch banks cargo", ship.Carry.UsedSlots == 0 && st.BankedCount("puckcrate") == 1);

        Step(ship.Tick, 25f, () => okafor.Status == CrewStatus.Boarded && reyes.Status == CrewStatus.Boarded);
        Check("phase 1: woken crew path to the hatch and board", okafor.Status == CrewStatus.Boarded && reyes.Status == CrewStatus.Boarded);

        float used = ship.TimeLeft;
        Step(ship.Tick, Mathf.Max(0f, used - 25f));
        Check("phase 1: the hatch is still open after 60 seconds (90 on the clock)", !ship.Done && main.State.Phase == GamePhase.Scramble && ship.TimeLeft is > 20f and < 30f && ShipScene.Duration == 90f, $"{used} -> {ship.TimeLeft}");
        Step(ship.Tick, 31f, () => main.State.Phase == GamePhase.Tank);
        Check("phase 1: 90s timer expires and hatch seals", ship.Done && ship.TimeLeft <= 0f);
        Check("phase 1 -> phase 2 transition", st.Phase == GamePhase.Tank && main.Tank != null);
        var lost = st.Abandoned.Select(c => c.Id).OrderBy(x => x).ToArray();
        Check("phase 1: sleepers flagged ABANDONED", lost.SequenceEqual(new[] { "ashdown", "brandt", "kessler", "novak", "pereira", "rook", "tanaka", "volkova" }), string.Join(",", lost));
    }
}
