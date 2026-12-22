using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;

namespace IronCoffin.Mercy;

/// <summary>Draws the wreck in strict 2:1 iso: floor, then walls, wreckage and people sorted back to front. There are no windows, and nothing
/// of what is outside is ever drawn: it is a sound and a shake.</summary>
public static class MercyRenderer
{
    static readonly string[] Floors = { "rust", "patched", "oil", "tread_scuffed", "plain", "rust", "bolted", "patched" };
    static readonly Color Dark = new(0.34f, 0.33f, 0.36f), Torch = new(1f, 0.72f, 0.3f);

    public static void Draw(MercyScene s)
    {
        var r = s.Run;
        var g = r.Grid;
        float t = s.Anim;
        bool forward = r.Cmdr.Pos.Y < MercyPlan.Bulkhead; // the Commander is beyond the lift door
        Color Lit(Vector2I c) => c.Y < MercyPlan.Bulkhead && !r.DoorOpen ? Dark : Colors.White; // nobody has a lamp in there yet

        for (int y = 0; y < g.Height; y++)
        for (int x = 0; x < g.Width; x++)
        {
            char ch = g.At(x, y);
            if (ch is ' ' or '#') continue;
            var cell = new Vector2I(x, y);
            if (ch == 'H') Art.Floor(s, cell, "tank_floor/hazard", new Color(1f, 0.85f, 0.5f).Lerp(new Color(1f, 0.45f, 0.3f), AlertGlow.Breath(t)));
            else Art.Floor(s, cell, "tank_floor/" + Floors[Art.Hash(cell, 3) % Floors.Length], Lit(cell));
        }
        if (r.DoorOpen) Art.Floor(s, MercyPlan.Door, "tank_floor/hazard");

        var list = new List<(float depth, Action draw)>();
        for (int y = 0; y < g.Height; y++)
        for (int x = 0; x < g.Width; x++)
        {
            char ch = g.At(x, y);
            var cell = new Vector2I(x, y);
            if (cell == MercyPlan.Door) { list.Add((x + y + 0.3f, () => Door(s, forward))); continue; }
            if (ch == '#')
            {
                string tile = MercyPlan.Wall(g, cell);
                // the bulkhead goes thin once the Commander is behind it, so that nobody is lost from sight
                var tint = y == MercyPlan.Bulkhead && forward ? new Color(1, 1, 1, 0.3f) : Lit(cell + Vector2I.Down);
                list.Add((x + y - 0.01f, () => Art.Block(s, cell, tile, 0f, tint)));
            }
            else if (g.IsProp(x, y))
            {
                string tile = MercyPlan.Prop(g, cell);
                float drop = r.FellAt.TryGetValue(cell, out float at) ? Mathf.Max(0f, 1f - (at - r.TimeLeft) / 0.22f) * 90f : 0f;
                list.Add((x + y, () => { Art.Block(s, cell, tile, drop, Lit(cell)); if (ch == 'f') Fire(s, cell, t); }));
            }
        }

        foreach (var soul in r.Souls.Where(o => o.State != SoulState.Out))
        {
            var who = soul;
            var at = who.Body.Pos;
            bool held = who.State == SoulState.Trapped;
            if (!who.Found)
            {
                // nobody knows yet who is there: a mark on the places nobody has looked at, and no more
                if (!who.Beyond || r.DoorOpen) list.Add((at.X + at.Y + 0.04f, () => IsoDraw.Label(s, Iso.ToScreen(at) + new Vector2(0, -34), "?", new Color(1f, 0.85f, 0.4f, 0.7f + 0.3f * Mathf.Sin(t * 1.3f)), 20)));
                continue;
            }
            if (who.State == SoulState.Gone)
            {
                if (who.Id != "goat") list.Add((at.X + at.Y + 0.01f, () => Art.Lying(s, at, "mercy/" + who.Id, true, 0f, new Color(0.42f, 0.4f, 0.42f))));
                continue;
            }
            float lift = who.State == SoulState.Carried ? 20f : !held && who.Id == "goat" ? Mathf.Abs(Mathf.Sin(t * 11f)) * 5f : 0f;
            list.Add((at.X + at.Y + (who.State == SoulState.Carried ? 0.07f : 0.04f), () =>
            {
                Passengers.Draw(s, who.Id, at, who.Body.FaceLeft, t, lift, held ? Lit(Iso.Round(at)) : null);
                if (!held) return;
                IsoDraw.Marker(s, at, new Color(1f, 0.85f, 0.2f), Mathf.Sin(t * 5f), 60f);
                IsoDraw.Label(s, Iso.ToScreen(at) + new Vector2(0, -74), who.Name, new Color(1f, 0.9f, 0.5f), 11);
            }));
        }
        if (r.DoorOpen)
            foreach (string id in new[] { "log", "ledger" })
                if (r.Job(id) is { Finished: false } book)
                    list.Add((book.Cell.X + book.Cell.Y + 0.02f, () => Thing(s, book.Cell, "items/" + (id == "log" ? "tape" : id), id == "log" ? new Color(0.55f, 0.9f, 0.55f) : new Color(0.95f, 0.3f, 0.25f), t)));
        // put down on one cell, things stand a little beside each other
        foreach (var (l, n) in r.Loot.GroupBy(l => l.Cell).SelectMany(g => g.Select((l, n) => (l, n))).Where(p => p.l.Cell.Y > MercyPlan.Bulkhead || r.DoorOpen))
        {
            var spot = l.Cell + new Vector2(0.24f, -0.2f) * n;
            list.Add((spot.X + spot.Y + 0.02f, () => Thing(s, spot, l.Def.Sprite, l.Def.Color, t)));
        }

        for (int i = 0; i < r.Party.Count; i++)
        {
            var c = r.Party[i];
            bool cuts = r.AtDoor(i) && !r.DoorOpen;
            list.Add((c.Pos.X + c.Pos.Y + 0.05f, () => { CrewDraw.Draw(s, c, false, t); if (cuts) Sparks(s, Iso.ToScreen(c.Pos) + new Vector2(-6, -40), t + c.Pos.X); }));
        }
        list.Add((r.Cmdr.Pos.X + r.Cmdr.Pos.Y + 0.06f, () =>
        {
            CrewDraw.Draw(s, r.Cmdr, true, t);
            IsoDraw.Label(s, Iso.ToScreen(r.Cmdr.Pos) + new Vector2(0, -66), r.Cmdr.Surname, new Color(1f, 0.85f, 0.4f), 11);
            if (r.Working != null && r.Working != "door" && r.Near is { } job) Bar(s, Iso.ToScreen(r.Cmdr.Pos) + new Vector2(0, -84), job.Part);
        }));

        list.Sort((a, b) => a.depth.CompareTo(b.depth));
        foreach (var (_, draw) in list) draw();
        IsoDraw.Label(s, Iso.ToScreen(new Vector2(6, 16.6f)) + new Vector2(0, 14), "OUR HATCH", new Color(1f, 0.6f, 0.2f), 13);
    }

    /// <summary>The lift door: shut, with the cut creeping round it, then lying open.</summary>
    static void Door(MercyScene s, bool forward)
    {
        var r = s.Run;
        var at = Iso.ToScreen(MercyPlan.Door);
        var see = new Color(1, 1, 1, forward ? 0.3f : 1f);
        if (r.DoorOpen) { Art.Block(s, MercyPlan.Door, "mercy/wall_lift_open", 0f, see); return; }
        Art.Block(s, MercyPlan.Door, "mercy/wall_lift", 0f, see);
        // the door face is the left-hand face of the block, seen from the stern: the cut runs up one side, across and down the other
        Vector2[] frame = { at + new Vector2(-28, 0), at + new Vector2(-28, -44), at + new Vector2(-4, -32), at + new Vector2(-4, 12) };
        float done = r.Door / MercyRun.DoorWork * 3f;
        for (int i = 0; i < 3 && done > i; i++)
        {
            var to = frame[i].Lerp(frame[i + 1], Mathf.Min(1f, done - i));
            s.DrawLine(frame[i], to, new Color(Torch, 0.35f), 5f);
            s.DrawLine(frame[i], to, Torch, 2f);
            if (done - i < 1f && r.DoorRate > 0f) Sparks(s, to, s.Anim);
        }
        Bar(s, at + new Vector2(0, -92), r.Door / MercyRun.DoorWork);
        IsoDraw.Label(s, at + new Vector2(0, -98), r.DoorRate > 0f ? $"LIFT DOOR: {r.Cutting + (r.Working == "door" ? 1 : 0) + (r.HaskCuts ? 1 : 0)} CUTTING" : "LIFT DOOR", new Color(1f, 0.9f, 0.5f), 11);
    }

    /// <summary>Something that can be picked up, lying on the plates as it does on the ship.</summary>
    static void Thing(CanvasItem ci, Vector2 g, string sprite, Color glow, float t)
    {
        var tex = Art.Tex(sprite);
        var at = Iso.ToScreen(g);
        float front = tex.GetWidth() * 0.25f;
        IsoDraw.Glow(ci, Iso.Round(g), glow, 25f + 3f * Mathf.Sin(t * 4f));
        IsoDraw.DrawEllipse(ci, at + new Vector2(0, 1), tex.GetWidth() * 0.5f, front, new Color(0, 0, 0, 0.45f));
        ci.DrawTexture(tex, (at + new Vector2(-tex.GetWidth() / 2f, front - tex.GetHeight())).Round());
    }

    static void Bar(CanvasItem ci, Vector2 at, float part)
    {
        ci.DrawRect(new Rect2(at.X - 27, at.Y - 1, 54, 8), new Color(0.03f, 0.03f, 0.03f, 0.9f));
        ci.DrawRect(new Rect2(at.X - 25, at.Y + 1, 50 * Mathf.Clamp(part, 0f, 1f), 4), new Color(0.85f, 0.58f, 0.18f));
    }

    /// <summary>A few hot points thrown from the torch. Where each goes is a sum of the clock, so it never flickers between frames.</summary>
    static void Sparks(CanvasItem ci, Vector2 at, float t)
    {
        for (int i = 0; i < 7; i++)
        {
            float age = (t * 2.6f + i * 0.37f) % 1f, a = i * 2.4f + Mathf.Floor(t * 2.6f + i * 0.37f) * 1.7f;
            var p = at + new Vector2(Mathf.Cos(a) * 16f * age, Mathf.Sin(a) * 6f * age + 22f * age * age);
            ci.DrawRect(new Rect2(p.Round(), 2, 2), new Color(1f, 0.85f - 0.4f * age, 0.35f, 1f - age));
        }
        IsoDraw.DrawEllipse(ci, at, 5f, 4f, new Color(1f, 0.95f, 0.7f, 0.8f));
    }

    /// <summary>Light off something that is burning: a slow swell on the floor round it, never a flash.</summary>
    static void Fire(CanvasItem ci, Vector2I cell, float t) =>
        IsoDraw.Glow(ci, cell, new Color(1f, 0.5f, 0.15f), 46f + 5f * Mathf.Sin(t * 2.1f + cell.X));
}
