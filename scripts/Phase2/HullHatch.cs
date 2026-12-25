using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>What is on the other side when the hatch comes open. Loaded from res://data/hatch/*.json.</summary>
public sealed class HatchOpening : StoryEntry
{
    /// <summary>Higher goes first when several fit; equal ones are drawn at random.</summary>
    public int Priority;
    public bool Repeat;
    public List<StoryOption> Options = new();
    public static HatchOpening From(string file, Dict d) => new HatchOpening
    {
        Priority = Sv.I(d, "priority"), Repeat = Sv.B(d, "repeat"), Options = DataFile.Objects(d, "options").Select(StoryOption.From).ToList(),
    }.Read<HatchOpening>(file, d);
}

/// <summary>The Deck 3 hull hatch. A.E.G.I.S. forbids it; nothing but the Commander's own hand stops it. Every opening costs cold, air,
/// noise and Compliance, and unsettles the Stewards, but it is the one place the outside can be touched. It can never end the run by itself.</summary>
public sealed partial class HullHatch
{
    public const string Dir = "res://data/hatch/";
    public const float ColdCost = 40f, HullCost = 3f, WeldedHullCost = 7f, NoiseCost = 20f, ComplianceCost = 12f, AlignmentCost = 8f, PressureCost = 6f, HullNeeded = 15f;

    public static readonly List<string> Errors = new();
    static List<HatchOpening> _openings;
    static List<StoryEntry> _listen;
    public static List<HatchOpening> Openings => _openings ??= DataFile.List(Dir, "openings", Errors).Select(e => HatchOpening.From(e.file, e.entry)).ToList();
    /// <summary>What can be heard with an ear against it.</summary>
    public static List<StoryEntry> Sounds => _listen ??= DataFile.List(Dir, "listen", Errors).Select(e => (StoryEntry)HatchOpening.From(e.file, e.entry)).ToList();

    public int OpenedDay;
    readonly HashSet<string> _used = new();
    readonly TankSim _sim;
    public HullHatch(TankSim sim) { _sim = sim; }

    public bool Welded => _sim.Story.Has("hatch_welded");
    public string Refusal => OpenedDay == _sim.Day ? "The seals are still settling. Tomorrow." : _sim.Hull <= HullNeeded ? "The hull is too weak to risk the ring." : "";

    /// <summary>First card: standing in front of it.</summary>
    public GameEvent Approach()
    {
        string why = Refusal;
        return new GameEvent
        {
            Kind = "hatch", Title = "HULL HATCH // SEALED BY ORDER", ShowOutcome = true,
            Body = "The only door in the Pale Anchor. The wheel is cold enough to burn. The placard reads: OPENING THIS HATCH IS AN ACT AGAINST THE CREW." +
                   (Welded ? "\n\nYour own weld runs all the way round the ring. It would have to be cut." : "") + (why != "" ? "\n\n" + why : ""),
        }
        .Add("LISTEN AT THE HATCH", Listen, "Put an ear to the steel. Costs nothing. Probably.")
        .Add("CRACK THE HATCH", () => "", _sim.Dark ? "You will be asked to confirm." : "FORBIDDEN BY A.E.G.I.S. You will be asked to confirm.", why == "")
        .With(1, card => card.Then = Confirm())
        .Add("STEP AWAY", () => "", "Leave it sealed.");
    }

    string Listen()
    {
        var s = StoryData.Pick(_sim, Sounds.Where(l => l.Fits(_sim) && !_used.Contains(l.Id))) ?? StoryData.Pick(_sim, Sounds.Where(l => l.Fits(_sim)));
        if (s == null) return "Nothing. Your own pulse.";
        _used.Add(s.Id);
        Effects.Apply(_sim, s.Effects);
        return _sim.Fill(s.Text);
    }

    /// <summary>Second card: the full price, and a way back out.</summary>
    public GameEvent Confirm() => new GameEvent
    {
        Kind = "hatch", Title = "ARE YOU CERTAIN, COMMANDER?",
        Body = $"{(_sim.Dark ? "Nobody forbids it any more. That does not make it warmer out there." : "A.E.G.I.S. forbids this. It will know at once.")}\n\nTHE PRICE:  cold +{ColdCost:0}   hull -{(Welded ? WeldedHullCost : HullCost):0}%   noise +{NoiseCost:0}   " +
               $"{(_sim.Dark ? "" : $"compliance -{ComplianceCost:0}\nThe Stewards will grow more hostile.")} Everyone aboard will feel the pressure drop.\n\nWhat is out there could be proof, salvage, or neither. Nobody can climb out this way: it is nine metres to the ground.",
    }
    .Add("TURN THE WHEEL", () => "", "Break the seal. This cannot be taken back.")
    .With(0, card => card.Then = Open())
    .Add("LEAVE IT SEALED", () => "The wheel stays where it is.", "Step back. Nothing is lost.");

    /// <summary>Pay the price and find out.</summary>
    public GameEvent Open()
    {
        OpenedDay = _sim.Day;
        _sim.Cold = Mathf.Min(100f, _sim.Cold + ColdCost);
        _sim.Hull = Mathf.Max(5f, _sim.Hull - (Welded ? WeldedHullCost : HullCost));
        _sim.NoiseSpike += NoiseCost;
        _sim.Compliance = Mathf.Max(0f, _sim.Compliance - ComplianceCost);
        if (!_sim.Dark) _sim.Story.Pressure += PressureCost;
        _sim.ShiftAlignment(-AlignmentCost);
        foreach (var h in _sim.Living) TankSim.Mood(h, stress: 4f);
        _sim.Story.Flags.Remove("hatch_welded");
        _sim.Story.Flags.Add("hatch_opened");
        _sim.Overnight.Add("hatch");
        if (!_sim.Dark) _sim.Story.Schedule("44-BREACH", _sim.Day + 1);
        _sim.Say(_sim.Dark ? "HATCH SEAL BROKEN. Somebody has written down the time." : "HATCH SEAL BROKEN. A.E.G.I.S. has logged the time and your name.");

        if (_sim.Lost.ToList() is { Count: > 0 } lost) _sim.Story.LostId = lost[(int)(_sim.Roll() * lost.Count) % lost.Count].Id;
        var fit = Openings.Where(o => o.Fits(_sim) && (o.Repeat || !_used.Contains(o.Id))).ToList();
        int top = fit.Count == 0 ? 0 : fit.Max(o => o.Priority);
        var found = StoryData.Pick(_sim, fit.Where(o => o.Priority == top));
        if (found == null) return new GameEvent { Kind = "hatch", Title = "ASH", Body = "Grey ash and a grey sky. You close it again." }.Add("SEAL THE HATCH", () => "");
        _used.Add(found.Id);
        _sim.Story.Flags.Add("hatch_" + found.Id);
        _sim.FileRecord("HATCH", found.Id, $"HULL HATCH, DAY {_sim.Day}", found.Title, found.Text, found.Claim, found.Note);
        var page = new StoryEvent { Title = found.Title, Text = found.Text, Options = found.Options };
        var card = StoryData.Card(_sim, page, "hatch"); // names are filled in before the effects can change who they are
        Effects.Apply(_sim, found.Effects);
        if (card.Options.Count == 0) card.Add("SEAL THE HATCH", () => "The wheel turns back. The hull ticks as it warms.");
        return card;
    }
}
