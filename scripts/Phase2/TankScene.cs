using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Audio;
using IronCoffin.Core;
using IronCoffin.UI;

namespace IronCoffin.Phase2;

/// <summary>Phase 2: the 3-deck stacked iso tank, turn-based. One deck rendered at a time.
/// Morning A.E.G.I.S. terminal -> paused Planning (people get a zone, AutoDuty does the rest) -> END DAY resolves 4 watches with event pauses.</summary>
public partial class TankScene : Node2D
{
    public GameState Run;
    public Sfx Sfx;
    public event Action<string> Lost;

    public List<DeckGrid> Decks { get; private set; }
    public List<Station> Stations { get; private set; }
    public TankSim Sim { get; private set; }
    public AegisTerminal Aegis { get; private set; }
    public DayCycle Cycle { get; private set; }
    public bool Planning => Cycle.Phase == DayPhase.Planning;
    public int CurrentDeck { get; private set; } = 2;
    public CrewMember Selected { get; private set; }
    public readonly List<CrewMember> Crew = new(); // humans first, then stewards
    public string Hint = "";
    public bool CareOpen; // crew care & rations sheet (planning)
    public bool RadioOpen; // Deck 1 comms console (planning)
    public bool ScopeOpen { get; private set; } // periscope viewport (planning)
    /// <summary>The gunnery station: glass, radar and the ear on the radar.</summary>
    public PeriscopePanel Station { get; private set; }
    public RadioSet Radio { get; private set; }
    public Periscope Scope { get; private set; }
    public HullHatch Hatch { get; private set; }
    /// <summary>A parsed save to resume from (null = new run). See TankPersist.cs.</summary>
    public Godot.Collections.Dictionary Loaded;
    /// <summary>Raised once each morning after the terminal has its report: the autosave point.</summary>
    public Action DayStarted;
    public float Anim => _anim;

    /// <summary>Close, capped, and the same zoom on every deck.</summary>
    public DeckCamera View { get; } = new();
    /// <summary>The crew lift: everybody who changes decks rides in it.</summary>
    public readonly CrewLift Car = new();
    Camera2D _cam;
    CanvasModulate _dark;
    CarePanel _carePanel;
    float _anim, _shake;
    bool _over;

    public override void _Ready()
    {
        TextureFilter = TextureFilterEnum.Nearest;
        Decks = TankLayout.BuildAll();
        Stations = TankLayout.BuildStations();
        bool loading = Loaded != null;
        Sim = loading ? new TankSim { Run = Run } : TankSim.FromRun(Run);
        Aegis = new AegisTerminal(Sim);
        Cycle = new DayCycle(Sim, Aegis);
        Radio = new RadioSet(Sim);
        Scope = new Periscope(Sim);
        Hatch = new HullHatch(Sim);
        Intercom = new Intercom(Sim);
        Sim.OnRescue = Rescue;
        Sim.OnExile = Exile;
        Sim.DoorOpened = DoorOpened;
        Sim.OnBoard = BoardMercy;
        HookAway();
        Sim.Lift.WentDown += AskTrip;
        Sim.Lift.Unsealed += () => Rooms.Join(Decks, Sim);
        Rooms.Join(Decks, Sim);
        Cycle.Lost += msg => Lost?.Invoke(msg);
        Cycle.ResolutionStarted += LockInPlan;
        Cycle.MorningStarted += PutCrewInBunks;
        Cycle.MorningStarted += () => { RouteOpen = false; Radio.NewDay(); Scope.NewDay(); Intercom.NewDay(); DayStarted?.Invoke(); };
        Cycle.BriefingStarted += GatherAtTable;
        Cycle.WatchStarted += SendToWatch;
        Cycle.WatchSettled += SettleWatch;
        Cycle.WatchResolved += ListenIn;
        Cycle.WatchResolved += Scope.Crossed;
        Cycle.PlanningStarted += BeginPlanning;
        Cycle.StationsHeld += HoldAtStations;
        Cycle.CourseWanted += WantCourse;
        Cycle.ActionStarted += StopClock;
        Sim.Arrived += NewGround;
        Cycle.PlanningResumed += Replan; // a card may have woken a Steward, sealed a door or put someone outside

        var humans = new List<CrewMember> { Run.Commander };
        humans.AddRange(Run.Survivors);
        var stewards = CrewRoster.Stewards();
        foreach (var h in humans) h.Speed = WalkSpeed;
        if (!loading) PlaceArrivals(humans, stewards);
        Crew.AddRange(humans);
        Crew.AddRange(stewards);
        Sim.Humans.AddRange(humans);
        Sim.Stewards.AddRange(stewards);
        Sim.StaffCount = id => Crew.Count(c => c.AssignedStation == id && c.OnStation && !c.Inert && !Sim.Story.Locked.Contains(id));
        Sim.Thud += () => { _shake = 12f * Settings.Rumble; Sfx?.Play("thud", 2f); };
        Sim.Ping += () => Station?.Ear.Pulse(); // the pulse going out: only ever heard at the station
        Sim.Logged += _ => Sfx?.Play("print", -18f);

        _dark = new CanvasModulate { Color = Colors.White };
        AddChild(_dark);
        _cam = View.Node;
        AddChild(_cam);
        _cam.MakeCurrent();
        AddChild(new TankHud { Tank = this });
        AddChild(new BriefingPanel { Tank = this });
        AddChild(_carePanel = new CarePanel { Tank = this });
        AddChild(new DutyPanel { Tank = this });
        AddChild(new GunneryPanel { Tank = this });
        AddChild(new HackLogPanel { Tank = this });
        AddChild(new FloorLogPanel { Tank = this });
        AddChild(new LabPanel { Tank = this });
        AddChild(new RoutePanel { Tank = this });
        AddChild(new IntercomPanel { Tank = this });
        AddChild(new GuideCard { Tank = this });
        AddChild(new RadioPanel { Tank = this });
        AddChild(Station = new PeriscopePanel { Tank = this });
        AddChild(new DossierPanel { Tank = this });
        AddChild(new TerminalOverlay { Tank = this });
        AddChild(new EventModal { Tank = this });
        AddChild(new KitSheet { Tank = this });
        AddChild(new ShutdownView { Tank = this });
        if (loading) { RestoreFrom(Loaded); return; }
        Sim.Lab.Trays(); // the first day's, brought aboard
        SetDeck(2);
        Sim.Say(Lore.Hull("welcome"));
        Sim.Say($"Boarded: {humans.Count} crew (incl. Commander). Abandoned at the hatch: {Run.Abandoned.Count()}.");
        if (OpenOnDispatch) BeginOpening(); else Cycle.StartMorning();
    }

    /// <summary>A new run: the boarding party stands under the hull hatch, the Stewards are bolted into their bays.</summary>
    void PlaceArrivals(List<CrewMember> humans, List<CrewMember> stewards)
    {
        for (int i = 0; i < humans.Count; i++)
        {
            humans[i].PlaceAt(2, i < TankLayout.ArrivalCells.Length ? TankLayout.ArrivalCells[i] : Decks[2].Nearest(TankLayout.ArrivalCells, p => humans.Take(i).Any(h => h.Cell == p)));
            humans[i].AssignedStation = null;
            humans[i].OnStation = false;
        }
        for (int i = 0; i < stewards.Count; i++)
        {
            var bay = Stations.First(s => s.Id == (i == 0 ? "bay1" : "bay2"));
            stewards[i].PlaceAt(bay.Deck, bay.Access[0]);
            stewards[i].AssignedStation = bay.Id;
            stewards[i].OnStation = true;
            stewards[i].Post = GridPos.Of(bay.Deck, bay.Access[0]);
        }
    }

    /// <summary>Set by Main: a watch on the road lasts as long as Options say. Off for the checks, which run at their own speed.</summary>
    public bool Paced;

    public override void _Process(double delta)
    {
        Silence.Relabel(Sim, Stations);
        if (Paced) Cycle.RoadDelay = Settings.WatchSeconds;
        Tick(delta);
        var move = new Vector2(KeyAxis(Key.D) - KeyAxis(Key.A), KeyAxis(Key.S) - KeyAxis(Key.W));
        if (!RadioOpen && !ScopeOpen) View.Pan(move, (float)delta); // A/D turn the dial or the periscope while one is open
        if (App.I != null) App.I.Ambience.Throttled = Sim.SilentRunning;
        _shake = Mathf.MoveToward(_shake, 0f, 30f * (float)delta);
        _cam.Offset = TickWalk((float)delta) + (_shake > 0 ? new Vector2((float)GD.RandRange(-_shake, _shake), (float)GD.RandRange(-_shake, _shake)) : Vector2.Zero);
        _dark.Color = Lighting();
        QueueRedraw();
    }

    static float KeyAxis(Key k) => Input.IsPhysicalKeyPressed(k) ? 1f : 0f;

    /// <summary>Advances presentation only: crew walking to planned posts, and the resolution playback.
    /// No simulation runs on a live clock; stats change only when a watch resolves.</summary>
    public void Tick(double dt)
    {
        if (_over) return;
        _anim += (float)dt;
        TickMercy();
        if (Away != null) return;
        bool lockers = TickAway();
        if (Trek != null) return;
        if (TickTrip((float)dt) || lockers) { Animate((float)dt); return; }
        Cycle.Tick(dt);
        Car.Tick((float)dt, Crew, c => Pathfinder.FindPath(Decks, c.GridPos, c.Post ?? GridPos.Of(c.Deck, CrewLift.Gate.front)), Heard);
        foreach (var c in Crew)
        {
            if (c.Inert || Car.Has(c)) continue;
            // a post is taken the moment somebody reaches it: a watch on the road is long, and the radar must not be dark for the whole of it
            if (c.StepMove(dt, Car.Bars) && c.AssignedStation != null && (Planning || TakesPost(c))) c.OnStation = true;
        }
        Opening?.Tick((float)dt);
        TickIncoming((float)dt);
        TickAlert((float)dt);
        TickGuide((float)dt);
        Voice?.Tick((float)dt);
        HideNoise.Tick(Sim, CurrentDeck, (float)dt, Opening is { Step: < OpeningStep.Over } || Cycle.Phase is DayPhase.Morning or DayPhase.Event or DayPhase.GameOver, (name, db, pitch) => Sfx?.Play(name, db, pitch));
        Patrol((float)dt);
        Animate((float)dt);
        if (Cycle.Phase == DayPhase.GameOver) _over = true;
    }

    /// <summary>The crew lift is only heard from the decks it stops at, and never loudly.</summary>
    void Heard(int deck, string sound, float db, float pitch) { if (Rooms.Main(CurrentDeck) == deck) Sfx?.Play(sound, db, pitch); }

    /// <summary>END DAY pressed: anyone still walking snaps to their planned post.</summary>
    void LockInPlan()
    {
        CallBack();
        foreach (var c in Crew.Where(c => !c.Inert))
            if (c.FinishPath() && c.AssignedStation != null) c.OnStation = true;
        Hint = "";
        CloseSheets();
    }

    public void EndDay()
    {
        if (Planning && NeedsCourse()) return;
        if (!Cycle.ExecuteShift()) return;
        Sfx?.Play("klaxon", -10f, 0.7f);
    }

    // ---------- Commands ----------
    public void SetDeck(int d)
    {
        // the three decks, or a room whose door has been opened
        CurrentDeck = Rooms.Is(d) && d < Decks.Count && Rooms.Open(Sim, d) ? d : Mathf.Clamp(d, 0, Rooms.First - 1);
        View.Frame(Decks[CurrentDeck], Cycle.Phase == DayPhase.Briefing); // the zoom is the player's: it never changes here
        Sfx?.Play("click");
    }

    public void CycleDeck(int step) => SetDeck((Rooms.Main(CurrentDeck) + step + Rooms.First) % Rooms.First);

    // ---------- Input ----------
    public override void _UnhandledInput(InputEvent e)
    {
        if (TripKey(e)) return;
        if (AwayBusy) return;
        if (_over || Cycle.Phase == DayPhase.Event || Opening is { Step: < OpeningStep.Route }) return; // OpeningView has the keys until the map is up
        var k = e as InputEventKey;
        if (k is { Pressed: true, Echo: false } && (k.PhysicalKeycode is Key.Tab or Key.Backtab || k.Keycode is Key.Tab or Key.Backtab))
        {
            // Tab is always the decks, whatever panel is open; Shift reverses it (some platforms report that as Backtab)
            CycleDeck(k.ShiftPressed || k.Keycode == Key.Backtab || k.PhysicalKeycode == Key.Backtab ? -1 : 1);
            GetViewport()?.SetInputAsHandled();
            return;
        }
        if (RadioOpen || ScopeOpen) return; // the console and the periscope take the other keys while they are open
        if (k is { Pressed: true, Echo: false })
        {
            if (FileKey(k.PhysicalKeycode)) return;
            // at the table the number keys are answers (BriefingPanel handles them)
            if (Cycle.Phase == DayPhase.Briefing && k.PhysicalKeycode is >= Key.Key1 and <= Key.Key4) return;
            switch (k.PhysicalKeycode)
            {
                case Key.C when Planning: ToggleCare(); break;
                case Key.Enter or Key.KpEnter when CareOpen: CareOpen = false; break;
                case Key.Enter or Key.KpEnter when DutyOpen: DutyOpen = false; break;
                case Key.Enter or Key.KpEnter when GunsOpen: GunsOpen = false; break;
                case Key.Enter or Key.KpEnter when LogOpen: LogOpen = false; break;
                case Key.Enter or Key.KpEnter when PlanOpen: PlanOpen = false; break;
                case Key.B when AtInstruments: TogglePlan(); break;
                case Key.Enter or Key.KpEnter when LabOpen: LabOpen = false; break;
                case Key.J when AtInstruments: ToggleLab(); break;
                case Key.H when AtInstruments && HackLog.Known(Sim): ToggleLog(); break;
                case Key.Enter or Key.KpEnter when RouteOpen: CloseRoute(); break;
                case Key.Enter or Key.KpEnter when IntercomOpen: ToggleIntercom(); break;
                case Key.G when AtInstruments: ToggleGuns(); break;
                case Key.M: ToggleRoute(); break;
                case Key.I: ToggleIntercom(); break;
                case Key.F when Selected != null: OpenFile(Selected); break;
                case Key.Z when Planning: ToggleDuty(); break;
                case Key.T when AtInstruments: ToggleRadio(); break;
                case Key.L when AtInstruments: OpenDossier(); break;
                case Key.K when AtInstruments: OpenCodex(); break;
                case Key.V when AtInstruments: ToggleScope(); break;
                case Key.P when AtInstruments: PingRadar(); break;
                case Key.Key1: case Key.Kp1: SetDeck(0); break;
                case Key.Key2: case Key.Kp2: SetDeck(1); break;
                case Key.Key3: case Key.Kp3: SetDeck(2); break;
                case Key.Up: case Key.Pageup: SetDeck(Rooms.Main(CurrentDeck) - 1); break;
                case Key.Down: case Key.Pagedown: SetDeck(Rooms.Main(CurrentDeck) + 1); break;
                case Key.Space when AtInstruments: ToggleSilent(); break;
                case Key.Enter or Key.KpEnter when Cycle.Phase == DayPhase.Action: CarryOn(); break;
                case Key.Enter or Key.KpEnter when Planning: EndDay(); break;
                case Key.Enter or Key.KpEnter when Cycle.Phase == DayPhase.Morning: Cycle.CloseTerminal(); break;
            }
        }
        else if (e is InputEventMouseButton { Pressed: true } mb)
        {
            if (mb.ButtonIndex == MouseButton.WheelUp) View.Step(1);
            else if (mb.ButtonIndex == MouseButton.WheelDown) View.Step(-1);
            else if (mb.ButtonIndex == MouseButton.Right) Select(null);
            else if (mb.ButtonIndex == MouseButton.Left) Click(GetGlobalMousePosition(), mb.ShiftPressed);
        }
    }

    public override void _Draw() => TankRenderer.Draw(this);
}
