using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>One room behind a sealed door, as built: its plan, what stands on each cell, what is bolted to its two tall walls and how it is lit.
/// 'o' = a machine on one cell, 'O' = one of the big ones on two by two (drawn from its front cell), '~' = standing water, 'B' = a bed one by two (drawn from its foot, the lower cell).</summary>
public sealed class RoomPlan
{
    public string Door;
    public string[] Rows;
    public string BackWall, LeftWall;
    public string[] Floor;
    /// <summary>The gap in the kerb that leads back to the door.</summary>
    public Vector2I Exit;
    /// <summary>What the lamps make of everything in here.</summary>
    public Color Light = Colors.White;
    /// <summary>Pools of light: cell, colour, radius in pixels.</summary>
    public (Vector2 at, string colour, float radius)[] Lamps = System.Array.Empty<(Vector2, string, float)>();
    public Dictionary<Vector2I, string> Props = new();
}

/// <summary>The nine rooms. The same rules as the decks: no plain rectangles (each has the hull's chamfer at its far corner), no clone blocks
/// (every cell is chosen, LayoutTests checks), tall fixtures on the far walls, a kerb on the near ones.</summary>
public static class RoomPlans
{
    static readonly string[] Steel = { "bolted", "plain", "tread", "plain", "bolted", "oil" }, Work = { "tread", "grate", "bolted", "tread", "rust", "grate_amber", "oil" },
        Carpet = { "carpet" }, Ward = { "tread_plain", "plain", "tread_plain", "drain", "plain" }, Quarters = { "plain", "tread_plain", "olive", "plain", "tread_scuffed" };

    public static readonly RoomPlan[] All =
    {
        Room("1a", new(6, 8), Steel, "RJJUTFVCRR", "RRRHTLGSRR", new(1.24f, 1.20f, 1.12f), new[]
        {
            "   #######",
            "  ##ooo..#",
            " ##......#",
            "##..OO...#",
            "#o..OO..o#",
            "#o......o#",
            "#...ooo..#",
            "#o.......#",
            "######.###",
        }, "4,1 cab_crt room_firecontrol cab_gauges | 5,4 room_computer | 1,4 room_trainer | 8,4 shell_stack | 1,5 cab_cable | 8,5 cab_rounds | 4,6 room_plot room_director mess_manuals | 1,7 tapes",
            (new(5.4f, 5.2f), "f2c45a", 70f), (new(5f, 2f), "3fa356", 44f)),

        Room("1b", new(9, 4), Ward, "RVMZQPMYPR", "RRJXWMZR", new(1.05f, 1.20f, 1.12f), new[]
        {
            "  ########",
            " ##o.oo.##",
            "##.......#",
            "#o..o....#",
            "#o........",
            "#...oo...#",
            "##o....o.#",
            " #########",
        }, "3,1 room_pod | 5,1 mask_locker cab_med | 1,3 rack_hazmat | 4,3 room_lung | 1,4 room_gas | 4,5 room_stretcher cot_tools | 2,6 room_coat | 7,6 room_decon",
            (new(4f, 4f), "8be08a", 60f), (new(7f, 2f), "a52522", 40f)),

        Room("1c", new(8, 5), Work, "RJSQ3HS4R", "RRH4E3SRR", new(1.26f, 1.13f, 1.00f), new[]
        {
            "  #######",
            " ##ooooo#",
            "##......#",
            "#o.OO...#",
            "#..OO..o#",
            "#o.......",
            "#..o..o.#",
            "##......#",
            " ########",
        }, "3,1 room_shellbox room_shellcage room_shellrack room_fuzes room_chainwinch | 1,3 room_charges | 4,4 room_shaft | 7,4 room_junction | 1,5 room_shellcrates | 3,6 room_greatshell | 6,6 shell_trolley",
            (new(3.6f, 2.2f), "d9952e", 60f), (new(6f, 5f), "a86a1c", 50f)),

        Room("2a", new(6, 10), Quarters, "RMLPALHPLAPR", "RRPLHAPLRHR", new(0.96f, 1.03f, 1.20f), new[]
        {
            "  ##########",
            " ##B.BB.BBo#",
            "##oB.BB.BB.#",
            "#..........#",
            "#B..BB.BB..#",
            "#B..BB.BB.o#",
            "#..........#",
            "#B..BB..BB.#",
            "#B.oBB..BB.#",
            "##........o#",
            " #####.#####",
        }, "2,2 room_lockers room_double_a | 5,2 room_double_b room_double_c | 8,2 room_double_d room_double_e | 10,1 room_kitshelf | 1,5 room_bed_a | 4,5 room_bed_b room_bed_c | 7,5 room_bed_d room_bed_e "
            + "| 10,5 room_washstand | 1,8 room_bed_f | 3,8 room_bench | 4,8 room_bed_g room_bed_h | 8,8 room_bed_i room_bed_j | 10,9 room_footlocker",
            (new(3.2f, 8.8f), "f2c45a", 74f), (new(6.4f, 3.2f), "46586a", 60f)),

        Room("2b", new(9, 5), Carpet, "RMATKATQAR", "RRTAPATAR", new(1.32f, 1.15f, 0.98f), new[]
        {
            "  ########",
            " ##o.oo.o#",
            "##oo.....#",
            "#.oooo..o#",
            "#.....o..#",
            "#o........",
            "#o..oo...#",
            "##.......#",
            " #########",
        }, "3,1 room_stove | 5,1 room_piano table_lamp | 8,1 room_drinks | 2,2 cab_lamp room_chair | 6,4 room_chair_c | 2,3 room_chair_b room_laid room_laid_c room_laid_b | 8,3 tapes | 1,5 couch | 1,6 table_cards | 4,6 table_lamp_b table_cards_b",
            (new(3.4f, 1.8f), "d9952e", 64f), (new(4.4f, 4.2f), "f2c45a", 70f), (new(5f, 7f), "f2c45a", 40f)),

        Room("3a", new(7, 8), Work, "RHVUEVUGVRR", "RREVUVEVR", new(0.95f, 1.16f, 1.05f), new[]
        {
            "  #########",
            " ##oo..oo##",
            "##........#",
            "#~~~.~~~~.#",
            "#~o~.~~o~.#",
            "#~~~.~~~~.#",
            "#o........#",
            "##..o.....#",
            " ######.###",
        }, "3,1 cab_valves room_floodpump | 7,1 coolant_pipes cab_gauges | 2,4 room_engine | 7,4 room_barrels | 1,6 room_diver | 4,7 cylinders",
            (new(2f, 6.4f), "f2c45a", 52f), (new(8.6f, 2.4f), "3fa356", 46f)),

        Room("3b", new(11, 6), Work, "RSHUGHPVHUGR", "RRHEUHGUHR", new(1.29f, 1.10f, 0.90f), new[]
        {
            "  ##########",
            " ##oo.oo.oo#",
            "##.........#",
            "#..OO..OO..#",
            "#..OO..OO..#",
            "#o.........#",
            "#....oo.....",
            "#o........o#",
            "##.........#",
            " ###########",
        }, "3,1 room_piston room_gear | 6,1 cab_conduit room_piston_b | 9,1 room_gear_b cab_vent | 4,4 room_hip | 8,4 room_hip_b | 1,5 cab_hose | 5,6 tool_cart cab_tools | 1,7 cylinders | 10,7 crate_steel",
            (new(6f, 5f), "d9952e", 90f)),

        Room("3c", new(9, 5), Work, "RAJLHDELJR", "RRLEJLHJR", new(1.20f, 1.12f, 1.05f), new[]
        {
            "  ########",
            " ##o.OO.o#",
            "##...OO..#",
            "#o...oo..#",
            "#...o....#",
            "#o........",
            "#o...o...#",
            "##......o#",
            " #########",
        }, "3,1 cab_tools | 6,2 room_yarddoor | 8,1 room_winch | 1,3 room_weldcart | 4,4 room_nameplates | 5,3 crate_rust room_crates | 1,5 room_bedroll | 1,6 room_bedroll_b | 5,6 cable_drum | 8,7 bollard",
            (new(2f, 4f), "f2c45a", 56f), (new(6.4f, 3.6f), "a52522", 60f)),

        // the cargo lock: the only way out of the hull (CargoLift.cs, TankOuting.cs). The row from the gap in the kerb to the plate stays clear.
        Room(CargoLift.Door, new(9, 4), Work, "RRAXEUHGIJ", "RQHVEGPR", new(1.02f, 1.10f, 1.22f), new[]
        {
            "  ########",
            " ##oo..oo#",
            "##.......#",
            "#...OO...#",
            "#o..OO....",
            "#o.......#",
            "##..o..o.#",
            " #########",
        }, "3,1 room_bootrack room_hookscale | 7,1 room_wardrobe room_relay | 5,4 cargo_lift | 1,4 room_heater | 1,5 cab_tools | 4,6 room_kit | 7,6 crate_steel",
            (new(5f, 4.4f), "d9952e", 84f), (new(1.8f, 4.6f), "f2c45a", 40f)),
    };

    static RoomPlan Room(string door, Vector2I exit, string[] floor, string back, string left, Color light, string[] rows, string props, params (Vector2, string, float)[] lamps)
    {
        var room = new RoomPlan { Door = door, Exit = exit, Floor = floor, BackWall = back, LeftWall = left, Light = light, Rows = rows, Lamps = lamps };
        for (int y = 0; y < rows.Length; y++)
        for (int x = 0; x < rows[y].Length; x++)
            if (rows[y][x] is 'O' or 'B' or '~') room.Props[new(x, y)] = TankArt.Covered;
        foreach (string run in props.Split('|'))
        {
            var words = run.Split(' ', System.StringSplitOptions.RemoveEmptyEntries);
            var at = words[0].Split(',').Select(int.Parse).ToArray();
            for (int i = 1; i < words.Length; i++) room.Props[new(at[0] + i - 1, at[1])] = "props/" + words[i];
        }
        return room;
    }
}
