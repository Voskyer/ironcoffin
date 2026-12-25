using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Away;
using IronCoffin.Phase2;

namespace IronCoffin.Tests;

/// <summary>Plays an expedition without a scene, for the checks: walks, answers every stop and every card by a rule, lets the bot fight, and comes home.</summary>
internal sealed class AwayPilot
{
    public readonly TankSim S;
    public AwayRun Run;
    /// <summary>Which option at a stop of the place's own. Default: the last one, which is always the harmless one.</summary>
    public Func<AwayRun, int> AtNode = r => r.Choices().FindLastIndex(c => c.Enabled);
    /// <summary>Which option on one of the story's own cards.</summary>
    public Func<GameEvent, int> AtCard = c => c.Options.FindLastIndex(o => o.Enabled);
    /// <summary>Called after every step. True = stop here (for looking at the middle of things).</summary>
    public Func<AwayPilot, bool> Halt;
    /// <summary>Save and load between every two steps, through text, as a file would.</summary>
    public bool Reload;
    public readonly List<string> Said = new();
    /// <summary>The card of the story that follows the last one answered, when it is not met in these rooms.</summary>
    public GameEvent Then;
    public int Fought;

    public AwayPilot(TankSim s, AwayRun run) { S = s; Run = run; }

    public static int FirstOpen(AwayRun r) => r.Choices().FindIndex(c => c.Enabled);
    /// <summary>The first thing that can be done which is not a fight.</summary>
    public static int NoGun(AwayRun r) => r.Choices().FindIndex(c => c.Enabled && c.Option.Fight == "" && !c.Option.Leave);

    public static AwayRun Begin(TankSim s, string site, string card = "", Action<List<Loadout>> kit = null)
    {
        var def = AwayData.Site(site);
        var sheet = Kitting.Sheet(s, def);
        kit?.Invoke(sheet);
        return s.Away.Begin(def, sheet, card);
    }

    /// <summary>True when they are home again.</summary>
    public bool Fly(int most = 600)
    {
        for (int i = 0; i < most && Run != null && Run.Stage != AwayStage.Over; i++)
        {
            Step();
            if (Reload && Run.Stage != AwayStage.Over)
            {
                string text = Json.Stringify(S.Away.Capture());
                S.Away.Restore(Json.ParseString(text).AsGodotDictionary());
                Run = S.Away.Run;
            }
            if (Halt?.Invoke(this) == true) return false;
        }
        return Run is { Stage: AwayStage.Over };
    }

    public void Step()
    {
        switch (Run.Stage)
        {
            case AwayStage.Walk: Run.Next(); break;
            case AwayStage.Prompt:
                Said.Add($"{Run.Node.Title}\n{S.Fill(Run.Node.Text)}\n{string.Join("\n", Run.Choices().Select(c => c.Label + " " + c.Hint))}");
                if (!Run.Pick(AtNode(Run))) Run.Pick(Run.Choices().FindLastIndex(c => c.Enabled));
                break;
            case AwayStage.Card:
                var card = StoryData.Card(S, StoryData.Event(Run.Card));
                Said.Add($"{card.Title}\n{card.Body}\n{string.Join("\n", card.Voices.Select(v => v.Text).Concat(card.Options.Select(o => o.Label + " " + o.Hint)))}");
                int pick = AtCard(card);
                Said.Add(card.Options[pick].Apply());
                Then = card.Then;
                Run.Answered(card.Id, pick, card.Then != null && AwayData.SiteOfCard(card.Then.Id) == Run.Site ? card.Then.Id : "");
                if (Run.Card != "") Then = null;
                break;
            case AwayStage.Fight:
                if (Run.Fight.Over) { Run.EndFight(); Fought++; }
                else SkirmishBot.OursRound(Run.Fight);
                break;
            case AwayStage.Report: Said.AddRange(Run.Log); Run.Finish(); break;
        }
    }

    /// <summary>Everything about the hull and the people that an expedition can change, as one line: two runs that went the same way print the same.</summary>
    public static string Mark(TankSim s) =>
        $"{s.Rations:0.##} {s.Water:0.##} {s.Pucks:0.##} {s.Coolant:0.##} {s.Medkits:0.##} {s.Ammo:0.##} {s.Fuel:0.##} {s.SpareParts:0.##} {s.Batteries:0.##} {s.Tapes:0.##} {s.Hull:0.##} | "
        + string.Join(" ", s.Humans.Select(h => $"{h.Id}:{h.Health:0.#}/{h.Stress:0.#}/{h.Fatigue:0.#}")) + " | " + string.Join(" ", s.Story.Flags.OrderBy(f => f)) + " | " + string.Join(",", s.Away.Gone.OrderBy(g => g));
}
