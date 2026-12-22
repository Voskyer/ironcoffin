using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>Every steel plate lies flush on the flat face of its own unit: inside the edges, on solid metal, and with nothing standing in front of it (v0.15).</summary>
public static class PlateTests
{
    static readonly Dictionary<string, Image> Pictures = new();
    static Image Picture(string tile)
    {
        if (!Pictures.TryGetValue(tile, out var img)) Pictures[tile] = img = Image.LoadFromFile(ProjectSettings.GlobalizePath($"res://assets/art/{tile}.png"));
        return img;
    }

    /// <summary>What stands on a cell: its tile, and the front cell it is drawn from.</summary>
    static (string tile, Vector2I at) Standing(int deck, Vector2I c)
    {
        var g = TankLayout.Plan[deck];
        if (g.At(c) == '#') return (TankArt.WallTile(deck, c), c);
        if (!TankArt.HasProp(deck, c)) return (null, c);
        string tile = TankArt.PropTile(deck, c);
        if (tile != TankArt.Covered) return (tile, c);
        // a big machine is drawn once, from its front cell
        foreach (var step in new[] { new Vector2I(1, 1), new Vector2I(1, 0), new Vector2I(0, 1) })
            if (TankArt.HasProp(deck, c + step) && TankArt.PropTile(deck, c + step) is var t && t != TankArt.Covered && Picture(t).GetWidth() > 64) return (t, c + step);
        return (null, c);
    }

    static bool Solid(string tile, Vector2I at, Vector2 p)
    {
        var img = Picture(tile);
        var px = (Vector2I)(p - Iso.ToScreen(at) + new Vector2(img.GetWidth() / 2f, img.GetHeight() - 16)).Floor();
        return px.X >= 0 && px.Y >= 0 && px.X < img.GetWidth() && px.Y < img.GetHeight() && img.GetPixelv(px).A > 0.5f;
    }

    public static void Run()
    {
        var (past, thin, hidden, uneven) = (new List<string>(), new List<string>(), new List<string>(), new List<string>());
        foreach (var s in TankSigns.All)
        {
            string name = s.Text.Replace("\n", " ");
            var g = TankLayout.Plan[s.Deck];
            var blocks = s.Blocks.Select(b => Standing(s.Deck, b)).ToList();
            if (blocks.Any(b => b.tile == null)) { past.Add($"{name}: part of it hangs over an empty cell"); continue; }
            // the face it lies on: 32 pixels a block, as tall as the lowest of them
            float tall = blocks.Min(b => Picture(b.tile).GetHeight() - Picture(b.tile).GetWidth() / 2f);
            if (blocks.Select(b => Picture(b.tile).GetHeight()).Distinct().Count() > 1) uneven.Add(name);
            var floor = Iso.ToScreen(s.Cell);
            float slope = s.Face == Mount.Left ? 0.5f : -0.5f;
            var (from, to) = s.Face == Mount.Left ? (-32f * s.Span, 0f) : (0f, 32f * s.Span);
            var corners = TankSigns.Corners(s);
            foreach (var p in corners.Select(c => c - floor))
            {
                float up = 16f + slope * p.X - p.Y; // height of this corner above the foot of the face
                if (p.X < from + 1f || p.X > to - 1f || up < 1f || up > tall - 1f) { past.Add($"{name}: corner at {p.X:0.#}, {up:0.#} of a face {from:0}..{to:0} by {tall:0}"); break; }
            }
            // sampled all over: metal behind it, and no block drawn later covering it
            var over = new HashSet<string>();
            int air = 0;
            for (int i = 0; i <= 12; i++)
            for (int j = 0; j <= 6; j++)
            {
                var p = corners[0].Lerp(corners[1], 0.02f + 0.08f * i).Lerp(corners[3].Lerp(corners[2], 0.02f + 0.08f * i), 0.05f + 0.15f * j);
                if (!blocks.Any(b => Solid(b.tile, b.at, p))) air++;
                for (int y = 0; y < g.Height; y++)
                for (int x = 0; x < g.Width; x++)
                    if (x + y > s.Cell.X + s.Cell.Y && Standing(s.Deck, new(x, y)) is { tile: not null } front && front.at == new Vector2I(x, y) && !blocks.Any(b => b.at == front.at) && Solid(front.tile, front.at, p)) over.Add($"{front.tile} at {x},{y}");
            }
            if (air > 0) thin.Add($"{name}: {air} of 91 points over nothing");
            if (over.Count > 0) hidden.Add($"{name} behind {string.Join(" and ", over)}");
        }
        Check("plates: every one lies wholly inside the flat face of its own unit", past.Count == 0, string.Join("; ", past));
        Check("plates: every one has solid metal behind all of it, on blocks of one height", thin.Count == 0 && uneven.Count == 0, string.Join("; ", thin.Concat(uneven)));
        Check("plates: no console, crate or kerb stands in front of one", hidden.Count == 0, string.Join("; ", hidden));
    }
}
