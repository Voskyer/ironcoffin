using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;
using IronCoffin.UI;

namespace IronCoffin.Tests;

/// <summary>Contact sheets of the scope (`--shots=DIR --scope-only`): every shape in every country it may stand in, without lens or fog, so that anything
/// hanging in the air shows at once.</summary>
public static partial class ScopeShots
{
    public static bool Only => OS.GetCmdlineUserArgs().Contains("--scope-only");

    sealed partial class Tile : Control
    {
        public string Vista = "", Shape = "";
        public float Bearing, Range;
        public override void _Ready() { ClipContents = true; TextureFilter = TextureFilterEnum.Nearest; TextureRepeat = TextureRepeatEnum.Enabled; }
        public override void _Draw()
        {
            var soil = new Soil(Art.Tex("scope/" + Vista), Mathf.PosMod(Bearing * PeriscopeView.PerDegree - PeriscopeView.Res / 2f, 2160f));
            DrawTextureRectRegion(soil.Picture, new Rect2(0, 0, 230, 230), new Rect2(soil.Left, 0, 230, 230));
            ScopeArt.Draw(this, Shape, new Vector2(115, ScopeArt.Foot(Range)), Range, 3.2f, soil);
            DrawString(CrtSkin.Mono, new Vector2(4, 224), $"{Shape} {Range:0} {Vista}", HorizontalAlignment.Left, -1, 10, Colors.White);
        }
    }

    public static async Task Run(Node host, Func<string, Task> shot)
    {
        var layer = new CanvasLayer { Layer = 120 };
        host.AddChild(layer);
        var all = new List<(string shape, string vista)>();
        foreach (var s in Periscope.All.Concat(Periscope.Targets).GroupBy(s => s.Shape))
            foreach (string v in Outside.All.Where(v => s.Any(x => x.Belongs(v))).OrderBy(v => March.Mix(7, s.Key + v, 1)).Take(4)) all.Add((s.Key, v));
        const int across = 6, down = 3;
        for (int page = 0; page * across * down < all.Count; page++)
        {
            var root = new Control { Scale = Vector2.One * 1.15f };
            layer.AddChild(root);
            int i = 0;
            foreach (var (shape, vista) in all.Skip(page * across * down).Take(across * down))
            {
                int n = page * across * down + i;
                root.AddChild(new Tile { Position = new Vector2(i % across * 232, i / across * 232), Size = new Vector2(230, 230), Shape = shape, Vista = vista, Bearing = n * 47f % 360f, Range = shape == "city" ? 85f : 20f + n * 29f % 70f });
                i++;
            }
            await shot($"scope_sheet_{page + 1}");
            root.QueueFree();
        }
        // v0.29: the ten countries of layers III to VII, two tiles each, with something of their own standing in them.
        var deep = new Control { Scale = Vector2.One * 1.15f };
        layer.AddChild(deep);
        int k = 0;
        foreach (string v in RouteData.Missions.SelectMany(m => m.Grounds))
            foreach (var sight in Periscope.All.Where(x => x.Grounds.Contains(v) && x.Shape != "empty").GroupBy(x => x.Shape).Select(g => g.First()).Take(k < 6 ? 2 : 1))
            {
                if (k >= across * down) break;
                deep.AddChild(new Tile { Position = new Vector2(k % across * 232, k / across * 232), Size = new Vector2(230, 230), Shape = sight.Shape, Vista = v, Bearing = k * 61f % 360f, Range = 30f + k * 23f % 50f });
                k++;
            }
        await shot("scope_descent");
        deep.QueueFree();
        // v0.30: Hel. The tar at Grid 0, what stands in it, the four new kinds of contact where they are met, and the two plates of the hacked log.
        var hel = new Control { Scale = Vector2.One * 1.15f };
        layer.AddChild(hel);
        var tiles = new[] { ("rig", "salt_cistern", 90f, 40f), ("mired", "tar_maw", 40f, 62f), ("cairn", "tar_maw", 200f, 30f), ("cairn", "ash_plain", 90f, 35f), ("rogue", "titan_ranks", 120f, 45f), ("battery", "foundry_steps", 60f, 50f), ("aid", "cinder_flow", 150f, 40f),
            ("drowned", "salt_cistern", 30f, 48f), ("copy", "rack_aisles", 80f, 42f), ("copy", "the_sump", 210f, 60f), ("rogue", "rust_marsh", 300f, 55f) };
        for (int n = 0; n < tiles.Length; n++)
            hel.AddChild(new Tile { Position = new Vector2(n % across * 232, n / across * 232), Size = new Vector2(230, 230), Shape = tiles[n].Item1, Vista = tiles[n].Item2, Bearing = tiles[n].Item3, Range = tiles[n].Item4 });
        hel.AddChild(new TextureRect { Texture = Art.Tex("log/drum"), Position = new Vector2(4 * 232, 232), TextureFilter = CanvasItem.TextureFilterEnum.Nearest });
        hel.AddChild(new TextureRect { Texture = Art.Tex("log/shaft"), Position = new Vector2(0, 2 * 232), TextureFilter = CanvasItem.TextureFilterEnum.Nearest });
        await shot("scope_hel");
        hel.QueueFree();
        layer.QueueFree();
    }

    /// <summary>v0.26: one sheet of the scope in bad air and with a hurt hull, the clock stood where each thing shows, and the radar glass cracked.</summary>
    public static async Task Air(Node host, Func<string, Task> shot)
    {
        var layer = new CanvasLayer { Layer = 120 };
        host.AddChild(layer);
        var back = new ColorRect { Color = CrtSkin.Ink, Size = new Vector2(1600, 900) };
        layer.AddChild(back);
        var stage = new (string name, string vista, float clock, Action<StoryRig> set)[]
        {
            ("FOG: SOMETHING AT THE EDGE", "dead_ground", ScopeDread.Every(0.35f) * 2f + 5f, r => { }),
            ("FOG: ANOTHER", "pylon_forest", ScopeDread.Every(0.35f) * 3f + 6f, r => { }),
            ("BLIND ZONE, RADAR JAMMED: A CONTACT", "salt_flats", 400f, r => { r.Sim.GiveMission("blind_zone"); for (int d = 2; d < 60 && !r.Sim.RadarJammed; d++) r.Sim.Day = d; r.Sim.Threat.Active = true; r.Sim.Threat.Kind = "ENEMY WALKER"; r.Sim.Threat.Bearing = 96f; r.Sim.Threat.Distance = 40f; r.Sim.Threat.Scene = ""; r.Sim.Sights.Moved(false); }),
            ("BLIND ZONE, RADAR JAMMED", "canyon", ScopeDread.Every(1f) * 4f + 5f, r => { r.Sim.GiveMission("blind_zone"); for (int d = 2; d < 60 && !r.Sim.RadarJammed; d++) r.Sim.Day = d; }),
            ("HULL 50: ONE CRACK", "ruined_city", 31f, r => r.Sim.Hull = 50f),
            ("HULL 20: STARRED, ARCING", "slag_field", -1f, r => r.Sim.Hull = 20f),
            ("COLD 80: FROST", "frozen_sea", 62f, r => { r.Sim.Cold = 80f; r.Sim.GiveMission("relay_mast"); }),
            ("TO THE SMALL MERCY, 2 WATCHES OUT", "ash_plain", 12f, r => { r.Sim.March.Detour = 2; r.Sim.March.DetourThen = "mercy_arrival"; r.Scope.Point(March.Mix(r.Sim.March.RunSeed, "dark", 0) % 360 - 38f); }),
            ("TO THE SMALL MERCY, 1 WATCH OUT", "ash_plain", 12f, r => { r.Sim.March.Detour = 1; r.Sim.March.DetourThen = "mercy_arrival"; r.Scope.Point(March.Mix(r.Sim.March.RunSeed, "dark", 0) % 360 - 60f); }),
        };
        int i = 0;
        foreach (var (name, vista, clock, set) in stage)
        {
            var r = new StoryRig(7100 + i);
            r.Morning(_ => OrderReply.Defy);
            r.Sim.StaffCount = _ => 1;
            r.Sim.March.Vista = vista;
            r.Scope.Raise();
            r.Scope.Point(90f);
            set(r);
            var at = new Vector2(20 + i % 5 * 316, 14 + i / 5 * 440);
            var view = new PeriscopeView { Scope = r.Scope, Sim = r.Sim, Clock = clock < 0f ? null : clock, Position = at, Scale = Vector2.One * 1.3f, ClipContents = true };
            layer.AddChild(view);
            if (clock < 0f) view.Wear.Hold = 0.15f;
            layer.AddChild(new Label { Text = name, Position = at + new Vector2(0, 302), LabelSettings = new LabelSettings { Font = CrtSkin.Mono, FontSize = 12, FontColor = UiKit.Phosphor } });
            if (i == 4) layer.AddChild(new RadarDisplay { Sim = r.Sim, Scope = r.Scope, Position = new Vector2(1290, 470), Size = new Vector2(150, 150) });
            if (i == 5) layer.AddChild(new RadarDisplay { Sim = r.Sim, Scope = r.Scope, Detailed = true, Position = new Vector2(1270, 640), Size = new Vector2(250, 250) });
            i++;
        }
        await shot("scope_air");
        layer.QueueFree();
    }
}
