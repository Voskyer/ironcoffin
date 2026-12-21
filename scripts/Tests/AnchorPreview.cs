using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.UI;

namespace IronCoffin.Tests;

/// <summary>Art review room (scenes/ArtAnchors.tscn, open it and press F6). Lays the PixelLab anchor tiles on the real 64x32 grid
/// so angle, outlines and wall seams can be judged in-engine. Not part of the game.</summary>
public partial class AnchorPreview : Node2D
{
    const string Dir = "res://assets/anchors/";
    const int Size = 6;
    static readonly string[] ShipBack = { "padded_rolls", "locker_open", "octagon_panel", "crt", "notes_photos", "galley_shelf", "lockers" };
    static readonly string[] ShipLeft = { "pressure_door", "padded_rolls", "fuse_cables", "amber_lamp", "crates", "pipes_vent", "cassette_drawers" };
    static readonly string[] TankBack = { "bunks", "bunks", "lockers", "galley", "crt", "tapes_radio", "med_cabinet" };
    static readonly string[] TankLeft = { "coolant_valves", "ribs_heavy", "fuse_panel", "amber_lamp", "gauges", "shell_rack", "vents" };

    public override async void _Ready()
    {
        TextureFilter = TextureFilterEnum.Nearest;
        AddChild(new Camera2D { Zoom = new Vector2(1.6f, 1.6f), Position = new Vector2(0, 55) });
        var ui = new CanvasLayer();
        AddChild(ui);
        void Text(string s, Vector2 p, int size, Color c) { var l = UiKit.Label(s, size, c); l.Position = p; ui.AddChild(l); }
        Text("ANCHOR REVIEW - not in the game until approved", new Vector2(24, 860), 16, UiKit.Amber);
        Text("1. SHIP DECK (Phase 1)", new Vector2(320, 530), 18, UiKit.Phosphor);
        Text("2. TANK DECK (Phase 2)", new Vector2(1080, 530), 18, UiKit.Phosphor);
        Text("3. PORTRAIT: LUPE REYES", new Vector2(565, 860), 16, UiKit.Phosphor);
        var frame = UiKit.Panel(UiKit.PhosphorDim, 6);
        frame.Position = new Vector2(560, 640);
        frame.AddChild(new TextureRect
        {
            Texture = Tex("sprites/portrait_reyes"), TextureFilter = TextureFilterEnum.Nearest, CustomMinimumSize = new Vector2(192, 192),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        });
        ui.AddChild(frame);
        int px = 800;
        foreach (var (name, label) in new[] { ("crew_reyes_se", "4. CREW SPRITE"), ("steward_se", "5. STEWARD") })
        {
            ui.AddChild(new TextureRect
            {
                Texture = Tex("sprites/" + name), TextureFilter = TextureFilterEnum.Nearest, Position = new Vector2(px, 650), Size = new Vector2(192, 192),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            });
            Text(label, new Vector2(px + 25, 860), 16, UiKit.Phosphor);
            px += 220;
        }

        var shots = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--shots="));
        if (shots == null) return;
        for (int i = 0; i < 5; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        GetViewport().GetTexture().GetImage().SavePng(shots["--shots=".Length..] + "/art_anchors.png");
        GetTree().Quit();
    }

    static Texture2D Tex(string path) => GD.Load<Texture2D>(Dir + path + ".png");

    public override void _Draw()
    {
        Room(new Vector2(-238, -90), "ship", ShipBack, ShipLeft, new[] { "grate", "grate_clean", "grate", "plate_clean" },
            new[] { "plate_oil", "grate_cable", "grate_note", "plate_litter", "grate_rust", "plate_hatch" });
        Room(new Vector2(238, -90), "tank", TankBack, TankLeft, new[] { "bolted", "tread", "plain", "bolted" },
            new[] { "oil", "rust", "grate_amber", "hatch", "patched", "drain" });
    }

    void Room(Vector2 origin, string set, string[] back, string[] left, string[] floor, string[] accents)
    {
        for (int y = 0; y < Size; y++)
        for (int x = 0; x < Size; x++)
        {
            int n = (x * 7 + y * 13 + x * y * 3) % 23;
            string tile = n < accents.Length && x > 0 && y > 0 ? accents[n] : floor[(x + y * 2) % floor.Length];
            DrawTexture(Tex($"{set}_floor/{tile}"), origin + Iso.ToScreen(new Vector2I(x, y)) - new Vector2(32, 32));
        }
        Wall(origin, new Vector2I(-1, -1), set, "ribbed");
        for (int i = 0; i < Size; i++)
        {
            Wall(origin, new Vector2I(i, -1), set, back[i]);
            Wall(origin, new Vector2I(-1, i), set, left[i]);
        }
        Sprite(origin, new Vector2I(4, 2), "steward_se");
        Sprite(origin, new Vector2I(2, 4), "crew_reyes_se");
    }

    void Wall(Vector2 origin, Vector2I cell, string set, string name) =>
        DrawTexture(Tex($"{set}_wall/{name}"), origin + Iso.ToScreen(cell) - new Vector2(32, 80));

    void Sprite(Vector2 origin, Vector2I cell, string name)
    {
        var feet = origin + Iso.ToScreen(cell);
        IsoDraw.DrawEllipse(this, feet, 16f, 8f, new Color(0, 0, 0, 0.5f));
        DrawTexture(Tex("sprites/" + name), feet - new Vector2(32, 58));
    }
}
