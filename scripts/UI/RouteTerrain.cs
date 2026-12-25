using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>The country under the roads, as the old survey drew it: a 2:1 diamond grid in which every cell takes the ground of the nearest
/// road, with a block of hills, bog, ice, slag or whatever belongs there wherever a road leaves room. Laid once for a map and redrawn only when
/// the map changes. It is a drawing on a tube: nothing on it moves, and nothing on it was seen today.</summary>
public partial class RouteTerrain : Control
{
    const float W = 64f, H = 32f;
    public readonly record struct Cell(Vector2 At, string Ground, string Block);
    public CircleLook Look { get; private set; } = CircleLook.Of(1);
    public IReadOnlyList<Cell> Cells => _cells;
    /// <summary>Where the landmark's foot stands.</summary>
    public Vector2 Mark { get; private set; }
    readonly List<Cell> _cells = new();

    public override void _Ready() { MouseFilter = MouseFilterEnum.Ignore; ShowBehindParent = true; SetAnchorsPreset(LayoutPreset.FullRect); }

    public static string Art(string ground) => $"map/{ground}";

    /// <summary>Lay the country for this map. `taken` = the drawn places, which stay clear.</summary>
    public void Lay(RouteMap map, RoadShape roads, int circle, Vector2 size, IReadOnlyList<Vector2> taken)
    {
        Look = CircleLook.Of(circle);
        _cells.Clear();
        var points = map.Legs.SelectMany(l => roads.Line(l.From, l.To).Where((_, i) => i % 3 == 0).Select(p => (p, l.Ground))).ToList();
        var target = taken[^1];
        // the landmark stands above or below the target, whichever side the roads leave more room on
        Mark = new[] { new Vector2(target.X + 14f, target.Y - 58f), new Vector2(target.X + 14f, target.Y + 132f) }.OrderByDescending(m => points.Min(q => q.p.DistanceTo(m - new Vector2(0, 40f)))).First();
        for (int row = -1; row * H / 2f < size.Y + H; row++)
            for (int col = -1; col * W < size.X + W; col++)
            {
                var c = new Vector2(col * W + (row & 1) * W / 2f, row * H / 2f);
                // the edge between two kinds of ground is ragged, never a straight cut
                int mix = Core.Art.Hash(new Vector2I(col, row), map.Legs[0].Km + map.Legs.Count * 7);
                var from = c + new Vector2(mix % 61 - 30, mix / 61 % 41 - 20);
                var near = points.OrderBy(q => q.p.DistanceSquaredTo(from)).First();
                float gap = points.Min(q => new Vector2(q.p.X - c.X, (q.p.Y - c.Y + 8f) * 1.5f).Length());
                bool room = gap > 41f && taken.All(n => new Vector2(n.X - c.X, (n.Y - c.Y) * 1.2f).Length() > 58f) && new Vector2(Mark.X - c.X, Mark.Y - 34f - c.Y).Length() > 74f;
                string block = !room || mix % 7 == 0 ? "" : gap > 78f && mix % 3 == 0 ? Look.Filler : near.Ground;
                _cells.Add(new Cell(c, near.Ground, block));
            }
        QueueRedraw();
    }

    /// <summary>The flat colour of a kind of ground, always the same for the same name.</summary>
    static Color Flat(string ground, CircleLook look)
    {
        int h = Core.Art.Hash(new Vector2I(ground.Length, ground[0] * 7 + ground[^1]), 3);
        return look.Ground.Lightened(0.02f + h % 5 * 0.022f);
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), Look.Ground.Darkened(0.35f));
        foreach (var c in _cells)
        {
            var d = new[] { c.At + new Vector2(0, -H / 2f), c.At + new Vector2(W / 2f, 0), c.At + new Vector2(0, H / 2f), c.At + new Vector2(-W / 2f, 0) };
            DrawColoredPolygon(d, Flat(c.Ground, Look));
            DrawPolyline(d.Append(d[0]).ToArray(), new Color(Look.Tint, 0.07f), 1f);
        }
        foreach (var c in _cells.Where(c => c.Block != ""))
        {
            var t = Core.Art.Tex(Art(c.Block));
            DrawTexture(t, new Vector2(c.At.X - t.GetWidth() / 2f, c.At.Y + H / 2f + 4f - t.GetHeight()).Round(), new Color(Look.Tint.Darkened(0.24f), 0.9f));
        }
        var mark = Core.Art.Tex(Look.Landmark);
        DrawTexture(mark, (Mark - new Vector2(mark.GetWidth() / 2f, mark.GetHeight())).Round(), Look.Tint.Lerp(Colors.White, 0.55f));
        Look.Rim(this, Size, new Color(Look.Tint, 0.38f), 0f);
    }
}
