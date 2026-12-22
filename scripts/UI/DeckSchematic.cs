using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>Phosphor line drawing of the hull on the main menu: the three decks as an exploded 2:1 isometric stack inside their armour.
/// Built from the real deck plans and HullForm, so it always matches the game.</summary>
public partial class DeckSchematic : Control
{
    /// <summary>Scale of the 64x32 diamond, and how deep the armour is drawn.</summary>
    const float K = 0.42f, Depth = 15f;
    readonly List<DeckGrid> _decks = TankLayout.BuildDecks();
    readonly List<(Vector2 a, Vector2 b)[]> _walls;
    float _t;

    public DeckSchematic() => _walls = _decks.Select(g => RoomEdge(g).ToArray()).ToList();

    public override void _Ready() => MouseFilter = MouseFilterEnum.Ignore;
    public override void _Process(double delta) { _t += (float)delta; QueueRedraw(); }

    /// <summary>The line between the rooms and their walls, cell edge by cell edge.</summary>
    static IEnumerable<(Vector2, Vector2)> RoomEdge(DeckGrid g)
    {
        bool Room(int x, int y) => g.At(x, y) is not ('#' or ' ');
        for (int y = 0; y <= g.Height; y++)
        for (int x = 0; x <= g.Width; x++)
        {
            var c = new Vector2(x - 0.5f, y - 0.5f);
            if (Room(x, y) != Room(x, y - 1)) yield return (c, c + Vector2.Right);
            if (Room(x, y) != Room(x - 1, y)) yield return (c, c + Vector2.Down);
        }
    }

    public override void _Draw()
    {
        float gap = Mathf.Min(158f, (Size.Y - 40f) / 3f);
        int scan = (int)(_t * 0.5f) % 3;
        var keel = new Vector2(Size.X / 2f - 40f, 0f);
        Vector2 Origin(int d) => keel + new Vector2(0f, 30f + d * gap);
        for (int d = _decks.Count - 1; d >= 0; d--) Deck(d, Origin(d), d == scan);

        // the lift shaft ties the three together
        var (min, max) = _decks[0].PropBounds('L');
        foreach (var c in new[] { new Vector2(min.X - 0.5f, max.Y + 0.5f), new Vector2(max.X + 0.5f, min.Y - 0.5f) })
            DrawDashedLine(Origin(0) + Iso.ToScreen(c) * K, Origin(2) + Iso.ToScreen(c) * K, new Color(UiKit.Amber, 0.4f), 1f, 4f);
    }

    void Deck(int d, Vector2 origin, bool hot)
    {
        var g = _decks[d];
        var line = hot ? UiKit.Phosphor : UiKit.PhosphorDim;
        Vector2 P(Vector2 c) => origin + Iso.ToScreen(c) * K;
        Vector2[] Cell(float x, float y) => new[] { P(new(x - 0.5f, y - 0.5f)), P(new(x + 0.5f, y - 0.5f)), P(new(x + 0.5f, y + 0.5f)), P(new(x - 0.5f, y + 0.5f)) };

        // armour: a solid slab, so a deck hides the one below where they overlap
        var ring = HullForm.Outline(d).Select(P).ToArray();
        var down = new Vector2(0, Depth);
        DrawColoredPolygon(ring.Select(p => p + down).ToArray(), CrtSkin.Glass);
        for (int i = 0; i < ring.Length; i++)
        {
            Vector2 a = ring[i], b = ring[(i + 1) % ring.Length];
            if (a.X >= b.X) continue; // only the sides that face us
            DrawColoredPolygon(new[] { a, b, b + down, a + down }, CrtSkin.Glass);
            DrawLine(a + down, b + down, new Color(line, 0.7f), 1f);
            DrawLine(a, a + down, new Color(line, 0.7f), 1f);
            DrawLine(b, b + down, new Color(line, 0.7f), 1f);
        }
        DrawColoredPolygon(ring, CrtSkin.Glass.Lerp(line, 0.07f));
        DrawPolyline(ring.Append(ring[0]).ToArray(), line, hot ? 2f : 1.3f);
        if (d == 0)
            foreach (var (from, to) in HullForm.Barrels)
            {
                DrawLine(P(from), P(to), CrtSkin.Ink, 8f);
                DrawLine(P(from), P(to), line, 5f);
                DrawLine(P(to.Lerp(from, 0.12f)), P(to), line, 8f);
                // the mantlet the barrel comes out of, on the front of its sponson
                var m = from + new Vector2(0f, 0.3f);
                DrawColoredPolygon(new[] { P(m + new Vector2(-0.8f, -0.9f)), P(m + new Vector2(0.8f, -0.9f)), P(m + new Vector2(0.8f, 0.9f)), P(m + new Vector2(-0.8f, 0.9f)) }, line);
            }

        for (int y = 0; y < g.Height; y++)
        for (int x = 0; x < g.Width; x++)
        {
            if (!g.IsProp(x, y) && g.At(x, y) != 'L') continue;
            DrawColoredPolygon(Cell(x, y), g.At(x, y) == 'L' ? new Color(UiKit.Amber, hot ? 0.5f : 0.25f) : new Color(line, hot ? 0.45f : 0.22f));
        }
        foreach (var (a, b) in _walls[d]) DrawLine(P(a), P(b), new Color(line, 0.65f), 1f);
        if (d == TankLayout.ScreenDeck) // the forward screen
            DrawLine(P(new(TankLayout.ScreenFrom - 0.5f, TankLayout.ScreenRow + 0.35f)), P(new(TankLayout.ScreenTo + 0.5f, TankLayout.ScreenRow + 0.35f)), new Color(UiKit.Amber, 0.65f + 0.35f * Mathf.Sin(_t * 3f)), 4f);
        // beside the starboard corner, clear of the plating: "DECK 1" over what it is
        var names = TankLayout.DeckNames[d].Split(" - ");
        var at = P(HullForm.Outline(d).MaxBy(p => Iso.ToScreen(p).X)) + new Vector2(14f, d == 0 ? 22f : 4f); // Deck 1: below the starboard gun
        DrawString(CrtSkin.Mono, at, names[0], HorizontalAlignment.Left, -1, 13, line);
        DrawString(CrtSkin.Mono, at + new Vector2(0f, 15f), names[^1], HorizontalAlignment.Left, -1, 11, new Color(line, 0.8f));
    }
}
