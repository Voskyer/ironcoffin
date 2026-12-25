using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Audio;
using IronCoffin.Core;
using IronCoffin.Phase2;

namespace IronCoffin.Away;

/// <summary>A place off the hull, seen (v0.34): the party walk from one thing to the next by themselves, and the screen only asks when there is something
/// to decide: a door, a valve, a body, one of the story's own cards, or a fight. No clock runs here: time is counted in beats and rounds (lock 8).
/// The rules are AwayRun's and Skirmish's; this is eyes, ears and keys.</summary>
public partial class AwayScene : Node2D
{
    public TankSim Sim; public DayCycle Cycle; public AwayRun Run; public Sfx Sfx;
    /// <summary>Everybody is back on our lift.</summary>
    public event Action Finished;
    /// <summary>For the checks: nobody waits for anybody to finish walking.</summary>
    public bool Fast;
    public float Anim { get; private set; }
    public readonly List<Actor> Actors = new();
    public RoomDef Shown { get; private set; }
    /// <summary>1 = black, while the party goes from one room to the next.</summary>
    public float Fade { get; private set; }
    Camera2D _cam;
    CanvasModulate _light;
    float _wait;
    bool _reported, _done;

    public Actor ActorOf(Member m) => Actors.FirstOrDefault(a => a.Key == m.Id);
    public bool AnyBusy => !Fast && Actors.Any(a => !a.Gone && a.Busy);
    public bool Reported => _reported;

    public override void _Ready()
    {
        TextureFilter = TextureFilterEnum.Nearest;
        Sfx ??= App.I?.Sfx;
        foreach (var m in Run.Party) Actors.Add(new Actor { Key = m.Id, Look = m.Look, Name = m.Name.ToUpper(), Machine = m.Robot, Pos = m.Body.Pos, Speed = m.Robot ? 3.6f : 3.2f });
        _cam = new Camera2D { Zoom = new Vector2(1.5f, 1.5f), PositionSmoothingEnabled = true, PositionSmoothingSpeed = 6f };
        AddChild(_cam);
        _cam.MakeCurrent();
        AddChild(_light = new CanvasModulate());
        AddChild(new AwayHud { Scene = this });
        Sync(true);
        _cam.ResetSmoothing();
    }

    public override void _Process(double delta)
    {
        Tick((float)delta);
        Frame();
        _light.Color = (Shown?.Tint ?? Colors.White).Lerp(Colors.Black, Mathf.Clamp(Fade, 0f, 1f));
        QueueRedraw();
    }

    /// <summary>The room on the screen is the room the party is in. Walking through a door is a moment of dark.</summary>
    void Sync(bool first = false)
    {
        var room = Run.Stage == AwayStage.Fight && Run.Fight != null ? Run.Fight.Room : Run.Room;
        if (room == Shown) return;
        bool restored = first && Run.Party.Any(m => (Vector2I)m.Body.Pos.Round() != room.Entry);
        Shown = room;
        Fade = first ? 0f : 1f;
        var here = Run.Party.Where(m => m.Here).ToList();
        var spots = AwayGrid.Spots(room, room.Entry, here.Count);
        for (int i = 0; i < here.Count; i++)
        {
            var a = ActorOf(here[i]);
            a.Put(restored ? here[i].Body.Pos : spots[Mathf.Min(i, spots.Count - 1)]);
            a.Face = Facing.NE;
        }
        Frame();
        if (!first) Sfx?.Play("slam", -14f, 0.8f);
    }

    /// <summary>The room sits whole in what the sheet on the right leaves free, at any UI scale; it is never drawn larger than the decks are.</summary>
    void Frame()
    {
        if (_cam == null || Shown == null || !IsInsideTree()) return;
        int w = AwayGrid.Width(Shown), h = Shown.Rows.Length;
        var view = GetViewportRect().Size;
        float sheet = (AwayHud.Wide + 60f) * Settings.UiScale, free = Mathf.Max(300f, view.X - sheet);
        float zoom = Mathf.Clamp(Mathf.Min(free / ((w + h) * 32f + 60f), view.Y / ((w + h) * 16f + 150f)), 0.9f, 1.5f);
        _cam.Zoom = new Vector2(zoom, zoom);
        _cam.Position = Iso.ToScreen(new Vector2((w - 1) / 2f, (h - 1) / 2f)) + new Vector2(sheet / 2f / zoom, -24f);
    }

    public void Tick(float dt)
    {
        if (_done) return;
        Anim += dt;
        foreach (var a in Actors) a.Tick(dt);
        TickFx(dt);
        Fade = Fast ? 0f : Mathf.MoveToward(Fade, 0f, dt * 2.2f);
        foreach (var m in Run.Party) if (ActorOf(m) is { } a) { a.Gone = !m.Here; a.Down = m.Down; m.Body.Pos = a.Pos; }
        if (Cycle != null && Cycle.Phase == DayPhase.GameOver) { End(); return; }
        Sync();
        switch (Run.Stage)
        {
            case AwayStage.Fight: TickFight(dt); break;
            case AwayStage.Walk:
                if (Reading || AnyBusy) break;
                if ((_wait -= dt) > 0f && !Fast) break;
                Step();
                break;
            case AwayStage.Card:
                // the card they came for is no longer on the table (answered some other way): go on
                if (Cycle?.Current == null || Cycle.Phase != DayPhase.Event) { Run.Card = ""; Run.Stage = AwayStage.Walk; }
                break;
            case AwayStage.Report:
                if (AnyBusy) break;
                _reported = true;
                Run.Finish();
                Sfx?.Play("bank", -6f);
                break;
        }
    }

    /// <summary>One of the story's cards has been answered and what came of it is being read: nobody walks on over it.</summary>
    bool Reading => Cycle is { Phase: DayPhase.Event, Current.After: true };

    /// <summary>On to the next thing, by themselves.</summary>
    void Step()
    {
        int said = Run.Log.Count;
        Run.Next();
        Sync();
        Arrange();
        _wait = Run.Log.Count > said ? 1.5f : 0.5f;
        if (Run.Stage is AwayStage.Prompt or AwayStage.Card) Sfx?.Play("toggle", -8f);
    }

    /// <summary>Everybody who can walk goes to where the party has stopped, and turns to look at it.</summary>
    void Arrange()
    {
        if (Run.Node is not { } node || Run.Stage == AwayStage.Fight) return;
        var stand = node.Stand.X >= 0 ? node.Stand : node.At;
        var here = Run.Party.Where(m => m.Here).ToList();
        var spots = AwayGrid.Spots(Shown, stand, here.Count);
        for (int i = 0; i < here.Count; i++)
        {
            var a = ActorOf(here[i]);
            var to = spots[Mathf.Min(i, spots.Count - 1)];
            if (Fast) a.Put(to); else a.Walk(AwayGrid.Path(Shown, (Vector2I)a.Pos.Round(), to));
            a.Toward = node.At;
        }
    }

    /// <summary>What the sheet on the right is showing: "node", "card", "fight", "report", or "" while they walk.</summary>
    public string Showing
    {
        get
        {
            if (_reported) return "report";
            if (Reading) return "card";
            if (Run.Stage == AwayStage.Fight && Run.Fight != null) return "fight";
            if (AnyBusy || Fade > 0.4f) return "";
            return Run.Stage switch
            {
                AwayStage.Prompt => "node",
                AwayStage.Card when Cycle?.Current != null => "card",
                AwayStage.Fight => "fight",
                _ => "",
            };
        }
    }

    /// <summary>The Commander's answer to whatever the sheet is asking.</summary>
    public bool Pick(int i)
    {
        switch (Showing)
        {
            case "node":
                var node = Run.Node;
                var who = i >= 0 && i < Run.Choices().Count ? Run.Doer(Run.Choices()[i].Option.Needs) : null;
                if (!Run.Pick(i)) { Sfx?.Play("denied"); return false; }
                if (who != null && ActorOf(who) is { } a && node != null && !Fast) a.Play("work", node.At);
                Sfx?.Play("click");
                _wait = 1.6f;
                Sync();
                return true;
            case "card":
                var card = Cycle.Current;
                if (card == null || i < 0 || i >= card.Options.Count || !card.Options[i].Enabled) { Sfx?.Play("denied"); return false; }
                Cycle.Choose(i);
                Sfx?.Play("click");
                if (card.After) return true;
                var next = Cycle.Current is { After: true } said ? said.Then : Cycle.Current;
                Run.Answered(card.Id, i, Cycle.Phase == DayPhase.Event ? next?.Id ?? "" : "");
                Sync();
                return true;
            case "report":
                End();
                return true;
        }
        return false;
    }

    void End()
    {
        if (_done) return;
        _done = true;
        if (!_reported) Run.Finish();
        var done = Finished; Finished = null;
        done?.Invoke();
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (_done) return;
        if (Showing == "fight") { if (FightInput(e)) GetViewport()?.SetInputAsHandled(); return; }
        if (e is not InputEventKey { Pressed: true, Echo: false } k) return;
        int n = (int)(k.PhysicalKeycode - Key.Key1);
        bool enter = k.PhysicalKeycode is Key.Enter or Key.KpEnter or Key.Space;
        string showing = Showing;
        if (showing == "report" && enter) n = 0;
        else if (showing == "card" && enter && Cycle.Current.Options.Count == 1) n = 0;
        else if (showing == "node" && enter && Run.Choices().Count == 1) n = 0;
        else if (showing == "" && enter) { foreach (var a in Actors) if (a.Moving) a.Put(a.Path.Last()); _wait = 0f; GetViewport()?.SetInputAsHandled(); return; } // seen enough of the walking
        if (n is >= 0 and < 9 && showing != "" && Pick(n)) GetViewport()?.SetInputAsHandled();
    }

    public override void _Draw() => AwayRenderer.Draw(this);
}
