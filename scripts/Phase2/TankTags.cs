using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>The floating station tags: one short line each (a lamp and a name), laid out so that no two ever overlap and drawn over
/// everything else, so no machine can cut through one. A tag that had to move aside keeps a thin line to its station. Point at a station
/// and its tag opens up with the full name and state.</summary>
public static class TankTags
{
    static readonly Color Ok = new(0.4f, 1f, 0.5f), Bad = new(1f, 0.3f, 0.25f), Free = new(0.6f, 0.6f, 0.5f);
    const int Size = 10;
    const float Line = 15f;

    /// <summary>`Of` is the station, or null on the tag of a sealed bulkhead (`Door`).</summary>
    public readonly record struct Tag(Station Of, string Text, string Status, Color Lamp, Vector2 Anchor, Rect2 Plate, Bulkhead Door = null);

    static float Width(string text) => UI.CrtSkin.Mono.GetStringSize(text, HorizontalAlignment.Left, -1, Size).X;

    /// <summary>The point above a station its tag wants to sit on.</summary>
    static Vector2 AnchorOf(DeckGrid g, Station s)
    {
        Vector2 middle;
        if (s.Hero.Length > 0 && s.Id is not ("washroom" or "bunks")) middle = s.Hero[0];
        else { var (min, max) = g.PropBounds(s.Prop); middle = (Vector2)(min + max) / 2f; }
        return Iso.ToScreen(middle) - new Vector2(0, TankArt.PropHeight(s) + 6f);
    }

    /// <summary>What a station's lamp and state read right now. Normal states are carried by the lamp alone; only odd ones are spelled out on the tag.</summary>
    static (string status, Color lamp, bool odd) State(TankScene t, Station s)
    {
        float blink = 0.5f + 0.5f * Mathf.Sin(t.Anim * 4f);
        var alarm = Bad.Lerp(Bad.Darkened(0.5f), blink);
        int staffed = t.Sim.StaffCount(s.Id);
        int users = t.Crew.Count(c => c.IsHuman && !c.IsDead && !c.IsMoving && s.Deck == c.Deck && s.Access.Contains(c.Cell));
        if (t.Sim.Story.Locked.Contains(s.Id)) return ("SEALED BY STEWARD", alarm, true);
        if (s.StewardDock && t.Sim.Story.Stage == StewardStage.Offline) return (t.Sim.StewardsKnown ? "SWITCHED OFF" : "NO RECORD", Free, true);
        if (staffed > 0) return ($"MANNED x{staffed}", Ok, false);
        if (s.Id == "hullhatch") return ("FORBIDDEN", Bad, true);
        if (s.Living) return (users > 0 ? $"IN USE x{users}" : "FREE", users > 0 ? Ok : Free, false);
        if (s.Id == "cbrn") return (t.Sim.SuitDays > 0 ? $"FILTERS GOOD, {t.Sim.SuitDays} DAYS" : "FILTERS SPENT", t.Sim.SuitDays > 0 ? Free : alarm, t.Sim.SuitDays <= 0);
        if (s.Battle) return ("STANDING BY", t.Sim.Threat.Active ? alarm : Free, false);
        return ("UNMANNED", alarm, false);
    }

    /// <summary>Lay the tags of one deck out: each as close above its station as it can get without touching one already placed.</summary>
    public static List<Tag> Layout(TankScene t, int deck)
    {
        var g = t.Decks[deck];
        var made = new List<Tag>();
        foreach (var s in t.Stations.Where(s => s.Deck == deck).OrderByDescending(s => AnchorOf(g, s).Y))
        {
            var (status, lamp, odd) = State(t, s);
            string name = s.StewardDock && !t.Sim.StewardsKnown ? "SEALED " + s.Tag : s.Tag;
            string text = odd ? $"{name}: {status}" : name;
            var anchor = AnchorOf(g, s);
            var size = new Vector2(Mathf.Ceil(Width(text)) + 20f, Line);
            made.Add(new Tag(s, text, status, lamp, anchor, Fit(anchor, size, made.Select(m => m.Plate).ToList())));
        }
        // sealed doors last: they give way to anything somebody can work at
        foreach (var d in Bulkheads.All.Where(d => d.Deck == deck))
        {
            var anchor = Iso.ToScreen(d.Cell) - new Vector2(0, 58f);
            var size = new Vector2(Mathf.Ceil(Width(d.Tag)) + 20f, Line);
            made.Add(new Tag(null, d.Tag, "CLICK TO INSPECT", d.Lamp, anchor, Fit(anchor, size, made.Select(m => m.Plate).ToList()), d));
        }
        return made;
    }

    static Rect2 Fit(Vector2 anchor, Vector2 size, List<Rect2> taken)
    {
        var home = (anchor - new Vector2(size.X / 2f, size.Y)).Round();
        for (int up = 0; up < 12; up++)
            foreach (float side in new[] { 0f, -0.5f, 0.5f })
            {
                var plate = new Rect2(home + new Vector2(Mathf.Round(side * size.X), -up * (Line + 2f)), size);
                if (!taken.Any(r => r.Grow(2f).Intersects(plate))) return plate;
            }
        return new Rect2(home, size);
    }

    public static void Draw(TankScene t, List<Tag> tags)
    {
        var mouse = t.GetGlobalMousePosition();
        var under = TankLayout.StationAt(t.Stations, t.CurrentDeck, Iso.ToCell(mouse), t.Decks[t.CurrentDeck]);
        foreach (var tag in tags)
        {
            if (tag.Plate.End.Y < tag.Anchor.Y - 1f || Mathf.Abs(tag.Plate.GetCenter().X - tag.Anchor.X) > 2f)
                t.DrawLine(new Vector2(tag.Anchor.X, tag.Plate.End.Y), tag.Anchor + new Vector2(0, 8), new Color(tag.Lamp, 0.4f), 1f);
            Plate(t, tag.Plate, tag.Lamp);
            t.DrawString(UI.CrtSkin.Mono, tag.Plate.Position + new Vector2(14, 11), tag.Text, HorizontalAlignment.Left, -1, Size, new Color(0.9f, 0.9f, 0.8f));
        }
        var door = under == null ? Bulkheads.Under(t.CurrentDeck, mouse) : null;
        foreach (var tag in tags.Where(m => (under != null && m.Of == under) || (door != null && m.Door == door) || m.Plate.HasPoint(mouse)).Take(1))
        {
            string text = $"{(tag.Of == null ? tag.Door.Name : t.StationName(tag.Of))}: {tag.Status}";
            var plate = new Rect2(tag.Plate.Position - new Vector2(4, 3), new Vector2(Mathf.Ceil(Width(text)) + 26f, Line + 6f));
            Plate(t, plate, tag.Lamp, 0.97f);
            t.DrawString(UI.CrtSkin.Mono, plate.Position + new Vector2(18, 14), text, HorizontalAlignment.Left, -1, Size, new Color(1f, 0.93f, 0.7f));
        }
    }

    static void Plate(TankScene t, Rect2 r, Color lamp, float solid = 0.8f)
    {
        t.DrawRect(r, new Color(0.02f, 0.03f, 0.025f, solid));
        t.DrawRect(r, new Color(lamp, 0.5f), false, 1f);
        t.DrawCircle(new Vector2(r.Position.X + 7f, r.GetCenter().Y), 3f, lamp);
    }
}
