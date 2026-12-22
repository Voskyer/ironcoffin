using System.Collections.Generic;
using System.Linq;

namespace IronCoffin.Core;

public enum GamePhase { Scramble, Tank, GameOver }

/// <summary>Run-wide state carried from the Phase 1 scramble into the Phase 2 tank.</summary>
public sealed class GameState
{
    public GamePhase Phase = GamePhase.Scramble;
    public CrewMember Commander;
    public readonly List<CrewMember> Crew = new();          // the 5 crewmates (any status)
    public readonly Dictionary<string, int> Banked = new(); // item id -> count banked through the hatch

    public IEnumerable<CrewMember> Survivors => Crew.Where(c => c.Status == CrewStatus.Boarded);
    public IEnumerable<CrewMember> Abandoned => Crew.Where(c => c.Status == CrewStatus.Abandoned);

    public static GameState NewRun(bool femaleHale = false)
    {
        var s = new GameState { Commander = CrewRoster.Commander(femaleHale) };
        s.Crew.AddRange(CrewRoster.Crewmates());
        return s;
    }

    public void Bank(ItemDef item)
    {
        Banked.TryGetValue(item.Id, out var n);
        Banked[item.Id] = n + 1;
    }

    public int BankedCount(string id) => Banked.TryGetValue(id, out var n) ? n : 0;

    /// <summary>Hatch slams: everyone not aboard is flagged ABANDONED for later Phase 2 comms.</summary>
    public void SealHatch()
    {
        foreach (var c in Crew)
            if (c.Status != CrewStatus.Boarded) { c.Status = CrewStatus.Abandoned; c.Stop(); }
    }
}
