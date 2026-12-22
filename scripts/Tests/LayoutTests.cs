using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase1;
using IronCoffin.Phase2;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>The station layout rule (CLAUDE.md): one hero piece among different supporting fixtures, never the same block stamped in a row.</summary>
public static class LayoutTests
{
    public static void Run()
    {
        var decks = TankLayout.BuildAll(); // the three decks and the eight rooms behind the sealed doors
        var bad = new List<string>();
        int stations = 0;
        for (int d = 0; d < decks.Count; d++)
        {
            int deck = d;
            var g = decks[d];
            stations += Stamped(g, $"deck {d + 1}", c => TankArt.HasProp(deck, c) ? TankArt.PropTile(deck, c) : null, bad);
            // the tank's walls bend: every tall fixture against every tall fixture beside it, on whichever wall
            foreach (var c in Cells(g).Where(c => g.IsWall(c.X, c.Y) && TankLayout.TallWall(g, c)))
                foreach (var n in new[] { c + Vector2I.Right, c + Vector2I.Down })
                    if (!TankLayout.IsScreen(deck, c) && g.IsWall(n.X, n.Y) && TankLayout.TallWall(g, n) && TankArt.WallTile(deck, c) == TankArt.WallTile(deck, n)) bad.Add($"deck {d + 1} wall {c}+{n}: {TankArt.WallTile(deck, c)} twice in a row");
        }
        Check("layout: no tank station stamps the same block twice, and no two neighbouring blocks match", bad.Count == 0 && stations >= 16, string.Join("; ", bad.Take(6)));

        bad.Clear();
        var ship = ShipLayout.Build();
        Stamped(ship, "ship", c => ShipRenderer.PropTile(ship.At(c), c, ship), bad);
        Walls(ship, "ship", ShipRenderer.WallTile, bad);
        Check("layout: the ship deck follows the same rule", bad.Count == 0, string.Join("; ", bad.Take(6)));

        Pods(ship);

        var tiles = new List<string>();
        for (int d = 0; d < decks.Count; d++)
        for (int y = 0; y < decks[d].Height; y++)
        for (int x = 0; x < decks[d].Width; x++)
        {
            var c = new Vector2I(x, y);
            if (decks[d].IsProp(x, y) && TankArt.HasProp(d, c)) tiles.Add(TankArt.PropTile(d, c));
            else if (decks[d].IsWall(x, y)) tiles.Add(TankArt.WallTile(d, c));
        }
        var missing = tiles.Distinct().Where(t => t != TankArt.Covered && !Art.Exists(t)).ToList();
        Check("layout: every fixture named in the layout exists as art", missing.Count == 0, string.Join(", ", missing));
        var scope = TankLayout.BuildStations().First(s => s.Id == "scope");
        var cells = Cells(decks[scope.Deck]).Where(c => decks[scope.Deck].At(c) == scope.Prop).ToList();
        Check("layout: the periscope is one hero block inside its station", cells.Count(c => TankArt.PropTile(scope.Deck, c) == "props/periscope") == 1 && cells.Count >= 3);
    }

    /// <summary>The starting ship's beds: six different 1x2 pictures the size of a Deck 2 bunk, whoever is still asleep has a sheet to match,
    /// and is woken from the floor cell beside their own pillow.</summary>
    static void Pods(DeckGrid ship)
    {
        var bad = new List<string>();
        var bunk = Art.Tex("props/bunk_hale").GetSize();
        var cells = Cells(ship).Where(c => ship.At(c) == 'P').ToHashSet();
        foreach (var (id, head) in ShipLayout.Pods)
        {
            var foot = head + Vector2I.Right;
            if (!cells.Remove(head) || !cells.Remove(foot)) bad.Add($"{id}: no pod at {head}");
            if (ShipRenderer.PropTile('P', head, ship) != TankArt.Covered || ShipRenderer.PropTile('P', foot, ship) != "props/pod_" + id) bad.Add($"{id}: drawn in pieces");
            else if (!Art.Exists("props/pod_" + id) || Art.Tex("props/pod_" + id).GetSize() != bunk) bad.Add($"{id}: not the size of a bunk");
        }
        foreach (var c in CrewRoster.Crewmates().Where(c => c.Status == CrewStatus.Asleep))
            if (ShipLayout.PodOf(c.Id) + Vector2I.Down != ShipLayout.CrewSpawn(c.Id) || !Art.Exists($"people/{c.Id}/sleep_pod")) bad.Add($"{c.Id} is not asleep in a pod of their own");
        Check("ship: six hypersleep pods, each one whole 1x2 bed, no two alike, sleepers in their own", bad.Count == 0 && cells.Count == 0 && ShipLayout.Pods.Select(p => p.id).Distinct().Count() == 6, string.Join("; ", bad));
    }

    static IEnumerable<Vector2I> Cells(DeckGrid g)
    {
        for (int y = 0; y < g.Height; y++)
        for (int x = 0; x < g.Width; x++) yield return new Vector2I(x, y);
    }

    /// <summary>Every prop cell has a tile; touching prop cells differ; a station (touching cells with the same letter) never reuses a tile.</summary>
    static int Stamped(DeckGrid g, string where, System.Func<Vector2I, string> tile, List<string> bad)
    {
        var props = Cells(g).Where(c => g.IsProp(c.X, c.Y) && g.At(c) != 'L').ToList();
        foreach (var c in props.Where(c => tile(c) == null)) bad.Add($"{where} {c}: no tile chosen");
        foreach (var c in props)
            foreach (var n in new[] { c + Vector2I.Right, c + Vector2I.Down })
                if (props.Contains(n) && tile(c) is not (null or TankArt.Covered) && tile(c) == tile(n)) bad.Add($"{where} {c}+{n}: {tile(c)} twice in a row");
        var seen = new HashSet<Vector2I>();
        int groups = 0;
        foreach (var start in props.Where(c => !seen.Contains(c)))
        {
            groups++;
            var group = new List<Vector2I>();
            var open = new Queue<Vector2I>();
            open.Enqueue(start); seen.Add(start);
            while (open.Count > 0)
            {
                var c = open.Dequeue();
                group.Add(c);
                foreach (var n in new[] { c + Vector2I.Right, c + Vector2I.Left, c + Vector2I.Up, c + Vector2I.Down })
                    if (props.Contains(n) && g.At(n) == g.At(start) && seen.Add(n)) open.Enqueue(n);
            }
            foreach (var dup in group.GroupBy(tile).Where(t => t.Key is not (null or TankArt.Covered) && t.Count() > 1)) bad.Add($"{where} station '{g.At(start)}': {dup.Key} used {dup.Count()} times");
        }
        return groups;
    }

    /// <summary>Along the two fixture walls, no block stands next to a copy of itself. (The low kerbs on the camera side are a rail, not fixtures.)</summary>
    static void Walls(DeckGrid g, string where, System.Func<Vector2I, string> tile, List<string> bad)
    {
        for (int x = 1; x < g.Width; x++)
            if (g.IsWall(x, 0) && g.IsWall(x - 1, 0) && tile(new Vector2I(x, 0)) == tile(new Vector2I(x - 1, 0))) bad.Add($"{where} back wall x{x}: {tile(new Vector2I(x, 0))} twice in a row");
        for (int y = 1; y < g.Height; y++)
            if (g.IsWall(0, y) && g.IsWall(0, y - 1) && tile(new Vector2I(0, y)) == tile(new Vector2I(0, y - 1))) bad.Add($"{where} left wall y{y}: {tile(new Vector2I(0, y))} twice in a row");
    }
}
