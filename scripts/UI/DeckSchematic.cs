using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>Phosphor line drawing of the tank's three decks as an exploded 2:1 isometric stack (main menu emblem).
/// Built from the real deck grids, so it always matches the layout.</summary>
public partial class DeckSchematic : Control
{
    readonly System.Collections.Generic.List<DeckGrid> _decks = TankLayout.BuildDecks();
    float _t;

    public override void _Ready() => MouseFilter = MouseFilterEnum.Ignore;
    public override void _Process(double delta) { _t += (float)delta; QueueRedraw(); }

    public override void _Draw()
    {
        const float k = 0.42f; // scale of the 64x32 diamond
        float gap = Mathf.Min(150f, (Size.Y - 40f) / 3f);
        int scan = (int)(_t * 0.5f) % 3;
        for (int d = 0; d < _decks.Count; d++)
        {
            var g = _decks[d];
            var origin = new Vector2(Size.X / 2f + (g.Height - g.Width) * 8f * k, 26f + d * gap);
            Vector2 P(float x, float y) => origin + Iso.ToScreen(new Vector2(x, y)) * k;
            bool hot = d == scan;
            var line = hot ? UiKit.Phosphor : UiKit.PhosphorDim;
            for (int y = 0; y < g.Height; y++)
            for (int x = 0; x < g.Width; x++)
            {
                char ch = g.At(x, y);
                if (ch == '#' || ch == ' ' || DeckGrid.IsWalkableChar(ch) && ch != 'L') continue;
                var pts = new[] { P(x - 0.5f, y - 0.5f), P(x + 0.5f, y - 0.5f), P(x + 0.5f, y + 0.5f), P(x - 0.5f, y + 0.5f) };
                DrawColoredPolygon(pts, ch == 'L' ? new Color(UiKit.Amber, hot ? 0.5f : 0.25f) : new Color(line, hot ? 0.45f : 0.22f));
            }
            var hull = new[] { P(-0.5f, -0.5f), P(g.Width - 0.5f, -0.5f), P(g.Width - 0.5f, g.Height - 0.5f), P(-0.5f, g.Height - 0.5f), P(-0.5f, -0.5f) };
            DrawPolyline(hull, line, hot ? 2f : 1.2f);
            var tag = P(g.Width - 0.5f, g.Height - 0.5f) + new Vector2(-20, 22);
            DrawString(CrtSkin.Mono, new Vector2(Size.X / 2f + 120, tag.Y - 30), TankLayout.DeckNames[d], HorizontalAlignment.Left, -1, 12, line);
        }
    }
}
