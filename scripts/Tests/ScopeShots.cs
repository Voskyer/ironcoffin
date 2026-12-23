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
        layer.QueueFree();
    }
}
