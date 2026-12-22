using System;
using System.Linq;
using Godot;
using IronCoffin.Audio;
using IronCoffin.Core;

namespace IronCoffin.Mercy;

/// <summary>Ninety seconds inside the Small Mercy, played like the scramble on the ship: the Commander runs, [E] is held to work, and the hatch
/// shuts at zero. It opens on a short card so that nobody is dropped into a running clock. The rules are MercyRun's; this is eyes, ears and keys.</summary>
public partial class MercyScene : Node2D
{
    public MercyRun Run;
    public Sfx Sfx;
    /// <summary>The hatch is shut, one way or the other.</summary>
    public event Action<MercyResult> Finished;
    /// <summary>The checks drive the Commander with these.</summary>
    public Vector2? DebugMove;
    public bool DebugHold;

    public string Flash { get; private set; } = "";
    public float FlashFor { get; private set; }
    public float Anim { get; private set; }
    public float Glow => Run.Started ? AlertGlow.Level(MercyRun.Duration - Run.TimeLeft + 0.01f, 1f - Run.TimeLeft / MercyRun.Duration) : 0.25f;
    Camera2D _cam;
    CanvasModulate _lamps;
    float _shake, _spark, _stepIn = 4f, _closing = -1f;
    bool _alone;

    public override void _Ready()
    {
        TextureFilter = TextureFilterEnum.Nearest;
        Sfx ??= App.I?.Sfx;
        _alone = Run == null; // opened by itself with F6: a different wreck every time
        Run ??= new MercyRun(new[] { "reyes", "tanaka" }, MercyRoll.Force ?? MercyRoll.Of((int)(GD.Randi() & 0x7fffffff)));
        Run.Said += Say;
        Run.Heard += (name, db, pitch) => Sfx?.Play(name, db, pitch);
        Run.Shook += () => _shake = 9f * Settings.Rumble;
        Run.Ended += () => { _closing = 1.2f; Sfx?.Play("slam", 0f); Sfx?.Hush(0.3f, "mercy_torch"); };
        _cam = new Camera2D { Zoom = new Vector2(1.5f, 1.5f), PositionSmoothingEnabled = true, PositionSmoothingSpeed = 8f, Position = Iso.ToScreen(Run.Cmdr.Pos) };
        AddChild(_cam);
        _cam.MakeCurrent();
        AddChild(_lamps = new CanvasModulate());
        AddChild(new MercyHud { Scene = this });
    }

    void Say(string text) { Flash = text; FlashFor = 4.5f; }

    public void Begin()
    {
        if (Run.Started) return;
        Run.Start();
        Sfx?.Play("klaxon", -8f, 0.8f);
    }

    public override void _Process(double delta)
    {
        Tick((float)delta);
        _lamps.Color = AlertGlow.Tint(Glow) * new Color(0.82f, 0.8f, 0.78f);
        _shake = Settings.Rumble <= 0f ? 0f : Mathf.MoveToward(_shake, 0f, 22f * (float)delta);
        _cam.Offset = _shake > 0f ? new Vector2((float)GD.RandRange(-_shake, _shake), (float)GD.RandRange(-_shake, _shake)) : Vector2.Zero; // HULL RUMBLE at OFF: no movement at all
        QueueRedraw();
    }

    public void Tick(float dt)
    {
        Anim += dt;
        FlashFor = Mathf.Max(0f, FlashFor - dt);
        if (_closing >= 0f)
        {
            if (_alone) return; // it stays on the last picture, with the count, until [Enter]
            if ((_closing -= dt) < 0f && Finished is { } done) { Finished = null; done(Run.Result); }
            return;
        }
        bool hold = DebugHold || Input.IsPhysicalKeyPressed(Key.E) || Input.IsPhysicalKeyPressed(Key.Space);
        var from = Run.Cmdr.Pos;
        Run.Tick(dt, ReadMove(), hold);
        Pose(Run.Cmdr, Run.Working != null, Run.Cmdr.Pos != from, dt);
        for (int i = 0; i < Run.Party.Count; i++) Pose(Run.Party[i], Run.AtDoor(i) && !Run.DoorOpen, Run.Party[i].IsMoving, dt);
        Sounds(dt);
        if (_cam != null) _cam.Position = Iso.ToScreen(Run.Cmdr.Pos);
    }

    static void Pose(CrewMember c, bool working, bool moving, float dt)
    {
        if (working && !moving && c.Id != "hale") c.Face(MercyPlan.Door - c.Pos);
        c.Anim.Tick(new CrewPose(working ? CrewAction.OperateStation : moving ? CrewAction.Walk : CrewAction.Idle, c.Facing, c.Pos), 0, dt);
    }

    /// <summary>The torch while the door is being cut, and now and then the thing outside putting a foot down, further off each time.</summary>
    void Sounds(float dt)
    {
        if (!Run.Started || Sfx == null) return;
        Sfx.Loop("mercy_torch", Run.DoorOpen ? 0f : Mathf.Min(0.5f, Run.DoorRate * 0.12f));
        if ((_stepIn -= dt) > 0f) return;
        _stepIn = 9f; // its stride, from the cards
        float gone = 1f - Run.TimeLeft / MercyRun.Duration;
        Sfx.Play("mercy_step", -4f - 16f * gone, 0.9f);
        _shake = Mathf.Max(_shake, 5f * (1f - gone) * Settings.Rumble);
    }

    Vector2 ReadMove()
    {
        if (DebugMove.HasValue) return DebugMove.Value;
        float Axis(Key a, Key b) => Input.IsPhysicalKeyPressed(a) || Input.IsPhysicalKeyPressed(b) ? 1f : 0f;
        var screen = new Vector2(Axis(Key.D, Key.Right) - Axis(Key.A, Key.Left), Axis(Key.S, Key.Down) - Axis(Key.W, Key.Up));
        return screen == Vector2.Zero ? Vector2.Zero : Iso.ToGrid(new Vector2(screen.X * Iso.TileW / 2f, screen.Y * Iso.TileH)).Normalized();
    }

    /// <summary>What [E] would do here, for the line at the bottom of the screen.</summary>
    public string Prompt
    {
        get
        {
            var r = Run;
            if (!r.Started) return "[E] / [ENTER] / CLICK   GO IN";
            if (r.Done) return _alone ? $"{r.Result.Saved.Count} OF {r.Result.Alive.Count} WHO WERE ALIVE ARE OUT{(r.Result.Dragged ? ", AND YOU WERE DRAGGED" : "")}.   [ENTER] ANOTHER WRECK" : "";
            if (r.Carried != null) return r.InHatch(r.Cmdr.Pos) ? "" : "CARRYING MARROW. GET HER TO THE HATCH.";
            if (r.Near is { } job) return $"HOLD [E]  {job.Need}";
            if (r.NearLoot is { Def: var d }) return r.Carry.CanAdd(d) ? $"[E] GRAB {d.Name.ToUpper()}  ({d.Slots} SLOT{(d.Slots > 1 ? "S" : "")})" : $"{d.Name.ToUpper()}: NEEDS {d.Slots} SLOTS, {r.Carry.FreeSlots} FREE   [Q] PUT EVERYTHING DOWN";
            if (r.NearDoor) return "HOLD [E]  HELP CUT THE LIFT DOOR";
            return r.InHatch(r.Cmdr.Pos) ? r.Wait is { Length: > 0 } why ? why : "[ENTER] SHUT THE HATCH AND GO" : !r.DoorOpen ? "THE LIFT DOOR IS BEING CUT. HELP WITH IT, OR SEE WHAT IS ON THIS SIDE." : "";
        }
    }

    public override void _UnhandledInput(InputEvent e)
    {
        bool enter = e is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Enter or Key.KpEnter };
        if (_closing >= 0f) { if (_alone && enter) GetTree().ReloadCurrentScene(); return; }
        if (!Run.Started)
        {
            if (enter || e is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.E or Key.Space } or InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) Begin();
            return;
        }
        if (enter && !Run.Seal()) Sfx?.Play("denied");
        else if (e is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Q }) Run.PutDown();
        else if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
        {
            var at = Iso.ToGrid(GetGlobalMousePosition());
            if (Run.Loot.Where(l => at.DistanceTo(l.Cell) < 0.8f).OrderBy(l => at.DistanceTo(l.Cell)).FirstOrDefault() is { } it && !Run.Take(it) && Run.Cmdr.Pos.DistanceTo(it.Cell) >= MercyRun.Reach) Say("TOO FAR. GET CLOSER.");
        }
    }

    public override void _ExitTree() => Sfx?.Loop("mercy_torch", 0f);

    public override void _Draw() => MercyRenderer.Draw(this);
}
