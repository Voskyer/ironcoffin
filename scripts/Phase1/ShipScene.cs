using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Audio;
using IronCoffin.Core;

namespace IronCoffin.Phase1;

public sealed class WorldItem
{
    public ItemDef Def;
    public Vector2I Cell;
}

/// <summary>Phase 1: the 90-second scramble across the isometric ship deck. A new run opens with the cold open (Prologue.cs), during
/// which the clock stands at 90 and nothing can be touched.</summary>
public partial class ShipScene : Node2D
{
    public const float Duration = 90f;
    const float Reach = 1.6f;

    public GameState State;
    public Sfx Sfx;
    public event Action<bool> Finished; // arg: commander made it aboard

    public DeckGrid Grid { get; private set; }
    public readonly CarryInventory Carry = new();
    public readonly List<WorldItem> Loot = new();
    public float TimeLeft { get; private set; } = Duration;
    public bool Done { get; private set; }
    public string Prompt { get; private set; } = "";
    public string Flash { get; private set; } = "";
    public float FlashTime;
    /// <summary>Play the cold open before the clock starts (a new run from the menu; not a restart).</summary>
    public bool ColdOpen;
    /// <summary>The cold open while it is running, else null.</summary>
    public Prologue Opening { get; private set; }
    public Vector2? DebugMove; // smoke tests drive the Commander with this

    CrewMember Cmdr => State.Commander;
    IReadOnlyList<DeckGrid> _decks;
    Camera2D _cam;
    CanvasModulate _lamps;
    ShipHud _hud;
    float _pulseTimer, _anim;
    int _hatchSlot;
    readonly HashSet<Vector2I> _slots = new();

    public override void _Ready()
    {
        TextureFilter = TextureFilterEnum.Nearest;
        Grid = ShipLayout.Build();
        _decks = new[] { Grid };
        Cmdr.PlaceAt(0, ShipLayout.CommanderSpawn);
        foreach (var c in State.Crew) c.PlaceAt(0, ShipLayout.CrewSpawn(c.Id));
        foreach (var (id, cell) in ShipLayout.Loot) Loot.Add(new WorldItem { Def = Items.Get(id), Cell = cell });

        _cam = new Camera2D { Zoom = new Vector2(1.5f, 1.5f), PositionSmoothingEnabled = true, PositionSmoothingSpeed = 8f };
        AddChild(_cam);
        _cam.MakeCurrent();
        _cam.Position = Iso.ToScreen(Cmdr.Pos);
        AddChild(_lamps = new CanvasModulate { Color = Colors.White });
        _hud = new ShipHud { Ship = this };
        AddChild(_hud);
        if (ColdOpen && PrologueData.Beats.Count > 0)
        {
            Opening = new Prologue(State);
            AddChild(new UI.PrologueView { Ship = this });
            Watch();
        }
        else BeginCountdown();
    }

    /// <summary>The alarm goes and the 90 seconds start.</summary>
    void BeginCountdown()
    {
        Opening = null;
        Say("EMERGENCY CALL - SECTOR 9. ALL HANDS TO THE DROP HATCH.");
        Sfx?.Play("klaxon", -4f);
        if (_cam == null) return;
        _cam.Position = Iso.ToScreen(Cmdr.Pos);
        _cam.ResetSmoothing();
    }

    /// <summary>Point the camera at the scene of the cold open, cutting (not panning) when the scene changes.</summary>
    void Watch()
    {
        var want = Iso.ToScreen(Opening.Beat.Focus);
        if (_cam.Position == want) return;
        _cam.Position = want;
        _cam.ResetSmoothing();
        if (Opening.Beat.Alarm) Sfx?.Play("klaxon", -12f, 0.8f);
    }

    public void SkipOpening() { if (Opening != null) { Opening.Skip(); BeginCountdown(); } }

    /// <summary>[A] or the key on screen: the cold open goes on by itself, or waits for the player. Remembered with the options.</summary>
    public void ToggleAuto()
    {
        Settings.AutoProceed = !Settings.AutoProceed;
        Settings.Commit();
        Sfx?.Play("toggle", -6f);
    }

    void PlayOpening(float dt)
    {
        Opening.Tick(dt);
        if (Opening.Done) { BeginCountdown(); return; }
        Watch();
        foreach (var c in State.Crew.Prepend(Cmdr)) c.Anim.Tick(Opening.Pose(c), 0, dt);
    }

    public override void _Process(double delta)
    {
        Tick(delta);
        _lamps.Color = AlertGlow.Tint(Glow);
        QueueRedraw();
    }

    public void Tick(double dt)
    {
        if (Done) return;
        float fdt = (float)dt;
        _anim += fdt;
        if (Opening != null) { PlayOpening(fdt); return; }
        TimeLeft = Mathf.Max(0f, TimeLeft - fdt);
        FlashTime = Mathf.Max(0f, FlashTime - fdt);

        MoveCommander(fdt);
        UpdateCrew(dt);
        // only actual ground covered plays the run: pushing against a wall stands still
        Cmdr.Anim.Tick(new CrewPose(CrewAction.Walk, Cmdr.Facing, Cmdr.Pos), 0, fdt);
        foreach (var c in State.Crew)
            c.Anim.Tick(new CrewPose(c.IsMoving ? CrewAction.Walk : CrewAction.Idle, c.Facing, c.Pos), 0, fdt);
        if (InHatch(Cmdr.Cell) && Carry.UsedSlots > 0) BankCarried();
        UpdatePrompt();
        PulseAudio(fdt);
        if (_cam != null) _cam.Position = Iso.ToScreen(Cmdr.Pos);

        if (TimeLeft <= 0f) Seal();
    }

    // ---------- Commander ----------
    Vector2 ReadMove()
    {
        if (DebugMove.HasValue) return DebugMove.Value;
        float up = KeyAxis(Godot.Key.W, Godot.Key.Up), down = KeyAxis(Godot.Key.S, Godot.Key.Down);
        float left = KeyAxis(Godot.Key.A, Godot.Key.Left), right = KeyAxis(Godot.Key.D, Godot.Key.Right);
        var screen = new Vector2(right - left, down - up);
        if (screen == Vector2.Zero) return Vector2.Zero;
        // screen-space intent -> grid-space direction (2:1 iso)
        var g = Iso.ToGrid(new Vector2(screen.X * Iso.TileW / 2f, screen.Y * Iso.TileH));
        return g.Normalized();
    }

    static float KeyAxis(Godot.Key a, Godot.Key b) => Input.IsPhysicalKeyPressed(a) || Input.IsPhysicalKeyPressed(b) ? 1f : 0f;

    void MoveCommander(float dt)
    {
        var dir = ReadMove();
        if (dir == Vector2.Zero) return;
        Cmdr.Face(dir);
        var step = dir * Cmdr.Speed * dt;
        var p = Cmdr.Pos;
        if (Free(new Vector2(p.X + step.X, p.Y))) p.X += step.X;
        if (Free(new Vector2(p.X, p.Y + step.Y))) p.Y += step.Y;
        Cmdr.Pos = p;
    }

    bool Free(Vector2 g)
    {
        const float r = 0.28f;
        foreach (var o in new[] { new Vector2(-r, -r), new Vector2(r, -r), new Vector2(-r, r), new Vector2(r, r) })
            if (!Grid.Walkable(Iso.Round(g + o))) return false;
        return true;
    }

    public bool InHatch(Vector2I cell) => Grid.At(cell) == 'H';

    // ---------- Crew ----------
    void UpdateCrew(double dt)
    {
        foreach (var c in State.Crew)
        {
            switch (c.Status)
            {
                case CrewStatus.Waking:
                    c.WakeDelay -= (float)dt;
                    if (c.WakeDelay <= 0f) SendToHatch(c);
                    break;
                case CrewStatus.Running:
                    if (c.StepMove(dt) || (!c.IsMoving && InHatch(c.Cell)))
                    {
                        c.Status = CrewStatus.Boarded;
                        Say($"{c.Name.ToUpper()} IS ABOARD.");
                        Sfx?.Play("bank", -8f, 0.8f);
                    }
                    break;
            }
        }
    }

    void SendToHatch(CrewMember c)
    {
        var slot = _hatchSlot < ShipLayout.HatchSlots.Length ? ShipLayout.HatchSlots[_hatchSlot] : _decks[0].Nearest(ShipLayout.HatchSlots, _slots.Contains);
        _hatchSlot++; _slots.Add(slot);
        var path = Pathfinder.FindPath(_decks, c.GridPos, GridPos.Of(0, slot));
        c.SetPath(path);
        c.Status = CrewStatus.Running;
        c.Speed = 3.6f;
    }

    public void Wake(CrewMember c)
    {
        if (c.Status is not (CrewStatus.Asleep or CrewStatus.Lax)) return;
        c.Status = CrewStatus.Waking;
        c.WakeDelay = c.Idle.Contains("asleep") || c.Idle.Contains("snoring") ? 0.8f : 0.4f;
        Say($"\"{c.Name.Split(' ')[0].ToUpper()}! ON YOUR FEET - HATCH, NOW!\"");
        Sfx?.Play("bark", -2f);
    }

    // ---------- Interaction ----------
    public object NearestInteractable()
    {
        object best = null;
        float bestD = Reach;
        foreach (var c in State.Crew.Where(c => c.Status is CrewStatus.Asleep or CrewStatus.Lax))
        {
            float d = c.Pos.DistanceTo(Cmdr.Pos);
            if (d < bestD) { bestD = d; best = c; }
        }
        foreach (var it in Loot)
        {
            float d = new Vector2(it.Cell.X, it.Cell.Y).DistanceTo(Cmdr.Pos);
            if (d < bestD - 0.2f) { bestD = d; best = it; }
        }
        return best;
    }

    public void Interact() => Use(NearestInteractable());

    void Use(object target)
    {
        switch (target)
        {
            case CrewMember c: Wake(c); break;
            case WorldItem it: TryPickUp(it); break;
        }
    }

    public bool TryPickUp(WorldItem it)
    {
        if (!Carry.TryAdd(it.Def))
        {
            Say($"NO ROOM: {it.Def.Name.ToUpper()} NEEDS {it.Def.Slots} SLOTS ({Carry.FreeSlots} FREE).");
            Sfx?.Play("denied");
            return false;
        }
        Loot.Remove(it);
        Sfx?.Play("pickup");
        return true;
    }

    void BankCarried()
    {
        var items = Carry.TakeAll();
        foreach (var it in items) State.Bank(it);
        Say($"BANKED {items.Count} ITEM(S) THROUGH THE HATCH.");
        Sfx?.Play("bank");
    }

    void UpdatePrompt()
    {
        Prompt = NearestInteractable() switch
        {
            CrewMember c => $"[E] BARK ORDERS AT {c.Name.ToUpper()} ({c.Idle})",
            WorldItem it => Carry.CanAdd(it.Def)
                ? $"[E] GRAB {it.Def.Name.ToUpper()}  ({it.Def.Slots} SLOT{(it.Def.Slots > 1 ? "S" : "")})"
                : $"{it.Def.Name.ToUpper()} - NEEDS {it.Def.Slots} SLOTS, {Carry.FreeSlots} FREE",
            _ => InHatch(Cmdr.Cell) ? "[ENTER] SEAL THE HATCH EARLY" : "",
        };
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (Done) return;
        if (Opening != null)
        {
            if (e is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Godot.Key.A }) ToggleAuto();
            else if (e is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Godot.Key.Enter or Godot.Key.KpEnter }) SkipOpening();
            else if (e is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Godot.Key.E or Godot.Key.Space or Godot.Key.Right } or InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) Opening.Advance();
            return;
        }
        if (e is InputEventKey { Pressed: true, Echo: false } k)
        {
            if (k.PhysicalKeycode == Godot.Key.E) Interact();
            else if (k.PhysicalKeycode is Godot.Key.Enter or Godot.Key.KpEnter && InHatch(Cmdr.Cell)) Seal();
        }
        else if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
        {
            var g = Iso.ToGrid(GetGlobalMousePosition());
            object hit = State.Crew.FirstOrDefault(c => c.Status is CrewStatus.Asleep or CrewStatus.Lax && c.Pos.DistanceTo(g) < 0.8f);
            hit ??= Loot.FirstOrDefault(i => new Vector2(i.Cell.X, i.Cell.Y).DistanceTo(g) < 0.7f);
            if (hit != null)
            {
                var at = hit is CrewMember cm ? cm.Pos : new Vector2(((WorldItem)hit).Cell.X, ((WorldItem)hit).Cell.Y);
                if (at.DistanceTo(Cmdr.Pos) <= Reach) Use(hit);
                else Say("TOO FAR - GET CLOSER.");
            }
        }
    }

    public void Seal()
    {
        if (Done) return;
        Done = true;
        bool aboard = InHatch(Cmdr.Cell);
        if (aboard && Carry.UsedSlots > 0) BankCarried();
        State.SealHatch();
        Sfx?.Play("slam", 0f);
        Finished?.Invoke(aboard);
    }

    void PulseAudio(float dt)
    {
        _pulseTimer -= dt;
        float interval = Mathf.Lerp(0.18f, 1.0f, TimeLeft / Duration);
        if (_pulseTimer <= 0f)
        {
            _pulseTimer = interval;
            Sfx?.Play(TimeLeft < 10f ? "beephi" : "beep", TimeLeft < 15f ? -6f : -12f);
        }
    }

    /// <summary>0..1: the alarm light. A slow breath that deepens, and never quickens, as the clock runs down.</summary>
    public float Glow => Opening != null ? 0f : AlertGlow.Level(Duration - TimeLeft, 1f - TimeLeft / Duration);

    public void Say(string msg) { Flash = msg; FlashTime = 3f; }

    public override void _Draw() => ShipRenderer.Draw(this, State, _anim);
}
