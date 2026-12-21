using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.UI;

namespace IronCoffin.Tests;

/// <summary>Animation review room (scenes/CrewAnimPreview.tscn, open it and press F6). Plays every action in all four facings for one
/// person, through the same animator and drawing code as the game. Left / Right arrows change person. Not part of the game.</summary>
public partial class CrewAnimPreview : Node2D
{
    static readonly (CrewAction action, string label)[] Rows =
    {
        (CrewAction.Idle, "IDLE"), (CrewAction.Walk, "WALK"), (CrewAction.OperateStation, "OPERATE"), (CrewAction.EatDrink, "SIT / EAT"),
    };
    static readonly string[] Ids = { "hale", "okafor", "brandt", "reyes", "tanaka", "volkova" };
    static readonly Vector2 Origin = new(-330, -190), Step = new(130, 118);
    readonly CrewMember[,] _cast = new CrewMember[4, 4];
    CrewMember _sleeper;
    Label _title;
    int _who;
    float _anim;

    public override async void _Ready()
    {
        TextureFilter = TextureFilterEnum.Nearest;
        AddChild(new Camera2D { Zoom = new Vector2(1.6f, 1.6f) });
        var layer = new CanvasLayer();
        AddChild(layer);
        var ui = new UiRoot();
        layer.AddChild(ui);
        _title = UiKit.Label("", 18, UiKit.Amber);
        _title.Position = new Vector2(24, 20);
        ui.AddChild(_title);
        Cast();
        var shots = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--shots="));
        if (shots == null) return;
        for (int i = 0; i < 110; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        GetViewport().GetTexture().GetImage().SavePng(shots["--shots=".Length..] + "/crew_anim_preview.png");
        GetTree().Quit();
    }

    void Cast()
    {
        for (int r = 0; r < 4; r++)
        for (int f = 0; f < 4; f++) _cast[r, f] = new CrewMember { Id = Ids[_who] };
        _sleeper = new CrewMember { Id = Ids[_who] };
        bool art = CrewDraw.Animated(_sleeper, CrewAction.Walk);
        _title.Text = $"{Ids[_who].ToUpper()}  -  {(art ? "ANIMATED" : "FALLBACK: single approved sprite")}     [LEFT / RIGHT] change person";
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true } k || k.PhysicalKeycode is not (Key.Left or Key.Right)) return;
        _who = Mathf.PosMod(_who + (k.PhysicalKeycode == Key.Right ? 1 : -1), Ids.Length);
        Cast();
    }

    static Vector2 Spot(int row, int col) => Iso.ToGrid((Origin + new Vector2(col * Step.X, row * Step.Y)).Round());

    public override void _Process(double delta)
    {
        float dt = Mathf.Min((float)delta, 0.1f);
        _anim += dt;
        for (int r = 0; r < 4; r++)
        for (int f = 0; f < 4; f++)
        {
            var at = Spot(r, f);
            var facing = Facings.All[f];
            // walkers pace half a tile back and forth so the feet can be checked against the floor
            if (Rows[r].action == CrewAction.Walk) at += facing.Grid() * (Mathf.PosMod(_anim * 1.5f, 1.4f) - 0.7f);
            _cast[r, f].Anim.Tick(new CrewPose(Rows[r].action, facing, at, r == 3 ? 10f : 0f), 0, dt);
        }
        _sleeper.Anim.Tick(new CrewPose(CrewAction.Sleep, Facing.SE, Iso.ToGrid(new Vector2(330, -60)), 22f), 0, dt);
        QueueRedraw();
    }

    public override void _Draw()
    {
        for (int r = 0; r < 4; r++)
        for (int f = 0; f < 4; f++)
        {
            var c = Iso.ToScreen(Spot(r, f));
            DrawTexture(Art.Tex("tank_floor/plain"), c - new Vector2(32, 32));
            if (r == 3) DrawTexture(Art.Tex("props/seat_" + _cast[r, f].Id), c - new Vector2(16, 22));
            CrewDraw.Draw(this, _cast[r, f], false, _anim);
            IsoDraw.Label(this, c + new Vector2(0, 28), $"{Rows[r].label} {Facings.All[f]}", UiKit.Phosphor, 9);
        }
        var bed = Iso.ToScreen(_sleeper.Anim.At).Round();
        foreach (var (part, cell) in new[] { ("head", Vector2.Zero), ("foot", new Vector2(0, 1)) })
            DrawTexture(Art.Tex($"props/bunk_{part}_{_sleeper.Id}"), bed + Iso.ToScreen(cell) - new Vector2(32, 36));
        CrewDraw.Draw(this, _sleeper, false, _anim);
        IsoDraw.Label(this, bed + new Vector2(-16, 50), "SLEEP", UiKit.Phosphor, 9);
    }
}
