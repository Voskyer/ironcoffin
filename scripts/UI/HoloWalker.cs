using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>The PALE ANCHOR as the war table draws her: a small projected wireframe on the same 2:1 diamond as the decks, her own armour
/// outline (HullForm) carried on two legs. Scanlines, a slow pulse and a ring on the ground. All lines, no image files.</summary>
public static class HoloWalker
{
    /// <summary>Grid units to map pixels, how high the belly hangs, and how tall the whole figure is.</summary>
    const float K = 1.25f, Belly = 19f;
    public const float Height = 54f, Reach = 28f;
    static readonly Color Beam = new("a9f5c0"), Dim = new("3fa356"), Dark = new(0.012f, 0.05f, 0.032f, 0.88f);

    /// <summary>Three slabs, belly to roof: which deck's outline, how much of it, and its floor and roof.</summary>
    static readonly (int deck, float size, float from, float to)[] Slabs = { (2, 0.86f, 0f, 6f), (1, 1f, 6f, 13f), (0, 0.74f, 13f, 19f) };

    /// <summary>`feet` is the point on the map, `along` the way the road runs, `gait` 0..1 and `step` 0..1 as in HoloTrack.</summary>
    public static void Draw(CanvasItem ci, Vector2 feet, Vector2 along, float gait, float step, float t, bool lit)
    {
        // the projector: a ring on the ground and a faint cone up to the hull
        float pulse = 0.82f + 0.18f * Mathf.Sin(t * 1.6f);
        float power = lit ? pulse : 0.45f * pulse;
        var ring = Enumerable.Range(0, 29).Select(i => feet + new Vector2(Mathf.Cos(i * Mathf.Tau / 28f), 0.5f * Mathf.Sin(i * Mathf.Tau / 28f)) * 20f).ToArray();
        ci.DrawColoredPolygon(ring[..^1], new Color(Dark, 0.8f));
        ci.DrawPolyline(ring, new Color(CrtSkin.Amber3, 0.85f * power), 1.5f);
        ci.DrawPolyline(ring.Select(p => feet + (p - feet) * (0.72f + 0.06f * pulse)).ToArray(), new Color(Beam, 0.35f * power), 1f);
        ci.DrawColoredPolygon(new[] { feet + new Vector2(-19f, 0f), feet + new Vector2(19f, 0f), feet + new Vector2(27f, -40f), feet + new Vector2(-27f, -40f) }, new Color(Beam, 0.05f * power));

        // a projection this old slips sideways now and then
        float slip = Mathf.PosMod(t, 5.3f) < 0.09f ? 2f : 0f;
        float bob = gait * 1.6f * Mathf.Abs(Mathf.Sin(step * Mathf.Tau));
        bool up = along.Y <= 0f;                          // the bow lies along the diamond axis nearest to the road
        Vector2 P(float side, float ahead, float high)
        {
            var g = up ? new Vector2(side, -ahead) : new Vector2(ahead, side);
            return feet + new Vector2((g.X - g.Y) * K, (g.X + g.Y) * K * 0.5f - high) + new Vector2(slip, 0f);
        }
        var line = new Color(Beam, power);
        var soft = new Color(Dim, power);

        // the far leg, the hull over it, then the near leg
        Leg(-1);
        void Leg(int s)
        {
            float swing = step * Mathf.Tau + (s > 0 ? Mathf.Pi : 0f);
            float ahead = gait * 4.5f * Mathf.Cos(swing), lift = gait * 4f * Mathf.Max(0f, Mathf.Sin(swing));
            Vector2 hip = P(s * 6f, 0f, Belly + 3f + bob), knee = P(s * 7.5f, 3.2f + ahead * 0.6f, Belly * 0.52f + lift), ankle = P(s * 7f, ahead - 0.5f, 3f + lift);
            foreach (var (a, b, w) in new[] { (hip, knee, 6f), (knee, ankle, 5f) })
            {
                ci.DrawLine(a, b, Dark, w + 2f);
                var n = (b - a).Normalized().Orthogonal() * w * 0.5f;
                ci.DrawLine(a + n, b + n, line, 1.2f); ci.DrawLine(a - n, b - n, line, 1.2f);
            }
            ci.DrawCircle(knee, 2.6f, Dark); ci.DrawArc(knee, 2.6f, 0f, Mathf.Tau, 12, line, 1.2f);
            var pad = new[] { P(s * 7f - 3f, ahead - 3.4f, lift), P(s * 7f + 3f, ahead - 3.4f, lift), P(s * 7f + 3f, ahead + 4f, lift), P(s * 7f - 3f, ahead + 4f, lift) };
            Slab(pad, 3f, line, soft);
        }
        void Slab(Vector2[] floor, float tall, Color edge, Color inner)
        {
            var roof = floor.Select(p => p - new Vector2(0f, tall)).ToArray();
            var shell = Geometry2D.ConvexHull(floor.Concat(roof).ToArray());
            ci.DrawColoredPolygon(shell[..^1], Dark);
            ci.DrawColoredPolygon(roof, new Color(edge, 0.10f));
            for (int i = 0; i < floor.Length; i++)
            {
                int j = (i + 1) % floor.Length;
                if (floor[j].X == floor[i].X) continue;
                if (floor[i].Y >= shell.Average(p => p.Y)) ci.DrawLine(floor[i], roof[i], inner, 1f);
            }
            ci.DrawPolyline(roof.Append(roof[0]).ToArray(), inner, 1f);
            ci.DrawPolyline(shell, edge, 1.4f);
        }
        float mid = HullForm.Outline(1).Average(p => p.Y);
        foreach (var (deck, size, from, to) in Slabs)
        {
            var floor = HullForm.Outline(deck).Select(p => P((p.X - HullForm.Keel) * size, (mid - p.Y) * size, Belly + from + bob)).ToArray();
            Slab(floor, to - from, line, soft);
        }
        foreach (int s in new[] { -1, 1 })                 // the two main guns, out past the bow
        {
            Vector2 breech = P(s * 7.6f, 4f, Belly + 15f + bob), muzzle = P(s * 7.6f, 14.5f, Belly + 15f + bob);
            ci.DrawLine(breech, muzzle, Dark, 5f); ci.DrawLine(breech, muzzle, line, 2.4f);
            ci.DrawLine(muzzle.Lerp(breech, 0.14f), muzzle, line, 4f);
        }
        Leg(1);

        // scanlines: dark ones standing still, one bright one climbing
        float top = feet.Y - Height - 4f;
        for (float y = Mathf.Round(top) + 0.5f; y < feet.Y + 9f; y += 3f) ci.DrawLine(new Vector2(feet.X - Reach, y), new Vector2(feet.X + Reach, y), new Color(0.01f, 0.03f, 0.018f, 0.34f), 1f);
        float climb = feet.Y + 8f - Mathf.PosMod(t * 15f, Height + 14f);
        float half = Reach * 0.85f;
        ci.DrawLine(new Vector2(feet.X - half, climb), new Vector2(feet.X + half, climb), new Color(Beam, 0.28f * power), 1.5f);
    }
}
