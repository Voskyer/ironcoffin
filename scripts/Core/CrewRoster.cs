using System.Collections.Generic;
using Godot;

namespace IronCoffin.Core;

/// <summary>The starting complement: Commander + 5 crewmates (men and women) and the two Stewards.</summary>
public static class CrewRoster
{
    public static CrewMember Commander() => new()
    {
        Id = "hale", Name = "Cmdr. Hale", Role = "Commander", Gender = "F", IsCommander = true,
        Trait = "Decisive", Flaw = "Guilt-ridden", Belief = "Nobody gets left behind",
        Color = new Color(0.86f, 0.70f, 0.28f), Status = CrewStatus.Commander, Speed = 5.6f, Stress = 15f,
    };

    public static List<CrewMember> Crewmates() => new()
    {
        new() { Id = "okafor", Name = "Ines Okafor", Role = "Radar Operator", Gender = "F",
            Trait = "Sharp ears", Flaw = "Insomniac", Belief = "Orders are sacred",
            Color = new Color(0.42f, 0.66f, 0.50f), Idle = "asleep in pod", Status = CrewStatus.Asleep },
        new() { Id = "brandt", Name = "Viktor Brandt", Role = "Gunner", Gender = "M",
            Trait = "Steady hands", Flaw = "Drinks", Belief = "Shoot first",
            Color = new Color(0.66f, 0.40f, 0.36f), Idle = "snoring in pod", Status = CrewStatus.Asleep },
        new() { Id = "reyes", Name = "Lupe Reyes", Role = "Engineer", Gender = "F",
            Trait = "Reactor whisperer", Flaw = "Reckless", Belief = "Machines don't lie",
            Color = new Color(0.40f, 0.52f, 0.72f), Idle = "playing cards", Status = CrewStatus.Lax },
        new() { Id = "tanaka", Name = "Jun Tanaka", Role = "Medic", Gender = "M",
            Trait = "Calm", Flaw = "Pacifist", Belief = "Every life counts",
            Color = new Color(0.74f, 0.74f, 0.70f), Idle = "reading a tape label", Status = CrewStatus.Lax },
        new() { Id = "volkova", Name = "Mira Volkova", Role = "Quartermaster", Gender = "F",
            Trait = "Hoarder", Flaw = "Paranoid", Belief = "Command abandoned us",
            Color = new Color(0.62f, 0.50f, 0.70f), Idle = "dozing on crates", Status = CrewStatus.Lax },
    };

    public static List<CrewMember> Stewards() => new()
    {
        new() { Id = "steward1", Name = "Steward CANTOR", Role = "Steward", Gender = "-", IsSteward = true,
            Trait = "Tireless", Flaw = "Hard-wired to Command", Belief = "A.E.G.I.S. is law",
            Color = new Color(0.55f, 0.58f, 0.60f), Speed = 3.4f, Stress = 0f, Deactivated = true, Status = CrewStatus.Boarded },
        new() { Id = "steward2", Name = "Steward WARDEN", Role = "Steward", Gender = "-", IsSteward = true,
            Trait = "Radiation-proof", Flaw = "Hard-wired to Command", Belief = "A.E.G.I.S. is law",
            Color = new Color(0.50f, 0.54f, 0.50f), Speed = 3.4f, Stress = 0f, Deactivated = true, Status = CrewStatus.Boarded },
    };
}
