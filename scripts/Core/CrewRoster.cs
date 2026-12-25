using System.Collections.Generic;
using Godot;

namespace IronCoffin.Core;

/// <summary>The starting complement: Commander + 8 crewmates, the science section of two that is on no crew list (v0.31), and the two Stewards.</summary>
public static class CrewRoster
{
    /// <summary>One person, two bodies: everything but the pictures is the same. The writing never says he or she of the Commander.</summary>
    public static CrewMember Commander(bool female = false) => new()
    {
        Id = "hale", Name = "Hale", Role = "Commander", Gender = female ? "F" : "M", Body = female ? Wardrobe.FemaleHale : null, IsCommander = true,
        Trait = "Decisive", Flaw = "Guilt-ridden", Belief = "Nobody gets left behind",
        Color = new Color(0.86f, 0.70f, 0.28f), Status = CrewStatus.Commander, Speed = 5.6f, Stress = 15f, Zone = Zone.Command,
    };

    /// <summary>The most people the hull has to be able to hold: beds, table, strip and sheets are checked against this many (`cap20`), the Commander included.</summary>
    public const int MaxAboard = 20;
    /// <summary>More people than the ten who are written. Nothing in the game sets this yet; the tests do.</summary>
    public static System.Func<IEnumerable<CrewMember>> More;

    public static List<CrewMember> Crewmates()
    {
        var all = Written();
        if (More != null) all.AddRange(More());
        return all;
    }

    static List<CrewMember> Written() => new()
    {
        new() { Id = "okafor", Name = "Ines Okafor", Role = "Radar Operator", Gender = "F",
            Trait = "Sharp ears", Flaw = "Insomniac", Belief = "Orders are sacred",
            Color = new Color(0.42f, 0.66f, 0.50f), Idle = "asleep in pod", Status = CrewStatus.Asleep, Zone = Zone.Command },
        new() { Id = "brandt", Name = "Viktor Brandt", Role = "Gunner", Gender = "M",
            Trait = "Steady hands", Flaw = "Drinks", Belief = "Shoot first",
            Color = new Color(0.66f, 0.40f, 0.36f), Idle = "snoring in pod", Status = CrewStatus.Asleep, Zone = Zone.Command },
        new() { Id = "reyes", Name = "Lupe Reyes", Role = "Engineer", Gender = "F",
            Trait = "Reactor whisperer", Flaw = "Reckless", Belief = "Machines don't lie",
            Color = new Color(0.40f, 0.52f, 0.72f), Idle = "playing cards", Status = CrewStatus.Lax, Zone = Zone.Engineering },
        new() { Id = "tanaka", Name = "Jun Tanaka", Role = "Medic", Gender = "M",
            Trait = "Calm", Flaw = "Pacifist", Belief = "Every life counts",
            Color = new Color(0.74f, 0.74f, 0.70f), Idle = "reading a tape label", Status = CrewStatus.Lax, Zone = Zone.Habitat },
        new() { Id = "volkova", Name = "Mira Volkova", Role = "Quartermaster", Gender = "F",
            Trait = "Hoarder", Flaw = "Paranoid", Belief = "Command abandoned us",
            Color = new Color(0.62f, 0.50f, 0.70f), Idle = "dozing on crates", Status = CrewStatus.Lax, Zone = Zone.Habitat, Shift = ShiftKind.Night },
        new() { Id = "pereira", Name = "Gus Pereira", Role = "Cook", Gender = "M",
            Trait = "Counts everything", Flaw = "Keeps score", Belief = "Fair shares for all",
            Color = new Color(0.78f, 0.70f, 0.52f), Idle = "watching a cold pan", Status = CrewStatus.Lax, Zone = Zone.Habitat },
        new() { Id = "novak", Name = "Eli Novak", Role = "Junior Stoker", Gender = "M",
            Trait = "Knows the pipes", Flaw = "Terrified of Stewards", Belief = "Somebody must be in charge",
            Color = new Color(0.82f, 0.55f, 0.24f), Idle = "asleep against a pipe", Status = CrewStatus.Lax, Zone = Zone.Engineering, Shift = ShiftKind.Night },
        new() { Id = "kessler", Name = "Ruth Kessler", Role = "Signals Scout", Gender = "F",
            Trait = "Reads people", Flaw = "Ruthless", Belief = "Command buries its mistakes",
            Color = new Color(0.46f, 0.58f, 0.68f), Idle = "listening to static", Status = CrewStatus.Lax, Zone = Zone.Command, Shift = ShiftKind.Night },
        new() { Id = "ashdown", Name = "Helen Ashdown", Role = "Psychiatrist", Gender = "F",
            Trait = "Weighs everything", Flaw = "Cannot leave it alone", Belief = "The scale does not flatter",
            Color = new Color(0.72f, 0.42f, 0.28f), Idle = "reading a packing slip", Status = CrewStatus.Lax, Zone = Zone.Habitat },
        new() { Id = "rook", Name = "Anselm Rook", Role = "Biologist", Gender = "M",
            Trait = "Tireless", Flaw = "Rounds his figures", Belief = "The mission outlives us",
            Color = new Color(0.58f, 0.62f, 0.36f), Idle = "talking to a jar", Status = CrewStatus.Lax, Zone = Zone.Habitat },
    };

    /// <summary>Tiles per second and tiles per stomp: slower than anyone else aboard, and never in a hurry.</summary>
    public const float StewardSpeed = 2f, StewardStride = 1.3f;

    public static List<CrewMember> Stewards()
    {
        var two = StewardList();
        foreach (var s in two) s.Anim.Stride = StewardStride;
        return two;
    }

    static List<CrewMember> StewardList() => new()
    {
        new() { Id = "steward1", Name = "Steward CANTOR", Role = "Steward", Gender = "-", IsSteward = true,
            Trait = "Literal", Flaw = "Cannot refuse an order", Belief = "A.E.G.I.S. is law",
            Color = new Color(0.55f, 0.58f, 0.60f), Speed = StewardSpeed, Stress = 0f, Deactivated = true, Status = CrewStatus.Boarded },
        new() { Id = "steward2", Name = "Steward WARDEN", Role = "Steward", Gender = "-", IsSteward = true,
            Trait = "Helpful", Flaw = "Decides what you meant", Belief = "A.E.G.I.S. is law",
            Color = new Color(0.50f, 0.54f, 0.50f), Speed = StewardSpeed, Stress = 0f, Deactivated = true, Status = CrewStatus.Boarded },
    };
}
