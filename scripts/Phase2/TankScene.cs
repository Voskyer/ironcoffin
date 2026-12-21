using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Audio;
using IronCoffin.Core;
using IronCoffin.UI;

namespace IronCoffin.Phase2;

/// <summary>Phase 2: the 3-deck stacked iso tank. One deck rendered at a time; click crew, then click a station.</summary>
public partial class TankScene : Node2D
{
    public GameState Run;
    public Sfx Sfx;
    public event Action<string> Lost;

    public List<DeckGrid> Decks { get; private set; }
    public List<Station> Stations { get; private set; }
    public TankSim Sim { get; private set; }
    public MotherTerminal Mother { get; private set; }
    public int CurrentDeck { get; private set; } = 2;
    public CrewMember Selected { get; private set; }
    public readonly List<CrewMember> Crew = new(); // humans first, then stewards
    public string Hint = "";
    public float Anim => _anim;

    Camera2D _cam;
    CanvasModulate _dark;
    float _anim, _shake;
    bool _over;

    public override void _Ready()
    {
        Decks = TankLayout.BuildDecks();
        Stations = TankLayout.BuildStations();
        Sim = TankSim.FromRun(Run);
        Mother = new MotherTerminal(Sim, Run);

        var humans = new List<CrewMember> { Run.Commander };
        humans.AddRange(Run.Survivors);
        for (int i = 0; i < humans.Count; i++)
        {
            humans[i].PlaceAt(2, TankLayout.ArrivalCells[i % TankLayout.ArrivalCells.Length]);
            humans[i].Speed = 4f;
            humans[i].AssignedStation = null;
            humans[i].OnStation = false;
        }
        var stewards = CrewRoster.Stewards();
        for (int i = 0; i < stewards.Count; i++)
        {
            var bay = Stations.First(s => s.Id == (i == 0 ? "bay1" : "bay2"));
            stewards[i].PlaceAt(bay.Deck, bay.Access[0]);
            stewards[i].AssignedStation = bay.Id;
            stewards[i].OnStation = true;
        }
        Crew.AddRange(humans);
        Crew.AddRange(stewards);
        Sim.Humans.AddRange(humans);
        Sim.Stewards.AddRange(stewards);
        Sim.StaffCount = id => Crew.Count(c => c.AssignedStation == id && c.OnStation && !c.Dormant);
        Sim.Thud += () => { _shake = 10f; Sfx?.Play("thud", 2f); };
        Sim.Ping += () => Sfx?.Play("ping", -16f);
        Sim.Logged += _ => Sfx?.Play("print", -18f);

        _dark = new CanvasModulate { Color = Colors.White };
        AddChild(_dark);
        _cam = new Camera2D { Zoom = new Vector2(1.3f, 1.3f) };
        AddChild(_cam);
        _cam.MakeCurrent();
        AddChild(new TankHud { Tank = this });
        SetDeck(2);
        Sim.Say("HATCH SEALED. Welcome aboard the Iron Coffin. No windows. Trust the instruments.");
        Sim.Say($"Boarded: {humans.Count} crew (incl. Commander). Abandoned: {Run.Abandoned.Count()}.");
    }

    public override void _Process(double delta)
    {
        Tick(delta);
        float pan = 420f * (float)delta / _cam.Zoom.X;
        var move = new Vector2(KeyAxis(Key.D) - KeyAxis(Key.A), KeyAxis(Key.S) - KeyAxis(Key.W));
        _cam.Position += move * pan;
        _shake = Mathf.MoveToward(_shake, 0f, 30f * (float)delta);
        _cam.Offset = _shake > 0 ? new Vector2((float)GD.RandRange(-_shake, _shake), (float)GD.RandRange(-_shake, _shake)) : Vector2.Zero;
        _dark.Color = Sim.SilentRunning ? new Color(0.45f, 0.5f, 0.65f) : Colors.White;
        QueueRedraw();
    }

    static float KeyAxis(Key k) => Input.IsPhysicalKeyPressed(k) ? 1f : 0f;

    public void Tick(double dt)
    {
        if (_over) return;
        float fdt = (float)dt;
        _anim += fdt;
        Sim.Tick(fdt);
        Mother.Tick(fdt);
        foreach (var c in Crew)
        {
            if (c.Dormant) continue;
            if (c.StepMove(dt) && c.AssignedStation != null)
            {
                c.OnStation = true;
                var st = Stations.First(s => s.Id == c.AssignedStation);
                Sim.Say($"{c.Name} is manning the {st.Name}.");
            }
        }
        if (Sim.Hull <= 0f)
        {
            _over = true;
            Lost?.Invoke("THE HULL HAS FAILED.\nThe Iron Coffin lived up to its name.");
        }
    }

    // ---------- Commands ----------
    public void SetDeck(int d)
    {
        CurrentDeck = Mathf.Clamp(d, 0, Decks.Count - 1);
        var g = Decks[CurrentDeck];
        // nudge right/down so the left floor panel and right terminal panel frame the deck
        _cam.Position = Iso.ToScreen(new Vector2((g.Width - 1) / 2f, (g.Height - 1) / 2f)) + new Vector2(40, 10);
        Sfx?.Play("click");
    }

    public void Select(CrewMember c)
    {
        Selected = c;
        if (c == null) { Hint = ""; return; }
        Hint = $"{c.Name.ToUpper()} SELECTED - click a station (any deck: 1/2/3 to switch).";
        Sfx?.Play("click");
    }

    public Station StationById(string id) => Stations.First(s => s.Id == id);

    /// <summary>Send a crewmate or Steward to staff a station. Paths across decks via the lift shaft.</summary>
    public bool Assign(CrewMember c, Station s)
    {
        if (c == null || s == null) return false;
        if (c.IsSteward && !Sim.StewardsObeyCommander) { Refuse($"{c.Name}: 'COMMANDER AUTHORITY REVOKED BY M.O.T.H.E.R.'"); return false; }
        if (c.Dormant) { Refuse($"{c.Name} is dormant. Swap in a battery."); return false; }
        if (s.StewardDock && !c.IsSteward) { Refuse("Steward bays only fit Stewards."); return false; }
        var taken = Crew.Where(o => o != c && o.AssignedStation == s.Id).Select(o => o.Destination?.Cell ?? o.Cell).ToHashSet();
        var free = s.Access.Where(a => !taken.Contains(a)).ToList();
        if (free.Count == 0) { Refuse($"{s.Name} is fully staffed."); return false; }
        var goal = free.OrderBy(a => Mathf.Abs(a.X - c.Cell.X) + Mathf.Abs(a.Y - c.Cell.Y) + Mathf.Abs(s.Deck - c.Deck) * 20).First();
        var target = GridPos.Of(s.Deck, goal);
        c.AssignedStation = s.Id;
        c.OnStation = false;
        if (c.GridPos == target) { c.Stop(); c.OnStation = true; return true; }
        var path = Pathfinder.FindPath(Decks, c.GridPos, target);
        if (path.Count == 0) { c.AssignedStation = null; Refuse("No path to that station."); return false; }
        c.SetPath(path);
        Sfx?.Play("bark", -10f, 1.3f);
        Hint = $"{c.Name.ToUpper()} -> {s.Name} (deck {s.Deck + 1}).";
        return true;
    }

    public bool MoveTo(CrewMember c, GridPos target)
    {
        if (c == null || c.Dormant || (c.IsSteward && !Sim.StewardsObeyCommander)) return false;
        var path = Pathfinder.FindPath(Decks, c.GridPos, target);
        if (path.Count == 0) return false;
        c.AssignedStation = null;
        c.OnStation = false;
        c.SetPath(path);
        return true;
    }

    void Refuse(string msg) { Hint = msg; Sfx?.Play("denied"); }

    public string Fire()
    {
        var msg = Sim.Fire();
        Sim.Say(msg);
        Sfx?.Play(msg.StartsWith("SCOPE") || msg.StartsWith("GUNS") || msg.StartsWith("NO ") ? "denied" : "fire");
        if (!msg.StartsWith("SCOPE") && !msg.StartsWith("GUNS") && !msg.StartsWith("NO ")) _shake = 6f;
        return msg;
    }

    // ---------- Input ----------
    public override void _UnhandledInput(InputEvent e)
    {
        if (_over) return;
        if (e is InputEventKey { Pressed: true, Echo: false } k)
        {
            switch (k.PhysicalKeycode)
            {
                case Key.Key1: case Key.Kp1: SetDeck(0); break;
                case Key.Key2: case Key.Kp2: SetDeck(1); break;
                case Key.Key3: case Key.Kp3: SetDeck(2); break;
                case Key.Up: case Key.Pageup: SetDeck(CurrentDeck - 1); break;
                case Key.Down: case Key.Pagedown: SetDeck(CurrentDeck + 1); break;
                case Key.Space: Sim.ToggleSilentRunning(); Sfx?.Play("hum"); break;
                case Key.F: Fire(); break;
                case Key.Escape: Select(null); break;
            }
        }
        else if (e is InputEventMouseButton { Pressed: true } mb)
        {
            if (mb.ButtonIndex == MouseButton.WheelUp) _cam.Zoom = (_cam.Zoom * 1.1f).Clamp(Vector2.One * 0.6f, Vector2.One * 3f);
            else if (mb.ButtonIndex == MouseButton.WheelDown) _cam.Zoom = (_cam.Zoom / 1.1f).Clamp(Vector2.One * 0.6f, Vector2.One * 3f);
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
        if (Selected == null) return;
        var cell = Iso.ToCell(world);
        var grid = Decks[CurrentDeck];
        var st = TankLayout.StationAt(Stations, CurrentDeck, cell, grid)
                 ?? Stations.FirstOrDefault(s => s.Deck == CurrentDeck && s.Access.Contains(cell));
        if (st != null) { Assign(Selected, st); return; }
        if (grid.Walkable(cell) && MoveTo(Selected, GridPos.Of(CurrentDeck, cell)))
            Hint = $"{Selected.Name.ToUpper()} moving (off station).";
    }

    public override void _Draw() => TankRenderer.Draw(this);
}
