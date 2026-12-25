using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;
using IronCoffin.UI;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>v0.32, smoke part `roadmap`: the winding roads (ends, bends, room, no crossings, even pace), the country under them, nine circles
/// that look different, and the hologram walking the bends rather than the straight line.</summary>
public static class MapTests
{
    public static void Run()
    {
        int maps = 0, roads = 0, bent = 0, loose = 0, crossed = 0, crowded = 0;
        float jump = 0f;
        var size = new Vector2(830, 426);
        Vector2 At(RouteNode n) => new(Mathf.Lerp(64f, size.X - 84f, n.X), Mathf.Lerp(52f, size.Y - 62f, n.Y));
        foreach (var m in RouteData.Missions)
            for (int seed = 1; seed <= 12; seed++)
            {
                var map = RouteMap.Build(March.Mix(seed * 97, m.Id, 1), m.Columns, "HERE", m.Target, m.Brisk, m.Stops, m.Grounds);
                var shape = new RoadShape(map, At);
                maps++;
                foreach (var l in map.Legs)
                {
                    var line = shape.Line(l.From, l.To);
                    Vector2 a = At(map.Node(l.From)), b = At(map.Node(l.To));
                    roads++;
                    if (line[0].DistanceTo(a) > 0.5f || line[^1].DistanceTo(b) > 0.5f) loose++;
                    if (shape.Length(l.From, l.To) > a.DistanceTo(b) * 1.015f) bent++;
                    if (map.Nodes.Any(n => n.Id != l.From && n.Id != l.To && line.Any(p => p.DistanceTo(At(n)) < 20f))) crowded++;
                    foreach (var o in map.Legs.Where(o => o.From > l.From || o.From == l.From && o.To > l.To))
                        if (RoadShape.Cross(line, shape.Line(o.From, o.To), new[] { l.From, l.To }.Intersect(new[] { o.From, o.To }).Select(n => At(map.Node(n))).ToList())) crossed++;
                    float pace = shape.Length(l.From, l.To) / 50f;
                    for (int i = 1; i <= 50; i++) jump = Mathf.Max(jump, shape.On(l.From, l.To, i / 50f).at.DistanceTo(shape.On(l.From, l.To, (i - 1) / 50f).at) / pace);
                }
            }
        Check("map: every road starts and ends exactly on its places", loose == 0, $"{roads} roads on {maps} maps, {loose} loose");
        Check("map: the roads wind (nine in ten are clearly longer than the straight line)", bent > roads * 0.9f, $"{bent} of {roads}");
        Check("map: no two roads cross, and none runs through a place it does not lead to", crossed == 0 && crowded == 0, $"{crossed} crossings, {crowded} crowded");
        Check("map: she keeps an even pace round the bends", jump < 1.05f, $"fastest step {jump:0.00} of the even one");

        var one = RouteMap.Build(4242, 3, "A", "B");
        RoadShape s1 = new(one, At), s2 = new(one, At);
        Check("map: the same map always has the same bends", one.Legs.All(l => s1.Line(l.From, l.To).SequenceEqual(s2.Line(l.From, l.To))));
        Check("map: every kind of ground, every circle's landmark and the rig have a picture", RouteData.Terrains.All(t => Art.Exists(RouteTerrain.Art(t.Id))) && CircleLook.All.All(l => Art.Exists(l.Landmark) && Art.Exists(RouteTerrain.Art(l.Filler))) && Art.Exists("map/rig"),
            string.Join(", ", RouteData.Terrains.Where(t => !Art.Exists(RouteTerrain.Art(t.Id))).Select(t => t.Id)));
        Check("map: nine circles, nine colours, nine rims, nine landmarks", CircleLook.All.Length == 9 && CircleLook.All.Select(l => l.Ground).Distinct().Count() == 9 && CircleLook.All.Select(l => l.Tint).Distinct().Count() == 9
            && CircleLook.All.Select(l => l.Rim.Method.Name).Distinct().Count() == 9 && CircleLook.All.Select(l => l.Landmark).Distinct().Count() == 9);
        Country();
        Hologram();
    }

    static void Country()
    {
        bool ok = true;
        string bad = "";
        foreach (var m in RouteData.Missions)
        {
            var march = new March { RunSeed = 77 };
            march.Give(m.Id, 1);
            var view = new RouteView { Size = new Vector2(830, 426), March = march };
            view.Survey();
            var blocks = view.Land.Cells.Where(c => c.Block != "").ToList();
            bool covered = blocks.Any(c => c.At.DistanceTo(view.At(march.Map.Target)) < 40f);
            bool strange = view.Land.Cells.Any(c => march.Map.Legs.All(l => l.Ground != c.Ground));
            bool onroad = blocks.Any(c => view.Shape.Every.Any(p => Mathf.Abs(p.X - c.At.X) < 24f && Mathf.Abs(p.Y - c.At.Y) < 8f));
            if (blocks.Count < 25 || covered || strange || onroad) { ok = false; bad += $" {m.Id}: {blocks.Count} blocks{(covered ? ", on the target" : "")}{(strange ? ", ground no road crosses" : "")}{(onroad ? ", on a road" : "")};"; }
            view.Free();
        }
        Check("map: hills, bogs and the rest stand where the roads leave room, never on a road or a place", ok, bad);
    }

    static void Hologram()
    {
        var march = new March { RunSeed = 5 };
        march.Give("salt_cistern", 1);
        march.Take(march.Map.Shortest);
        march.Underway = march.Committed = true;
        var view = new RouteView { Size = new Vector2(830, 426), March = march };
        view.Survey();
        var leg = march.Leg;
        Vector2 a = view.At(march.Map.Node(leg.From)), b = view.At(march.Map.Node(leg.To));
        float off = 0f, away = 0f, turn = 0f;
        var last = a;
        Vector2? way = null;
        bool forward = true;
        for (int i = 0; i <= 40; i++)
        {
            view.Track.Tick(march, HullState.Marching, i / 40f * 0.999f, null);
            var (at, dir) = view.Walker();
            off = Mathf.Max(off, view.Shape.Line(leg.From, leg.To).Min(p => p.DistanceTo(at)));
            away = Mathf.Max(away, Geometry2D.GetClosestPointToSegment(at, a, b).DistanceTo(at));
            if (way is { } w) turn = Mathf.Max(turn, Mathf.Abs(w.AngleTo(dir)));
            way = dir;
            forward &= i == 0 || at.DistanceTo(last) > 0f;
            last = at;
        }
        Check("map: the hologram walks along the bend, off the straight line, and turns with it", off < 4f && away > 3f && turn > 0.01f && forward, $"{off:0.0} px off the road, {away:0.0} px off the straight line");
        march.Trail.Clear();
        view.Track.Tick(march, HullState.Ready, 0f, null);
        Check("map: standing by, she stands on her place", view.Walker().at.DistanceTo(a) < 1f);
        view.Free();
    }
}
