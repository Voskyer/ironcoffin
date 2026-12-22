using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Audio;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>The scene's side of the road: the opening, the sector map, what walking feels and sounds like, and the intercom.</summary>
public partial class TankScene
{
    /// <summary>Set by Main for a new run: begin with the dispatch and battle stations. Off for loaded games and for the checks.</summary>
    public bool OpenOnDispatch;
    public Opening Opening { get; private set; }
    public bool RouteOpen { get; private set; }
    public bool IntercomOpen { get; private set; }
    public Intercom Intercom { get; private set; }
    /// <summary>A call that has just come through by itself, until it is answered or has been up long enough.</summary>
    public Exchange Incoming { get; private set; }
    public float IncomingFor { get; private set; }
    public readonly WalkCycle Walk = new();
    float _ping = 3f, _alarm = -1f;
    /// <summary>0..1: the battle stations light, the same slow breath as in the 90 seconds.</summary>
    public float Alert { get; private set; }
    int _groanIn = 3;
    public const float IncomingTime = 9f;

    // ---------- the opening ----------
    public void BeginOpening()
    {
        Cycle.StartOpening();
        Opening = new Opening(Sim, RouteData.Missions[0].Id);
        Opening.Called += BattleStations;
        Opening.Spoke += () =>
        {
            Voice = null;
            if (Opening.Now is { Who: not "" } line && Crew.FirstOrDefault(c => c.Id == line.Who) is { } who) { Speak(who, line.Text); Sfx?.Play("squelch", -14f); }
        };
        Opening.Mapped += () => { Voice = null; _alarm = -1f; RouteOpen = true; };
        AddChild(new UI.OpeningView { Tank = this });
        Sfx?.Play("klaxon", -8f);
    }

    /// <summary>The map is put away for the first time: the crew stay at their stations until the test is done.</summary>
    void EndOpening()
    {
        Opening.Close();
        Opening = null;
        _alarm = -1f;
        Sim.HoldStations();
        Cycle.HoldStations();
    }

    // ---------- the sector map ----------
    bool AtMap => Planning || Opening is { Step: OpeningStep.Route };

    public void ToggleRoute()
    {
        if (Cycle.Phase is not (DayPhase.Planning or DayPhase.Resolving or DayPhase.Action)) return; // while the watches run the map can only be watched
        if (!Sim.March.HasMission && !RouteOpen) { Refuse("No mission on the table. The next one comes with the morning traffic."); return; }
        bool open = !RouteOpen;
        CloseSheets();
        RouteOpen = open;
        Sfx?.Play("toggle", -8f);
    }

    /// <summary>Put the map away. In the opening that is what starts the first day.</summary>
    public void CloseRoute()
    {
        RouteOpen = false;
        Sfx?.Play("toggle", -8f);
        if (Opening is { Step: OpeningStep.Route }) EndOpening();
    }

    public void PickPlace(int node)
    {
        if (!AtMap) return;
        var m = Sim.March;
        bool ok = m.Plan.Contains(node) ? m.ToggleHalt(node) : m.Pick(node);
        Sfx?.Play(ok ? "click" : "denied", -8f);
    }

    public void TakeRoad(bool safest)
    {
        if (!AtMap || Sim.March.Map is not { } map) return;
        Sim.March.Take(safest ? map.Safest : map.Shortest);
        Sfx?.Play("lock", -14f);
    }

    /// <summary>SET THE ROAD: the hull starts walking with the next watch.</summary>
    public bool CommitRoad()
    {
        if (!AtMap || !Sim.Commit()) { Sfx?.Play("denied"); return false; }
        Sfx?.Play("bank", -6f);
        Hint = RouteData.Line("committed");
        if (Opening != null) CloseRoute(); else if (Sim.AtStations && Sim.March.Done.Count > 0) { RouteOpen = false; Cycle.StandDown(); } else Replan();
        return true;
    }

    public void HoldRoad()
    {
        if (!Planning || !Sim.March.Underway) return;
        Sim.March.Underway = false;
        Hint = RouteData.Line("held");
        Sfx?.Play("toggle", -6f);
    }

    /// <summary>Every sheet and console that can lie over the deck.</summary>
    public void CloseSheets()
    {
        CareOpen = RadioOpen = DutyOpen = GunsOpen = IntercomOpen = false;
        if (Opening == null) RouteOpen = false;
        CloseFile();
        CloseScope();
    }

    // ---------- walking ----------
    /// <summary>What the hull is doing now. Everything that sways, steps or thumps follows this.</summary>
    public HullState Motion => HullMotion.Of(Sim, Cycle);
    /// <summary>Everything that only sounds while the hull walks.</summary>
    public static readonly string[] MarchSounds = { "step_far", "step_mid", "step_deep", "step_sub", "rattle", "hydraulic", "march", "pistons" };
    bool _wasMoving;

    /// <summary>Esc stops the clock; the sound player runs on through a pause, so the march has to be told.</summary>
    public override void _Notification(int what)
    {
        if (what == NotificationPaused) Sfx?.Hush(0.12f, MarchSounds);
    }

    /// <summary>Camera offset, footfalls and the machinery under them, all from one clock.</summary>
    Vector2 TickWalk(float dt)
    {
        bool power = !Sim.SilentRunning;
        float wanted = HullMotion.Force(Motion);
        bool step = Walk.Tick(dt, wanted);
        var mix = DeckMix.For(Rooms.Main(CurrentDeck), Walk.Force, power, Sim.GaugeHeat, Settings.Rumble);
        if (Sfx != null)
        {
            if (_wasMoving && wanted <= 0f) Sfx.Hush(WalkCycle.Settle, MarchSounds); // the last echo and the engines die with the sway
            _wasMoving = wanted > 0f;
            if (_wasMoving)
            {
                Sfx.Loop("march", mix.Engine, mix.EnginePitch);
                Sfx.Loop("pistons", mix.Piston, 0.8f + 0.2f * Walk.Force);
            }
            Sfx.Loop("console", mix.Console);
            Sfx.Loop("core", mix.Core);
            if (step)
            {
                float leg = mix.StepPitch * (Walk.Steps % 2 == 0 ? 1f : 0.94f); // one leg is a little heavier than the other
                Sfx.Play(mix.Step, DeckMix.Db(mix.StepLevel), leg);
                if (mix.Sub > 0f) Sfx.Play("step_sub", DeckMix.Db(mix.Sub), leg);
                if (mix.Rattle > 0f) Sfx.Play("rattle", DeckMix.Db(mix.Rattle), 0.9f + 0.05f * (Walk.Steps % 4));
                if (--_groanIn <= 0) { _groanIn = 3 + Walk.Steps % 3; Sfx.Play("hydraulic", DeckMix.Db(mix.Groan), 0.85f + 0.1f * (Walk.Steps % 3)); }
            }
            if ((_ping -= dt) <= 0f)
            {
                _ping = 4.5f;
                if (mix.Ping > 0f && Sim.RadarOnline) Sfx.Play("ping", DeckMix.Db(mix.Ping));
            }
        }
        return Walk.Offset(Rooms.Main(CurrentDeck), Settings.Rumble);
    }

    public override void _ExitTree()
    {
        Sfx?.StopLoops("console", "core");
        Sfx?.Hush(0.12f, MarchSounds);
    }

    /// <summary>Lights: cold in Silent Running, a slow crimson breath at battle stations.</summary>
    Color Lighting()
    {
        if (Sim.SilentRunning) return new Color(0.45f, 0.5f, 0.65f);
        return Rooms.Is(CurrentDeck) ? AlertGlow.Tint(Alert) * Rooms.Plan(CurrentDeck).Light : AlertGlow.Tint(Alert);
    }

    void TickAlert(float dt)
    {
        if (_alarm < 0f) { Alert = Mathf.MoveToward(Alert, 0f, dt / AlertGlow.Fade); return; }
        _alarm += dt;
        Alert = AlertGlow.Level(_alarm, 0.5f);
    }

    // ---------- the intercom ----------
    public void ToggleIntercom()
    {
        if (Cycle.Phase is not (DayPhase.Planning or DayPhase.Resolving or DayPhase.Action)) return;
        bool open = !IntercomOpen;
        CloseSheets();
        IntercomOpen = open;
        if (open) Incoming = null;
        Sfx?.Play("squelch", -10f);
    }

    /// <summary>Press the key for a deck and speak to whoever picks up.</summary>
    public Exchange CallDeck(int deck)
    {
        if (Cycle.Phase is not (DayPhase.Planning or DayPhase.Resolving or DayPhase.Action)) return null;
        var said = Intercom.Call(Mathf.Clamp(deck, 0, 2));
        Sfx?.Play("squelch", -6f);
        if (said.Who != null) Speak(said.Who, said.Text); else Voice = null;
        return said;
    }

    /// <summary>Leave the pipe and go and look for yourself.</summary>
    public void GoToCaller(int deck)
    {
        IntercomOpen = false;
        Incoming = null;
        SetDeck(deck);
    }

    /// <summary>Between watches: does another deck want something?</summary>
    void ListenIn()
    {
        if (Intercom.Listen(Rooms.Main(CurrentDeck)) is not { } call) return;
        Incoming = call;
        IncomingFor = 0f;
        Sfx?.Play("squelch", -5f, Intercom.Warnings.Contains(call.Kind) ? 1.12f : 0.95f);
        if (call.Who != null && FileOn == null) Speak(call.Who, call.Text);
    }

    void TickIncoming(float dt)
    {
        if (Incoming == null || RouteOpen || Cycle.Phase == DayPhase.Event) return; // a card or the map covers it: let it be read afterwards
        IncomingFor += dt;
        if (IncomingFor < IncomingTime && Cycle.Phase is DayPhase.Resolving or DayPhase.Planning or DayPhase.Action) return;
        Incoming = null;
        Sfx?.Play("squelch_end", -14f);
    }
}
