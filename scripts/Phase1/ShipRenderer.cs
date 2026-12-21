using System.Collections.Generic;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase1;

/// <summary>Draws the ship deck in strict 2:1 iso: floors first, then depth-sorted walls, props, loot and crew.</summary>
public static class ShipRenderer
{
    static readonly Color Floor = new(0.22f, 0.23f, 0.21f);
    static readonly Color Grate = new(0.26f, 0.25f, 0.20f);
    static readonly Color Wall = new(0.30f, 0.30f, 0.27f);
    static readonly Color HatchA = new(0.55f, 0.36f, 0.10f);
    static readonly Color HatchB = new(0.75f, 0.18f, 0.12f);

    public static void Draw(ShipScene s, GameState st, float t)
    {
        var g = s.Grid;
        float pulse = 0.5f + 0.5f * Mathf.Sin(t * 6f);

        for (int y = 0; y < g.Height; y++)
        for (int x = 0; x < g.Width; x++)
        {
            char ch = g.At(x, y);
            if (ch == ' ' || ch == '#') continue;
            var cell = new Vector2I(x, y);
            if (ch == 'H') IsoDraw.Tile(s, cell, HatchA.Lerp(HatchB, pulse), true);
            else IsoDraw.Tile(s, cell, ch == ',' ? Grate : Floor, ch == ',');
        }
        foreach (var (label, at) in ShipLayout.Rooms)
            IsoDraw.Label(s, Iso.ToScreen(at), label, new Color(0.7f, 0.7f, 0.6f, 0.55f), 11);
        IsoDraw.Glow(s, new Vector2(27.5f, 8f), new Color(1f, 0.45f, 0.1f), 70f + 10f * pulse);

        // depth-sorted drawables
        var list = new List<(float depth, System.Action draw)>();
        var propDone = new HashSet<char>();
        for (int y = 0; y < g.Height; y++)
        for (int x = 0; x < g.Width; x++)
        {
            char ch = g.At(x, y);
            var cell = new Vector2I(x, y);
            if (ch == '#')
            {
                bool back = x == 0 || y == 0;
                float h = back ? 46f : 12f;
                list.Add((x + y - 0.01f, () => IsoDraw.Block(s, cell, h, Wall)));
            }
            else if (g.IsProp(x, y))
            {
                // per-cell blocks keep depth sorting correct against crew; seams read as bolted panels
                var (lbl, col, hgt) = ShipLayout.Prop(ch);
                float inset = ch switch { 'P' => 0.06f, 'c' => 0.1f, _ => 0f };
                list.Add((x + y, () => IsoDraw.Block(s, cell, hgt, col, inset)));
                if (lbl != "" && ch != 'P' && propDone.Add(ch))
                {
                    var (min, max) = g.PropBounds(ch);
                    var c = Iso.ToScreen(new Vector2((min.X + max.X) / 2f, (min.Y + max.Y) / 2f));
                    list.Add((max.X + max.Y + 0.5f, () => IsoDraw.Label(s, c + new Vector2(0, -hgt - 8), lbl, new Color(0.8f, 0.8f, 0.7f), 10)));
                }
            }
        }

        foreach (var it in s.Loot)
        {
            var item = it;
            float inset = item.Def.Size switch { ItemSize.Small => 0.33f, ItemSize.Medium => 0.24f, _ => 0.12f };
            float h = item.Def.Size switch { ItemSize.Small => 7f, ItemSize.Medium => 12f, _ => 18f };
            list.Add((item.Cell.X + item.Cell.Y + 0.02f, () =>
            {
                IsoDraw.Glow(s, item.Cell, item.Def.Color, 26f);
                IsoDraw.Block(s, item.Cell, h, item.Def.Color, inset);
            }));
        }

        foreach (var c in st.Crew)
        {
            if (c.Status == CrewStatus.Boarded) continue;
            var cm = c;
            bool slumped = cm.Status is CrewStatus.Asleep or CrewStatus.Lax;
            list.Add((cm.Pos.X + cm.Pos.Y + 0.05f, () =>
            {
                IsoDraw.Capsule(s, cm.Pos, cm.Color, 34f, false, slumped);
                if (slumped)
                {
                    IsoDraw.Marker(s, cm.Pos, new Color(1f, 0.85f, 0.2f), Mathf.Sin(t * 5f), 30f);
                    IsoDraw.Label(s, Iso.ToScreen(cm.Pos) + new Vector2(0, -52), "Zz " + cm.Name.Split(' ')[0], new Color(1f, 0.9f, 0.5f), 11);
                }
                else if (cm.Status == CrewStatus.Abandoned)
                    IsoDraw.Label(s, Iso.ToScreen(cm.Pos) + new Vector2(0, -46), "ABANDONED", new Color(1f, 0.3f, 0.3f), 11);
            }));
        }

        var cmdr = st.Commander;
        list.Add((cmdr.Pos.X + cmdr.Pos.Y + 0.06f, () =>
        {
            IsoDraw.Capsule(s, cmdr.Pos, cmdr.Color, 38f, true);
            IsoDraw.Label(s, Iso.ToScreen(cmdr.Pos) + new Vector2(0, -50), "CMDR", new Color(1f, 0.85f, 0.4f), 11);
        }));

        list.Sort((a, b) => a.depth.CompareTo(b.depth));
        foreach (var (_, draw) in list) draw();

        IsoDraw.Label(s, Iso.ToScreen(new Vector2(27.5f, 8f)) + new Vector2(0, -60), "DROP HATCH", new Color(1f, 0.6f, 0.2f), 14);
    }
}
