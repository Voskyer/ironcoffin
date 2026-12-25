using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Away;

/// <summary>Draws a room off the hull in strict 2:1 iso: floor, then walls, things, people and machines sorted back to front.
/// Walls behind the room stand tall, walls towards the eye are a kerb. There are no windows in any of them.</summary>
public static class AwayRenderer
{
    static readonly string[] Floors = { "tank_floor/rust", "tank_floor/patched", "tank_floor/plain", "tank_floor/bolted", "tank_floor/tread_scuffed", "tank_floor/oil", "tank_floor/drain" };
    static readonly string[] Walls = { "tank_wall/ribbed", "tank_wall/conduits", "tank_wall/ribs_heavy", "tank_wall/vents", "tank_wall/cable_junction", "tank_wall/fuse_panel", "tank_wall/gauges" };
    static readonly Color Amber = new("f2c45a"), Green = new("8be08a"), Red = new("e0503a");

    public static string FloorOf(RoomDef r, Vector2I c) { var set = r.Floors.Length > 0 ? r.Floors : Floors; return set[Art.Hash(c, 5) % set.Length]; }
    public static string WallOf(RoomDef r, Vector2I c) { var set = r.Walls.Length > 0 ? r.Walls : Walls; return set[(c.X + c.Y * 3) % set.Length]; }

    public static void Draw(AwayScene s)
    {
        var room = s.Shown;
        if (room == null) return;
        var run = s.Run;
        var k = run.Stage == AwayStage.Fight ? run.Fight : null;
        float t = s.Anim;
        int w = AwayGrid.Width(room), h = room.Rows.Length;

        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            var c = new Vector2I(x, y);
            char ch = AwayGrid.At(room, c);
            if (ch is ' ' or '#') continue;
            bool way = c == room.Entry || c == room.Exit && room.Exit != room.Entry;
            Art.Floor(s, c, way ? "tank_floor/hazard" : FloorOf(room, c));
        }
        if (k != null) Ground(s, k, t);

        var list = new List<(float depth, Action draw)>();
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            var c = new Vector2I(x, y);
            char ch = AwayGrid.At(room, c);
            if (ch == '#')
            {
                string tile = AwayGrid.Tall(room, c) ? WallOf(room, c) : "tank_wall/low";
                list.Add((x + y - 0.01f, () => Art.Block(s, c, tile)));
            }
            else if (ch is not (' ' or '.' or ','))
            {
                bool broken = k != null && k.Broken.Contains(c);
                string tile = broken ? "away/rubble" : room.Props.TryGetValue(ch, out string p) ? p : "";
                if (tile == "" || !Art.Exists(tile)) continue;
                string tier = k != null && k.Cover.TryGetValue(c, out string id) ? id : "";
                list.Add((x + y, () =>
                {
                    Art.Block(s, c, tile, 0f, broken ? new Color(0.5f, 0.5f, 0.5f) : null);
                    if (tier != "") IsoDraw.Label(s, Iso.ToScreen(c) + new Vector2(0, -Art.BlockHeight(tile) - 6f), $"{AwayData.Tier(tier).Mitigation}%", tier == "heavy" ? Green : Amber, 10);
                }));
            }
        }

        if (k == null)
            foreach (var n in room.Nodes.Where(n => n.Kind != "forced" || run.Node == n))
            {
                var node = n;
                bool now = run.Node == node && run.Stage is AwayStage.Prompt or AwayStage.Card && run.Node == node, done = run.Done.Contains(node.Id);
                if (done && !now) continue;
                list.Add((node.At.X + node.At.Y + 0.6f, () =>
                {
                    float lift = Art.Exists(PropAt(room, node.At)) ? Art.BlockHeight(PropAt(room, node.At)) + 16f : 40f;
                    IsoDraw.Marker(s, node.At, now ? Amber : new Color(Amber, 0.45f), Mathf.Sin(t * (now ? 5f : 2f)), lift);
                }));
            }
        else
            for (int i = 0; i < k.Def.Caches.Count; i++)
            {
                if (k.Opened.Contains(i)) continue;
                var cache = k.Def.Caches[i];
                list.Add((cache.At.X + cache.At.Y + 0.6f, () =>
                {
                    float lift = Art.Exists(PropAt(room, cache.At)) ? Art.BlockHeight(PropAt(room, cache.At)) + 14f : 30f;
                    IsoDraw.Marker(s, cache.At, Green, Mathf.Sin(t * 3f), lift);
                    int row = k.Def.Caches.IndexOf(cache) % 2;
                    IsoDraw.Label(s, Iso.ToScreen(cache.At) + new Vector2(0, -lift - 20f - row * 12f), s.Picked != null && k.CacheBy(s.Picked) == cache ? $"{cache.Name}: [F] {(cache.Kind == "salvage" ? "STRIP" : "SEARCH")}" : cache.Name, Green, 9);
                }));
            }

        foreach (var actor in s.Actors.Where(a => !a.Gone))
        {
            var a = actor;
            list.Add((a.Pos.X + a.Pos.Y + (a.Down ? 0.02f : 0.05f), () =>
            {
                AwayArt.Draw(s, a, t, Colors.White);
                bool named = !a.Foe || k != null && k.On(s.Hover) is { } under && s.ActorOf(under) == a;
                AwayArt.Tag(s, a, a.Foe ? Red : a.Machine ? Green : Amber, named);
            }));
        }
        list.Sort((a, b) => a.depth.CompareTo(b.depth));
        foreach (var (_, draw) in list) draw();

        foreach (var f in s.Effects) Effect(s, f);
        if (k != null && !k.Over && s.Picked is { } me && k.On(s.Hover) is { Ours: false } aim && s.Showing == "fight")
        {
            var odds = me.Gun != null ? k.OddsOf(me, aim) : default;
            var from = Iso.ToScreen(me.At) + new Vector2(0, -36); var to = Iso.ToScreen(aim.At) + new Vector2(0, -36);
            s.DrawDashedLine(from, to, me.Gun != null && odds.Sight ? Amber : new Color(Red, 0.7f), 1.5f, 6f);
        }
        var exit = room.Entry;
        IsoDraw.Label(s, Iso.ToScreen(exit) + new Vector2(0, 22), run.RoomIndex == 0 || k != null ? "OUR LIFT" : "THE WAY BACK", new Color(1f, 0.6f, 0.2f), 11);
    }

    static string PropAt(RoomDef r, Vector2I c) => r.Props.TryGetValue(AwayGrid.At(r, c), out string p) ? p : "";

    /// <summary>Under everybody's feet in a fight: where the one who is picked can get to, and the cells that lead out.</summary>
    static void Ground(AwayScene s, Skirmish k, float t)
    {
        foreach (var e in k.Def.Exits) s.DrawColoredPolygon(Iso.Diamond(Iso.ToScreen(e), 0f, 0.92f), new Color(1f, 0.6f, 0.2f, 0.22f + 0.08f * Mathf.Sin(t * 3f)));
        if (k.Over || s.Picked == null || s.Showing != "fight") return;
        foreach (var (cell, steps) in k.Reach(s.Picked))
        {
            if (steps == 0) continue;
            var d = Iso.Diamond(Iso.ToScreen(cell), 0f, 0.86f);
            s.DrawColoredPolygon(d, new Color(0.25f, 0.64f, 0.34f, cell == s.Hover ? 0.5f : 0.2f));
            s.DrawPolyline(d.Append(d[0]).ToArray(), new Color(0.55f, 0.88f, 0.54f, 0.5f), 1f);
        }
    }

    /// <summary>Each kind of weapon looks like itself: the sidearm a thin quick line, the rifle a long hard one, the breaching gun a cone, the torch a tongue of flame.</summary>
    static void Effect(CanvasItem ci, Fx f)
    {
        float a = 1f - f.Age / f.Life;
        var from = Iso.ToScreen(f.From) + new Vector2(0, -40);
        var to = Iso.ToScreen(f.To) + new Vector2(0, -38);
        var dir = (to - from).Normalized();
        if (!f.Hit && f.Kind != "smash") to += dir * 46f + new Vector2(-dir.Y, dir.X) * 12f; // past them, into the wall
        switch (f.Kind)
        {
            case "smash":
                for (int i = 0; i < 6; i++)
                {
                    float r = 6f + 30f * (1f - a), ang = i * 1.05f;
                    IsoDraw.DrawEllipse(ci, Iso.ToScreen(f.From) + new Vector2(Mathf.Cos(ang) * r, -18f + Mathf.Sin(ang) * r * 0.5f), 7f * a + 2f, 4f * a + 1f, new Color(0.6f, 0.58f, 0.52f, 0.6f * a));
                }
                break;
            case "torch":
                for (int i = 0; i < 7; i++)
                {
                    var p = from.Lerp(to, i / 6f) + new Vector2(0, Mathf.Sin(f.Age * 40f + i) * 3f);
                    IsoDraw.DrawEllipse(ci, p, 9f - i * 0.6f, 6f - i * 0.4f, new Color(1f, 0.55f + 0.05f * i, 0.15f, 0.55f * a));
                }
                IsoDraw.DrawEllipse(ci, from + dir * 8f, 5f, 4f, new Color(0.6f, 0.8f, 1f, a));
                break;
            case "breacher":
                for (int i = -2; i <= 2; i++)
                {
                    var end = to + new Vector2(-dir.Y, dir.X) * i * 9f;
                    ci.DrawLine(from, end, new Color(1f, 0.8f, 0.4f, 0.55f * a), 2f);
                }
                IsoDraw.DrawEllipse(ci, from + dir * 12f, 14f * a + 4f, 9f * a + 3f, new Color(1f, 0.9f, 0.6f, 0.8f * a));
                break;
            case "rifle":
                ci.DrawLine(from, to, new Color(1f, 0.75f, 0.3f, 0.5f * a), 4f);
                ci.DrawLine(from, to, new Color(1f, 0.98f, 0.85f, a), 1.5f);
                IsoDraw.DrawEllipse(ci, from + dir * 10f, 7f, 5f, new Color(1f, 0.9f, 0.6f, a));
                break;
            default:
                var head = from.Lerp(to, Mathf.Min(1f, f.Age / f.Life * 2.2f));
                ci.DrawLine(head - dir * 26f, head, new Color(1f, 0.9f, 0.55f, a), 1.5f);
                IsoDraw.DrawEllipse(ci, from + dir * 8f, 4f, 3f, new Color(1f, 0.9f, 0.6f, a));
                break;
        }
    }
}
