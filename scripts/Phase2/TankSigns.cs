using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>What a nameplate is bolted to. Left = a face that looks down-left (+y), Right = one that looks down-right (+x), Floor = painted on the deck.</summary>
public enum Mount { Left, Right, Floor }

/// <summary>The names of things, as somebody aboard would find them: small steel plates bolted to the machines and the walls, lying in the
/// same 2:1 planes as what they are fixed to and sorted with it, so a person can stand in front of one. Each has a lamp. Furniture anybody can
/// recognise has no plate at all. Point at a station, a door or a plate and one callout opens with the full name and state (`Callout`).</summary>
public static class TankSigns
{
    static readonly Color Ok = new(0.4f, 1f, 0.5f), Bad = new(1f, 0.3f, 0.25f), Free = new(0.6f, 0.6f, 0.5f);
    public const int Size = 8;
    const float High = 11f;

    /// <summary>One plate. `Cell` is the block or wall it is fixed to, `Up` the pixels from the floor to its lower edge, `Along` tiles sideways along the face.</summary>
    public sealed record Sign(int Deck, string Of, string Text, Vector2I Cell, Mount Face, float Up, float Along = 0f);

    /// <summary>Living spaces that need no plate: a bed is a bed. They still answer to the pointer.</summary>
    public static readonly string[] Plain = { "bunks", "dining", "entertainment" };

    public static readonly Sign[] All =
    {
        // Deck 1: on the cabinet beside each set, clear of whoever sits at it
        new(0, "radar", "RADAR", new(7, 2), Mount.Left, 34f), new(0, "terminal", "A.E.G.I.S.", new(12, 2), Mount.Left, 34f), new(0, "scope", "PERISCOPE", new(7, 7), Mount.Left, 34f),
        new(0, "radio", "RADIO", new(12, 6), Mount.Left, 34f), new(0, "wartable", "WAR TABLE", new(10, 9), Mount.Right, 5f),
        new(0, "cannon", "CANNON I", new(1, 10), Mount.Left, 34f), new(0, "cannon2", "CANNON II", new(16, 10), Mount.Left, 34f), new(0, "magazine", "MAGAZINE", new(14, 13), Mount.Left, 34f),
        new(0, "mortar", "MORTAR", new(5, 12), Mount.Left, 34f), new(0, "mgport", "PORT BOLTER", new(4, 6), Mount.Left, 34f), new(0, "mgstar", "STBD BOLTER", new(13, 15), Mount.Left, 34f),
        new(0, SimBay.Id, "DRILL PODS", new(8, 11), Mount.Left, 5f),
        // Deck 2: over the counter, and on the walls behind the medbay and the stalls
        new(1, "replicator", "GALLEY", new(13, 9), Mount.Left, 34f), new(1, "medbay", "MEDBAY", new(2, 14), Mount.Right, 46f, -0.25f), new(1, "washroom", "WASHROOM", new(0, 8), Mount.Right, 46f, -0.35f),
        // Deck 3
        new(2, "reactor", "CORE", new(7, 10), Mount.Left, 34f), new(2, "coolant", "COOLANT", new(13, 8), Mount.Left, 34f), new(2, "torpedo", "TORPEDOES", new(15, 12), Mount.Left, 8f, -0.5f),
        new(2, "mgbelly", "BELLY GUN", new(5, 15), Mount.Left, 34f), new(2, "mines", "MINE CHUTE", new(2, 11), Mount.Left, 34f), new(2, "cbrn", "SUITS", new(2, 9), Mount.Left, 34f),
        new(2, "bay1", "BAY A", new(11, 1), Mount.Left, 34f), new(2, "bay2", "BAY B", new(13, 4), Mount.Left, 34f), new(2, "hullhatch", "HULL HATCH", new(7, 0), Mount.Left, 46f),
    };

    /// <summary>The callout that opens under the pointer.</summary>
    public readonly record struct Callout(string Text, Color Lamp, Rect2 Plate);

    static float Width(string text, int size) => UI.CrtSkin.Mono.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
    static float Wide(Sign s) => Mathf.Ceil(Width(s.Text, Size)) + 14f;

    /// <summary>What a station's lamp and state read right now. `tape` is a word that takes turns with the name on the plate when something is wrong.</summary>
    public static (string status, Color lamp, string tape) State(TankScene t, Station s)
    {
        var alarm = Bad.Lerp(Bad.Darkened(0.5f), 0.5f + 0.5f * Mathf.Sin(t.Anim * 4f));
        int staffed = t.Sim.StaffCount(s.Id);
        int users = t.Crew.Count(c => c.IsHuman && !c.IsDead && !c.IsMoving && s.Deck == c.Deck && s.Access.Contains(c.Cell));
        if (t.Sim.Story.Locked.Contains(s.Id)) return ("SEALED BY STEWARD", alarm, "SEALED");
        if (s.StewardDock && t.Sim.Story.Stage == StewardStage.Offline) return (t.Sim.StewardsKnown ? "SWITCHED OFF" : "NO RECORD", Free, null);
        if (s.Id == SimBay.Id && staffed > 0) return ($"DRILL RUNNING x{staffed}", Ok, null);
        if (staffed > 0) return ($"MANNED x{staffed}", Ok, null);
        if (s.Id == "hullhatch") return ("FORBIDDEN", Bad, null);
        if (s.Living) return (users > 0 ? $"IN USE x{users}" : "FREE", users > 0 ? Ok : Free, null);
        if (s.Id == "cbrn") return (t.Sim.SuitDays > 0 ? $"FILTERS GOOD, {t.Sim.SuitDays} DAYS" : "FILTERS SPENT", t.Sim.SuitDays > 0 ? Free : alarm, t.Sim.SuitDays > 0 ? null : "SPENT");
        if (s.Battle) return ("STANDING BY", t.Sim.Threat.Active ? alarm : Free, null);
        if (s.Optional) return ("NOT IN USE", Free, null);
        return ("UNMANNED", alarm, null);
    }

    /// <summary>The plane a plate lies in: x along it, y down it, origin at the middle of its lower edge.</summary>
    static Transform2D Plane(Sign s)
    {
        var at = Iso.ToScreen(s.Cell);
        return s.Face switch
        {
            Mount.Left => new Transform2D(new Vector2(1f, 0.5f), Vector2.Down, at + new Vector2(-16f, 8f - s.Up) + new Vector2(32f, 16f) * s.Along),
            Mount.Right => new Transform2D(new Vector2(1f, -0.5f), Vector2.Down, at + new Vector2(16f, 8f - s.Up) + new Vector2(32f, -16f) * s.Along),
            _ => new Transform2D(new Vector2(1f, 0.5f), new Vector2(-1f, 0.5f), at + new Vector2(32f, 16f) * s.Along),
        };
    }

    /// <summary>The four corners of a plate on the screen.</summary>
    public static Vector2[] Corners(Sign s)
    {
        var p = Plane(s);
        float w = Wide(s) / 2f;
        return new[] { p * new Vector2(-w, -High), p * new Vector2(w, -High), p * new Vector2(w, 0f), p * new Vector2(-w, 0f) };
    }

    /// <summary>In front of the block it is fixed to and of the ones either side, behind whoever stands before that.</summary>
    static float Depth(Sign s) => s.Cell.X + s.Cell.Y + 1.03f;

    public static void Add(TankScene t, int deck, List<(float, System.Action)> list)
    {
        foreach (var s in All.Where(s => s.Deck == deck)) list.Add((Depth(s), () => Bolt(t, s)));
    }

    static void Bolt(TankScene t, Sign s)
    {
        var (_, lamp, tape) = State(t, t.StationById(s.Of));
        bool swap = tape != null && Mathf.PosMod(t.Anim, 2.4f) > 1.2f;
        Plate(t, Plane(s), Wide(s), swap ? tape : s.Text, lamp, s.Up is > 30f and < 40f, swap || s.Of == "hullhatch" ? Bad : new Color("cdbf9c"));
    }

    /// <summary>One plate in its plane: two brackets if it stands on a cabinet, ink edge, dull steel, stamped letters, a lamp.</summary>
    static void Plate(CanvasItem ci, Transform2D plane, float wide, string text, Color lamp, bool legs, Color ink)
    {
        float w = wide / 2f;
        ci.DrawSetTransformMatrix(plane);
        if (legs) foreach (float x in new[] { -w + 5f, w - 6f }) ci.DrawRect(new Rect2(x, 0f, 2f, 4f), UI.CrtSkin.Ink);
        ci.DrawRect(new Rect2(-w - 1f, -High - 1f, wide + 2f, High + 2f), UI.CrtSkin.Ink);
        ci.DrawRect(new Rect2(-w, -High, wide, High), new Color("24282a"));
        ci.DrawRect(new Rect2(-w, -High, wide, 1f), new Color("4b5152"));
        ci.DrawRect(new Rect2(-w + 2f, -High / 2f - 2f, 4f, 4f), UI.CrtSkin.Ink);
        ci.DrawRect(new Rect2(-w + 3f, -High / 2f - 1f, 2f, 2f), lamp);
        // the letters are drawn at twice the size and halved, so they stay sharp when the camera is close
        ci.DrawSetTransformMatrix(plane * new Transform2D(new Vector2(0.5f, 0f), new Vector2(0f, 0.5f), new Vector2(-w + 9f, -2.5f)));
        ci.DrawString(UI.CrtSkin.Mono, Vector2.Zero, text, HorizontalAlignment.Left, -1, Size * 2, ink);
        ci.DrawSetTransformMatrix(Transform2D.Identity);
    }

    // ---------- the one callout ----------
    /// <summary>What the pointer is on: a plate, a station or a sealed door. Null = nothing worth a word.</summary>
    public static Callout? Under(TankScene t, Vector2 world)
    {
        var plate = All.FirstOrDefault(s => s.Deck == t.CurrentDeck && Geometry2D.IsPointInPolygon(world, Corners(s)));
        var on = plate != null ? t.StationById(plate.Of) : TankLayout.StationAt(t.Stations, t.CurrentDeck, Iso.ToCell(world), t.Decks[t.CurrentDeck]);
        if (on != null)
        {
            var (status, lamp, _) = State(t, on);
            return Open(t, $"{t.StationName(on)}: {status}", lamp, world);
        }
        return Bulkheads.Under(t.CurrentDeck, world) is { } door ? Open(t, $"{door.Tag}: CLICK TO INSPECT", door.Lamp, world) : null;
    }

    /// <summary>Just above the pointer, inside the part of the deck the panels leave free.</summary>
    static Callout Open(TankScene t, string text, Color lamp, Vector2 world)
    {
        var size = new Vector2(Mathf.Ceil(Width(text, 10)) + 26f, 21f);
        var room = t.View.Open(t.GetViewportRect().Size);
        var at = world + new Vector2(-size.X / 2f, -size.Y - 14f);
        at.X = Mathf.Clamp(at.X, room.Position.X, Mathf.Max(room.Position.X, room.End.X - size.X));
        at.Y = Mathf.Clamp(at.Y, room.Position.Y, Mathf.Max(room.Position.Y, room.End.Y - size.Y));
        return new Callout(text, lamp, new Rect2(at.Round(), size));
    }

    public static void Draw(TankScene t, Callout c)
    {
        t.DrawRect(c.Plate, new Color(0.02f, 0.03f, 0.025f, 0.97f));
        t.DrawRect(c.Plate, new Color(c.Lamp, 0.6f), false, 1f);
        t.DrawCircle(new Vector2(c.Plate.Position.X + 9f, c.Plate.GetCenter().Y), 3f, c.Lamp);
        t.DrawString(UI.CrtSkin.Mono, c.Plate.Position + new Vector2(18, 14), c.Text, HorizontalAlignment.Left, -1, 10, new Color(1f, 0.93f, 0.7f));
    }
}
