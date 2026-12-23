using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Mercy;

namespace IronCoffin.Phase2;

/// <summary>The scene's side of the rescue: the hull is put away while the Commander is inside the Small Mercy, and taken out again
/// exactly as it was when the hatch shuts.</summary>
public partial class TankScene
{
    /// <summary>The rescue while it is being played, else null.</summary>
    public MercyScene Away { get; private set; }
    /// <summary>For the checks: no 90 seconds, this is what was brought out.</summary>
    public System.Func<MercyRun, MercyResult> SkipMercy;
    System.Collections.Generic.List<CanvasLayer> _put;

    /// <summary>The card said GO. The outcome card closes first; then the clock here stops and the other one starts.</summary>
    void BoardMercy()
    {
        if (SkipMercy != null) { MercyBook.Settle(Sim, SkipMercy(new MercyRun(MercyBook.Party(Sim), MercyRoll.For(Sim), Sim.Humans))); return; }
        _boarding = true;
    }
    bool _boarding;

    /// <summary>Once the card that sent them has been read and put away.</summary>
    void TickMercy()
    {
        if (!_boarding || TripRunning || Cycle.Phase == DayPhase.Event) return;
        _boarding = false;
        StartTrip(Rescuers(), Outing.Way.There, GoInside);
    }

    /// <summary>The Commander and the two who go with them.</summary>
    IEnumerable<CrewMember> Rescuers() => TripParty().Prepend(Run.Commander);

    void GoInside()
    {
        var run = new MercyRun(MercyBook.Party(Sim), MercyRoll.For(Sim), Sim.Humans);
        CloseSheets();
        Away = new MercyScene { Run = run, Sfx = Sfx, Name = "MercyScene" };
        Away.Finished += Return;
        Sfx?.Hush(0.3f, MarchSounds);
        Sfx?.StopLoops("console", "core");
        _put = FindChildren("*", nameof(CanvasLayer), true, false).OfType<CanvasLayer>().Where(l => l.Visible).ToList();
        foreach (var l in _put) l.Visible = false;
        Visible = false;
        ProcessMode = ProcessModeEnum.Disabled;
        GetParent().AddChild(Away);
    }

    void Return(MercyResult result)
    {
        Away.QueueFree();
        Away = null;
        ProcessMode = ProcessModeEnum.Inherit;
        Visible = true;
        foreach (var l in _put) l.Visible = true;
        _cam.MakeCurrent();
        MercyBook.Settle(Sim, result);
        SetDeck(Outing.Deck);
        StartTrip(Rescuers(), Outing.Way.Back); // up on the lift they went down on
        _shake = 14f * Settings.Rumble;
        Sfx?.Play("thud", 2f, 0.6f);
    }
}
