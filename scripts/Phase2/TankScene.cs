using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Audio;
using IronCoffin.Core;
using IronCoffin.UI;

namespace IronCoffin.Phase2;

/// <summary>Phase 2: the 3-deck stacked iso tank, turn-based. One deck rendered at a time.
/// Morning A.E.G.I.S. terminal -> paused Planning (click crew, then station) -> END DAY resolves 4 watches with event pauses.</summary>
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
    public RadioSet Radio { get; private set; }
    /// <summary>A parsed save to resume from (null = new run). See TankPersist.cs.</summary>
    public Godot.Collections.Dictionary Loaded;
    /// <summary>Raised once each morning after the terminal has its report: the autosave point.</summary>
    public Action DayStarted;
    public float Anim => _anim;

    Camera2D _cam;
    CanvasModulate _dark;
    float _anim, _shake;
    bool _over;

    public override void _Ready()
    {
        TextureFilter = TextureFilterEnum.Nearest;
        Decks = TankLayout.BuildDecks();
        Stations = TankLayout.BuildStations();
        bool loading = Loaded != null;
        Sim = loading ? new TankSim() : TankSim.FromRun(Run);
        Aegis = new AegisTerminal(Sim, Run);
        Cycle = new DayCycle(Sim, Aegis);
        Radio = new RadioSet(Sim, Run);
        Cycle.Lost += msg => Lost?.Invoke(msg);
        Cycle.ResolutionStarted += LockInPlan;
        Cycle.MorningStarted += PutCrewInBunks;
        Cycle.MorningStarted += () => { Radio.NewDay(); DayStarted?.Invoke(); };
        Cycle.BriefingStarted += GatherAtTable;
        Cycle.WatchStarted += SendToWatch;
        Cycle.WatchSettled += SettleWatch;
        Cycle.PlanningStarted += BeginPlanning;

        var humans = new List<CrewMember> { Run.Commander };
        humans.AddRange(Run.Survivors);
        var stewards = CrewRoster.Stewards();
        foreach (var h in humans) h.Speed = WalkSpeed;
        if (!loading) PlaceArrivals(humans, stewards);
        Crew.AddRange(humans);
        Crew.AddRange(stewards);
        Sim.Humans.AddRange(humans);
        Sim.Stewards.AddRange(stewards);
        Sim.StaffCount = id => Crew.Count(c => c.AssignedStation == id && c.OnStation && !c.Dormant && !c.IsDead);
        Sim.Thud += () => { _shake = 12f; Sfx?.Play("thud", 2f); };
        Sim.Ping += () => Sfx?.Play("ping", -16f);
        Sim.Logged += _ => Sfx?.Play("print", -18f);

        _dark = new CanvasModulate { Color = Colors.White };
        AddChild(_dark);
        _cam = new Camera2D { Zoom = Vector2.One };
        AddChild(_cam);
        _cam.MakeCurrent();
        AddChild(new TankHud { Tank = this });
        AddChild(new BriefingPanel { Tank = this });
        AddChild(new CarePanel { Tank = this });
        AddChild(new RadioPanel { Tank = this });
        AddChild(new TerminalOverlay { Tank = this });
        AddChild(new EventModal { Tank = this });
        if (loading) { RestoreFrom(Loaded); return; }
        SetDeck(2);
        Sim.Say("HATCH SEALED. Welcome aboard the Iron Coffin. No windows. Trust the instruments.");
        Sim.Say($"Boarded: {humans.Count} crew (incl. Commander). Abandoned at the hatch: {Run.Abandoned.Count()}.");
        Cycle.StartMorning();
    }

    /// <summary>A new run: the boarding party stands under the hull hatch, the Stewards are bolted into their bays.</summary>
    void PlaceArrivals(List<CrewMember> humans, List<CrewMember> stewards)
    {
        for (int i = 0; i < humans.Count; i++)
        {
            humans[i].PlaceAt(2, TankLayout.ArrivalCells[i % TankLayout.ArrivalCells.Length]);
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

    public override void _Process(double delta)
    {
        Tick(delta);
        float pan = 420f * Settings.PanSpeed * (float)delta / _cam.Zoom.X;
        var move = new Vector2(KeyAxis(Key.D) - KeyAxis(Key.A), KeyAxis(Key.S) - KeyAxis(Key.W));
        if (!RadioOpen) _cam.Position += move * pan; // A/D turn the dial while the console is open
        if (App.I != null) App.I.Ambience.Throttled = Sim.SilentRunning;
        _shake = Mathf.MoveToward(_shake, 0f, 30f * (float)delta);
        _cam.Offset = _shake > 0 ? new Vector2((float)GD.RandRange(-_shake, _shake), (float)GD.RandRange(-_shake, _shake)) : Vector2.Zero;
        _dark.Color = Sim.SilentRunning ? new Color(0.45f, 0.5f, 0.65f) : Colors.White;
        QueueRedraw();
    }

    static float KeyAxis(Key k) => Input.IsPhysicalKeyPressed(k) ? 1f : 0f;

    /// <summary>Advances presentation only: crew walking to planned posts, and the resolution playback.
    /// No simulation runs on a live clock; stats change only when a watch resolves.</summary>
    public void Tick(double dt)
    {
        if (_over) return;
        _anim += (float)dt;
        Cycle.Tick(dt);
        foreach (var c in Crew)
        {
            if (c.Dormant || c.IsDead) continue;
            // outside planning, posts are taken by the shift schedule (TankRoutine), not by arriving
            if (c.StepMove(dt) && c.AssignedStation != null && Planning) c.OnStation = true;
        }
        if (Cycle.Phase == DayPhase.GameOver) _over = true;
    }

    /// <summary>END DAY pressed: anyone still walking snaps to their planned post.</summary>
    void LockInPlan()
    {
        foreach (var c in Crew.Where(c => !c.Dormant))
            if (c.FinishPath() && c.AssignedStation != null) c.OnStation = true;
        Hint = "";
        CareOpen = RadioOpen = false;
    }

    public void EndDay()
    {
        if (!Cycle.ExecuteShift()) return;
        Sfx?.Play("klaxon", -10f, 0.7f);
    }

    // ---------- Commands ----------
    public void SetDeck(int d)
    {
        CurrentDeck = Mathf.Clamp(d, 0, Decks.Count - 1);
        var g = Decks[CurrentDeck];
        // nudge right/down so the left floor panel and right terminal panel frame the deck
        _cam.Position = Iso.ToScreen(new Vector2((g.Width - 1) / 2f, (g.Height - 1) / 2f)) + new Vector2(0, 30);
        // at breakfast the right side of the screen is the conversation, so frame the deck to the left of it
        bool talk = Cycle.Phase == DayPhase.Briefing;
        _cam.Zoom = Vector2.One; // 1:1 keeps the pixel art crisp
        if (talk) _cam.Position += new Vector2(285, 0);
        Sfx?.Play("click");
    }

    public void Select(CrewMember c)
    {
        Selected = c;
        if (c == null) { Hint = ""; return; }
        Hint = $"{c.Name.ToUpper()} SELECTED - click a station (any deck: 1/2/3 to switch).";
        Sfx?.Play(c.IsSteward ? "stewardhum" : "click", c.IsSteward ? -10f : -6f);
    }

    public Station StationById(string id) => Stations.First(s => s.Id == id);

    /// <summary>Send a crewmate or Steward to staff a station. Paths across decks via the lift shaft.</summary>
    public bool Assign(CrewMember c, Station s)
    {
        if (c == null || s == null) return false;
        if (!Planning) { Refuse("Orders are given during PLANNING."); return false; }
        if (c.IsSteward && !Sim.StewardsObeyCommander) { Refuse($"{c.Name}: 'COMMANDER AUTHORITY REVOKED BY A.E.G.I.S.'"); return false; }
        if (c.Dormant) { Refuse($"{c.Name} is dormant. Swap in a battery."); return false; }
        if (c.IsDead) { Refuse($"{c.Name} is dead."); return false; }
        if (c.IsSteward && s.Living) { Refuse("Stewards don't sleep, wash or eat."); return false; }
        if (c.Resentment >= 85f && !s.Living) { Refuse($"{c.Name}: 'Find someone else.' (resentment {c.Resentment:0})"); return false; }
        if (s.StewardDock && !c.IsSteward) { Refuse("Steward bays only fit Stewards."); return false; }
        var taken = Crew.Where(o => o != c && o.AssignedStation == s.Id).Select(o => o.Post?.Cell ?? o.Cell).ToHashSet();
        var free = s.Access.Where(a => !taken.Contains(a)).ToList();
        if (free.Count == 0) { Refuse($"{s.Name} is fully staffed."); return false; }
        var goal = free.OrderBy(a => Mathf.Abs(a.X - c.Cell.X) + Mathf.Abs(a.Y - c.Cell.Y) + Mathf.Abs(s.Deck - c.Deck) * 20).First();
        var target = GridPos.Of(s.Deck, goal);
        c.AssignedStation = s.Id;
        c.Post = target;
        c.OnStation = false;
        if (c.GridPos == target) { c.Stop(); c.OnStation = true; return true; }
        var path = Pathfinder.FindPath(Decks, c.GridPos, target);
        if (path.Count == 0) { c.AssignedStation = null; c.Post = null; Refuse("No path to that station."); return false; }
        c.SetPath(path);
        Sfx?.Play(c.IsSteward ? "servo" : "bark", -10f, c.IsSteward ? 1f : 1.3f);
        Hint = $"{c.Name.ToUpper()} -> {s.Name} (deck {s.Deck + 1}).";
        return true;
    }

    public bool MoveTo(CrewMember c, GridPos target)
    {
        if (c == null || !Planning || c.Dormant || c.IsDead || (c.IsSteward && !Sim.StewardsObeyCommander)) return false;
        var path = Pathfinder.FindPath(Decks, c.GridPos, target);
        if (path.Count == 0) return false;
        c.AssignedStation = null;
        c.Post = null;
        c.OnStation = false;
        c.SetPath(path);
        return true;
    }

    public void ToggleSilent()
    {
        if (!Planning) return;
        Sim.ToggleSilentRunning();
        Sfx?.Play("toggle", -4f);
        if (Sim.SilentRunning) RadioOpen = false;
    }

    public void ToggleRadio()
    {
        if (!Planning) return;
        RadioOpen = !RadioOpen;
        if (RadioOpen) CareOpen = false;
        Sfx?.Play("toggle", -6f);
    }

    void Refuse(string msg) { Hint = msg; Sfx?.Play("denied"); }

    // ---------- Input ----------
    public override void _UnhandledInput(InputEvent e)
    {
        if (_over || Cycle.Phase == DayPhase.Event || RadioOpen) return; // the console takes the keys while it is open
        if (e is InputEventKey { Pressed: true, Echo: false } k)
        {
            // at the table 1-3 are answers (BriefingPanel handles them)
            if (Cycle.Phase == DayPhase.Briefing && k.PhysicalKeycode is >= Key.Key1 and <= Key.Key3) return;
            switch (k.PhysicalKeycode)
            {
                case Key.C when Planning: CareOpen = !CareOpen; Sfx?.Play("toggle", -8f); break;
                case Key.Enter or Key.KpEnter when CareOpen: CareOpen = false; break;
                case Key.T when Planning: ToggleRadio(); break;
                case Key.Key1: case Key.Kp1: SetDeck(0); break;
                case Key.Key2: case Key.Kp2: SetDeck(1); break;
                case Key.Key3: case Key.Kp3: SetDeck(2); break;
                case Key.Up: case Key.Pageup: SetDeck(CurrentDeck - 1); break;
                case Key.Down: case Key.Pagedown: SetDeck(CurrentDeck + 1); break;
                case Key.Space when Planning: ToggleSilent(); break;
                case Key.Enter or Key.KpEnter when Planning: EndDay(); break;
                case Key.Enter or Key.KpEnter when Cycle.Phase == DayPhase.Morning: Cycle.CloseTerminal(); break;
            }
        }
        else if (e is InputEventMouseButton { Pressed: true } mb)
        {
            float step = 1f + 0.1f * Settings.ZoomSpeed;
            if (mb.ButtonIndex == MouseButton.WheelUp) _cam.Zoom = (_cam.Zoom * step).Clamp(Vector2.One * 0.6f, Vector2.One * 3f);
            else if (mb.ButtonIndex == MouseButton.WheelDown) _cam.Zoom = (_cam.Zoom / step).Clamp(Vector2.One * 0.6f, Vector2.One * 3f);
            else if (mb.ButtonIndex == MouseButton.Right) Select(null);
            else if (mb.ButtonIndex == MouseButton.Left) Click(GetGlobalMousePosition());
        }
    }

    public void Click(Vector2 world)
    {
        // crew hit-test in screen space (capsules stand above their feet)
        var hit = Crew.Where(c => c.Deck == CurrentDeck)
            .OrderBy(c => (Iso.ToScreen(c.Pos) + new Vector2(0, -16)).DistanceTo(world))
            .FirstOrDefault(c => (Iso.ToScreen(c.Pos) + new Vector2(0, -16)).DistanceTo(world) < 22f);
        if (hit != null) { Select(hit); return; }
        if (!Planning || CareOpen) return;
        var cell = Iso.ToCell(world);
        var grid = Decks[CurrentDeck];
        var st = TankLayout.StationAt(Stations, CurrentDeck, cell, grid)
                 ?? Stations.FirstOrDefault(s => s.Deck == CurrentDeck && s.Access.Contains(cell));
        if (Selected == null) { if (st?.Id == "radio") ToggleRadio(); return; } // nobody picked: clicking the set opens it
        if (st != null) { Assign(Selected, st); return; }
        if (grid.Walkable(cell) && MoveTo(Selected, GridPos.Of(CurrentDeck, cell)))
            Hint = $"{Selected.Name.ToUpper()} moving (off station).";
    }

    public override void _Draw() => TankRenderer.Draw(this);
}
