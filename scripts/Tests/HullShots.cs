using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;
using IronCoffin.UI;

namespace IronCoffin.Tests;

/// <summary>The v0.13 part of the screenshot walk: each deck whole inside its armour, the forward screen on a contact, every painted
/// mood side by side, a crew strip in six moods, and the gunnery log after a fight.</summary>
public static class HullShots
{
    public static async Task Run(TankScene t, Func<string, Task> shot)
    {
        var s = t.Sim;
        var hud = t.GetChildren().OfType<TankHud>().First();
        t.CareOpen = false;
        t.Select(null);

        // the whole hull: further out than the game ever lets the wheel go, panels off
        hud.Visible = false;
        var zoom = t.View.Node.Zoom;
        for (int d = 0; d < 3; d++)
        {
            t.SetDeck(d);
            t.View.Node.Zoom = Vector2.One * 0.82f;
            t.View.Node.Position = Iso.ToScreen(new Vector2(HullForm.Keel, 8.5f));
            await shot($"hull_deck{d + 1}_whole");
        }
        hud.Visible = true;
        t.View.Node.Zoom = zoom;

        // the forward screen with something out there, and the radar manned to see it
        t.SetDeck(0);
        t.View.Frame(t.Decks[0], false, recentre: true);
        var keep = (s.Threat.Active, s.Threat.Distance, s.Threat.Bearing, s.Threat.Kind, s.Shells, s.Ammo, s.NoiseSpike, s.Compliance);
        s.Threat.Active = true; s.Threat.Distance = 46f; s.Threat.Bearing = 24f; s.Threat.Kind = "ENEMY WALKER";
        t.View.Pan(new Vector2(0, -1), 0.5f);
        await shot("phase2_forward_screen_thermal");
        t.View.Frame(t.Decks[0], false, recentre: true);

        // a short fight, then the log of it
        s.Shells = 9f; s.Ammo = 8f;
        for (int i = 0; i < 5; i++) { s.Threat.Active = true; s.Threat.Distance = 70f - i * 6f; s.Sights.Moved(false); s.Sights.Ping(); s.Trigger("cannon"); }
        t.ToggleGuns();
        await shot("phase2_gun_log");
        t.ToggleGuns();
        (s.Threat.Active, s.Threat.Distance, s.Threat.Bearing, s.Threat.Kind, s.Shells, s.Ammo, s.NoiseSpike, s.Compliance) = keep;

        // six people in six moods, and the angry one's file
        var crew = t.Crew.Where(c => c.IsHuman && !c.IsCommander && !c.IsDead).Take(5).ToList();
        var was = crew.Select(c => (c.Stress, c.Hunger, c.Resentment, c.Trust)).ToList();
        if (crew.Count == 5)
        {
            crew[0].Stress = 15f; crew[0].Trust = 70f;
            crew[1].Stress = 74f;
            crew[2].Hunger = 92f;
            crew[3].Resentment = 82f; crew[3].Trust = 12f;
            crew[4].Stress = 97f;
            for (int i = 0; i < 20; i++) t.Tick(1.0 / 30.0);
            t.OpenFile(crew[3]);
            await shot("phase2_moods_angry_file");
            t.OpenFile(crew[4]);
            await shot("phase2_moods_fractured_file");
            t.CloseFile();
            for (int i = 0; i < crew.Count; i++) (crew[i].Stress, crew[i].Hunger, crew[i].Resentment, crew[i].Trust) = was[i];
        }

        // every painted face, for review
        var layer = new CanvasLayer { Layer = 40 };
        var root = new UiRoot();
        layer.AddChild(root);
        t.AddChild(layer);
        var back = UiKit.FullRect(new ColorRect { Color = CrtSkin.Ink });
        root.AddChild(back);
        var grid = new GridContainer { Columns = 7 };
        grid.AddThemeConstantOverride("h_separation", 10);
        grid.AddThemeConstantOverride("v_separation", 4);
        grid.Position = new Vector2(330, 8);
        root.AddChild(grid);
        grid.AddChild(UiKit.Label("", 12));
        foreach (var m in Enum.GetValues<CrewMood>())
        {
            var head = UiKit.Label(m.ToString().ToUpper(), 13, MoodPortrait.Tone(m));
            head.HorizontalAlignment = HorizontalAlignment.Center;
            grid.AddChild(head);
        }
        foreach (var c in s.Run.Crew.Prepend(s.Run.Commander))
        {
            var name = UiKit.Label(TankSim.Last(c).ToUpper(), 13);
            name.CustomMinimumSize = new Vector2(90, 0);
            name.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            grid.AddChild(name);
            foreach (var m in Enum.GetValues<CrewMood>()) grid.AddChild(new MoodPortrait(s, c, 92) { Pose = m });
        }
        for (int i = 0; i < 30; i++) await t.ToSignal(t.GetTree(), SceneTree.SignalName.ProcessFrame);
        await shot("mood_sheet");
        layer.QueueFree();
    }
}
