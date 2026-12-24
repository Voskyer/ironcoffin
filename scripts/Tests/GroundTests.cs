using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;
using IronCoffin.UI;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>v0.24: nothing in the scope hangs in the air. Every country has open ground at every bearing, every shape has its feet in it at every range,
/// no picture has a loose piece floating beside it, and nothing stands in a country it makes no sense in.</summary>
public static class GroundTests
{
    static string[] Pictures => ScopeArt.Shapes.Values.Select(s => s.File).Where(f => f != "").Append("s_enemy").Concat(ScopeMood.Shapes.Select(d => d.File)).Distinct().ToArray();

    public static void Run()
    {
        Earth();
        Feet();
        Whole();
        Countries();
    }

    static void Earth()
    {
        var bad = new List<string>();
        foreach (string v in Outside.All)
        {
            for (float b = 0; b < 360f; b += Outside.Step)
                if (Outside.GroundTop(v, b) > ScopeArt.FootFar - ScopeArt.Heap) bad.Add($"{v} {b}: ground only from {Outside.GroundTop(v, b)}");
            var size = Art.Tex("scope/" + v).GetSize();
            if (size.X != 360f * PeriscopeView.PerDegree || size.Y != PeriscopeView.Res) bad.Add($"{v}: strip is {size}");
        }
        Check("ground: all twenty-four countries have open ground at every bearing, higher than the farthest feet stand", Outside.All.Count() == 24 && bad.Count == 0, string.Join("; ", bad.Take(4)));
    }

    static void Feet()
    {
        var bad = new List<string>();
        int stood = 0;
        foreach (var (id, s) in ScopeArt.Shapes.Where(p => p.Value.File != ""))
            for (float range = 0f; range <= 100f; range += 5f)
            {
                float k = s.Scale * ScopeArt.Near(range), foot = ScopeArt.Foot(range);
                var box = ScopeArt.Box(s.File, new Vector2(115, foot), k, s.Sunk);
                if (box.End.Y < foot + 1f || box.Position.Y >= foot) bad.Add($"{id} at {range}: {box}, feet at {foot}");
                if (foot < ScopeArt.FootFar || foot > ScopeArt.FootNear) bad.Add($"{id} at {range}: foot {foot}");
                stood++;
            }
        bool heaped = Enumerable.Range(0, 720).Select(i => ScopeArt.Bank(i * 3f)).All(h => h is >= 0f and <= ScopeArt.Heap);
        Check("ground: every shape goes into the ground at its feet, at every range from 0 to 100", bad.Count == 0 && heaped && stood > 400, string.Join("; ", bad.Take(4)));
    }

    /// <summary>Every piece of a picture of any size must reach down near its feet: no cut-off strip in the sky.</summary>
    static void Whole()
    {
        var bad = new List<string>();
        foreach (string file in Pictures)
        {
            var im = Art.Tex("scope/" + file).GetImage();
            if (im.IsCompressed()) im.Decompress();
            int w = im.GetWidth(), h = im.GetHeight();
            bool Solid(int x, int y) => im.GetPixel(x, y).A > 0.5f;
            var seen = new bool[w * h];
            if (!Enumerable.Range(0, w).Any(x => Solid(x, h - 1))) bad.Add(file + ": nothing in its lowest row");
            for (int start = 0; start < w * h; start++)
            {
                if (seen[start] || !Solid(start % w, start / w)) continue;
                int count = 0, low = 0;
                var todo = new Stack<int>();
                todo.Push(start); seen[start] = true;
                while (todo.Count > 0)
                {
                    int q = todo.Pop(), x = q % w, y = q / w;
                    count++; low = Mathf.Max(low, y);
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int nx = x + dx, ny = y + dy;
                            if (nx < 0 || ny < 0 || nx >= w || ny >= h || seen[ny * w + nx] || !Solid(nx, ny)) continue;
                            seen[ny * w + nx] = true;
                            todo.Push(ny * w + nx);
                        }
                }
                if (count > 40 && low < h * 0.55f) bad.Add($"{file}: a piece of {count} pixels ends {h - low} above the feet");
            }
        }
        Check("ground: no picture has a piece of it floating loose above its feet", bad.Count == 0, string.Join("; ", bad.Take(6)));
    }

    static void Countries()
    {
        var bad = new List<string>();
        foreach (string v in Outside.All)
            for (int seed = 1; seed <= 12; seed++)
            {
                var r = new StoryRig(900 + seed);
                r.Sim.March.Ground = v;
                r.Scope.NewGround();
                foreach (var f in r.Scope.Visible())
                {
                    if (!f.What.Belongs(v)) bad.Add($"{f.What.Id} stands in {v}");
                    if (f.What.Far && f.Range < 78f) bad.Add($"{f.What.Id} is {f.Range} off");
                    if (Outside.GroundTop(v, f.Bearing) > ScopeArt.Foot(f.Range)) bad.Add($"{f.What.Id} in {v} at {f.Bearing} stands on nothing");
                }
                if (r.Scope.Visible().Count() < Periscope.ShapesPerDay) bad.Add($"only {r.Scope.Visible().Count()} shapes in {v}");
                // the road goes on into other country
                r.Sim.March.Ground = v == "frozen_sea" ? "canyon" : "frozen_sea";
                r.Scope.Crossed();
                if (r.Scope.Visible().Any(f => !f.What.Belongs(r.Sim.March.Ground))) bad.Add($"something from {v} came along to {r.Sim.March.Ground}");
                if (r.Scope.Visible().Count() < Periscope.ShapesPerDay) bad.Add($"from {v}: {r.Scope.Visible().Count()} shapes left");
            }
        Check("ground: nothing stands in a country it does not belong in, and walking into other country changes what is out there", bad.Count == 0, string.Join("; ", bad.Distinct().Take(5)));
    }
}
