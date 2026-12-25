using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>What a nameplate is riveted to. Left = a face that looks down-left (+y), Right = one that looks down-right (+x).</summary>
public enum Mount { Left, Right }

/// <summary>The names of things, as somebody aboard would find them: small steel plates bolted to the machines and the walls, lying in the
/// same 2:1 planes as what they are fixed to and sorted with it, so a person can stand in front of one. A plate is always flush: it lies wholly
/// inside the flat face of its own unit, never past an edge, over a gap or behind what stands in front (PlateTests fails the build). Each has a lamp. Furniture anybody can
/// recognise has no plate at all. Point at a station, a door or a plate and one callout opens with the full name and state (`Callout`).</summary>
public static class TankSigns
{
    static readonly Color Ok = new(0.4f, 1f, 0.5f), Bad = new(1f, 0.3f, 0.25f), Free = new(0.6f, 0.6f, 0.5f);
    /// <summary>The largest lettering on a plate. A long name is stamped smaller, or on two lines, so that the plate stays on its face.</summary>
    public const int Size = 8;
    const float Gutter = 9f, Tail = 2f, Line = 7f, FaceWide = 32f, Edge = 1.5f;

    /// <summary>One plate. `Cell` is the block or wall it is fixed to (the front one when it runs over `Span` blocks standing flush side by side),
    /// `Up` the pixels from the floor to its lower edge. A new line in `Text` is a second line on the plate.</summary>
    public sealed record Sign(int Deck, string Of, string Text, Vector2I Cell, Mount Face, float Up, int Span = 1)
    {
        public string[] Lines => Text.Split('\n');
        /// <summary>The blocks it is riveted to: a left face runs along x, a right face along y.</summary>
        public IEnumerable<Vector2I> Blocks => Enumerable.Range(0, Span).Select(i => Cell - (Face == Mount.Left ? new Vector2I(i, 0) : new Vector2I(0, i)));
    }

    /// <summary>Living spaces that need no plate: a bed is a bed. They still answer to the pointer.</summary>
    public static readonly string[] Plain = { "bunks", "dining", "entertainment" };

    public static readonly Sign[] All =
    {
        // Deck 1: each on the plainest face of its own set, above the kerb where one runs in front
        new(0, "radar", "RADAR", new(7, 2), Mount.Left, 18f), new(0, "terminal", "A.E.G.I.S.", new(10, 2), Mount.Left, 18f), new(0, "scope", "PERI-\nSCOPE", new(6, 7), Mount.Left, 12f),
        new(0, "radio", "RADIO", new(10, 5), Mount.Left, 18f), new(0, "wartable", "WAR TABLE", new(10, 9), Mount.Right, 4f, 2),
        new(0, "cannon", "CANNON I", new(2, 9), Mount.Left, 62f, 2), new(0, "cannon2", "CANNON II", new(16, 9), Mount.Right, 62f, 2), new(0, "magazine", "MAGA-\nZINE", new(14, 13), Mount.Left, 13f),
        new(0, "mortar", "MORTAR", new(3, 12), Mount.Left, 2f), new(0, "mgport", "PORT\nBOLTER", new(4, 6), Mount.Left, 12f), new(0, "mgstar", "STBD\nBOLTER", new(13, 15), Mount.Left, 13f),
        new(0, SimBay.Id, "DRILL PODS", new(8, 11), Mount.Left, 4f, 2),
        // Deck 2: the counter front, the door of the medicine cupboard, the tiles over the basin
        new(1, "replicator", "GALLEY", new(12, 9), Mount.Left, 14f), new(1, "medbay", "MEDBAY", new(4, 13), Mount.Left, 18f), new(1, Lab.Bench, "SCIENCE", new(6, 5), Mount.Left, 10f), new(1, Vetting.Rig, "BRAIN\nSCAN", new(3, 8), Mount.Right, 3f), new(1, "washroom", "WASH\nROOM", new(0, 8), Mount.Right, 44f),
        // Deck 3
        new(2, "reactor", "CORE", new(7, 10), Mount.Left, 17f), new(2, "coolant", "COOLANT", new(13, 8), Mount.Left, 18f), new(2, "torpedo", "TORPEDOES", new(15, 12), Mount.Right, 40f, 2),
        new(2, "mgbelly", "BELLY\nGUN", new(3, 15), Mount.Left, 13f), new(2, "mines", "MINE\nCHUTE", new(2, 11), Mount.Left, 11f), new(2, "cbrn", "SUITS", new(2, 9), Mount.Left, 18f),
        new(Rooms.IndexOf(CargoLift.Door), CargoLift.Id, "CARGO LIFT", new(5, 4), Mount.Left, 4f, 2), new(2, "bay1", "BAY A", new(11, 1), Mount.Left, 18f), new(2, "bay2", "BAY B", new(13, 4), Mount.Left, 18f), new(2, "hullhatch", "HULL\nHATCH", new(7, 0), Mount.Left, 42f),
    };

    /// <summary>The callout that opens under the pointer.</summary>
    public readonly record struct Callout(string Text, Color Lamp, Rect2 Plate);

    static float Width(string text, int size) => UI.CrtSkin.Mono.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
    /// <summary>Stamped width of a line at size 1: a full stop takes under half the room of a letter.</summary>
    static float Stamp(string line) => line.Sum(ch => ch == '.' ? 0.24f : 0.54f);
    static float High(string[] lines) => 4f + Line * lines.Length;
    static float Letters(string[] lines, int span) => Mathf.Min(Size, (FaceWide * span - 2f * Edge - Gutter - Tail) / lines.Max(Stamp));
    static float Wide(Sign s) => Mathf.Ceil(Letters(s.Lines, s.Span) * s.Lines.Max(Stamp)) + Gutter + Tail - 1f;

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
        if (s.Id == CargoLift.Id && !(t.Sim.Lift.Working && t.Sim.Staffed(s.Id))) return (t.Sim.Lift.Status, t.Sim.Lift.Fixed ? Ok : Bad, null);
        if (s.Optional) return ("NOT IN USE", Free, null);
        return ("UNMANNED", alarm, null);
    }

    /// <summary>The plane a plate lies in: x along it, y down it, origin at the middle of its lower edge.</summary>
    static Transform2D Plane(Sign s)
    {
        var at = Iso.ToScreen(s.Cell) - new Vector2(0f, s.Up - 8f);
        float half = 16f * s.Span;
        return s.Face == Mount.Left
            ? new Transform2D(new Vector2(1f, 0.5f), Vector2.Down, at + new Vector2(-half, 8f - half / 2f))
            : new Transform2D(new Vector2(1f, -0.5f), Vector2.Down, at + new Vector2(half, 8f - half / 2f));
    }

    /// <summary>The four corners of a plate on the screen.</summary>
    public static Vector2[] Corners(Sign s)
    {
        var p = Plane(s);
        float w = Wide(s) / 2f, high = High(s.Lines);
        return new[] { p * new Vector2(-w, -high), p * new Vector2(w, -high), p * new Vector2(w, 0f), p * new Vector2(-w, 0f) };
    }

    /// <summary>Just in front of the block it is fixed to: whatever stands before that block hides the plate too.</summary>
    static float Depth(Sign s) => s.Cell.X + s.Cell.Y + 0.04f;

    public static void Add(TankScene t, int deck, List<(float, System.Action)> list)
    {
        foreach (var s in All.Where(s => s.Deck == deck)) list.Add((Depth(s), () => Bolt(t, s)));
    }

    static void Bolt(TankScene t, Sign s)
    {
        var (_, lamp, tape) = State(t, t.StationById(s.Of));
        bool swap = tape != null && Mathf.PosMod(t.Anim, 2.4f) > 1.2f;
        Plate(t, Plane(s), Wide(s), High(s.Lines), swap ? new[] { tape } : s.Of == "terminal" && t.Sim.Dark ? new[] { Shutdown.Line("station") } : s.Lines, s.Span, lamp, swap || s.Of == "hullhatch" ? Bad : new Color("cdbf9c"));
    }

    /// <summary>One plate in its plane: ink edge, dull steel, a rivet at each end, stamped letters, a lamp.</summary>
    static void Plate(CanvasItem ci, Transform2D plane, float wide, float high, string[] lines, int span, Color lamp, Color ink)
    {
        float w = wide / 2f, size = Letters(lines, span);
        ci.DrawSetTransformMatrix(plane);
        ci.DrawRect(new Rect2(-w, -high, wide, high), UI.CrtSkin.Ink);
        ci.DrawRect(new Rect2(-w + 1f, -high + 1f, wide - 2f, high - 2f), new Color("24282a"));
        ci.DrawRect(new Rect2(-w + 1f, -high + 1f, wide - 2f, 1f), new Color("4b5152"));
        ci.DrawRect(new Rect2(-w + 2f, -high / 2f - 2f, 4f, 4f), UI.CrtSkin.Ink);
        ci.DrawRect(new Rect2(-w + 3f, -high / 2f - 1f, 2f, 2f), lamp);
        for (int i = 0; i < lines.Length; i++)
        {
            // letter by letter, drawn at four times the size and shrunk, so they stay sharp when the camera is close
            float x = -w + Gutter - 1f, y = -high / 2f + Line * (i - (lines.Length - 1) / 2f) + size * 0.34f;
            foreach (char ch in lines[i])
            {
                float shift = ch == '.' ? 0.15f * size : 0f;
                ci.DrawSetTransformMatrix(plane * new Transform2D(new Vector2(0.25f, 0f), new Vector2(0f, 0.25f), new Vector2(x - shift, y)));
                ci.DrawChar(UI.CrtSkin.Mono, Vector2.Zero, ch.ToString(), Mathf.RoundToInt(size * 4f), ink);
                x += size * Stamp(ch.ToString());
            }
        }
        ci.DrawSetTransformMatrix(Transform2D.Identity);
    }

    // ---------- the one callout ----------
    /// <summary>What the pointer is on: a plate, a station or a sealed door. Null = nothing worth a word.</summary>
    public static Callout? Under(TankScene t, Vector2 world)
    {
        if (CrewLiftArt.Over(t.CurrentDeck, world)) return Open(t, "CREW LIFT: " + t.Car.Status, t.Car.Idle ? Ok : new Color("d9952e"), world);
        var plate = All.FirstOrDefault(s => s.Deck == t.CurrentDeck && Geometry2D.IsPointInPolygon(world, Corners(s)));
        var on = plate != null ? t.StationById(plate.Of) : TankLayout.StationAt(t.Stations, t.CurrentDeck, Iso.ToCell(world), t.Decks[t.CurrentDeck]);
        if (on != null)
        {
            var (status, lamp, _) = State(t, on);
            return Open(t, $"{t.StationName(on)}: {status}", lamp, world);
        }
        if (Rooms.Under(t.Sim, t.CurrentDeck, world) is { } thing) return Open(t, $"{Sv.S(thing, "title")}: {(Rooms.Spent(t.Sim, t.CurrentDeck, thing) ? "SEEN TO" : "CLICK TO LOOK")}", Rooms.Spent(t.Sim, t.CurrentDeck, thing) ? new Color("666c6a") : new Color("f2c45a"), world);
        if (t.OnWayOut(world)) return Open(t, $"BACK TO DECK {Rooms.Main(t.CurrentDeck) + 1}", new Color("d9952e"), world);
        if (Bulkheads.Under(t.CurrentDeck, world) is not { } door) return null;
        return Rooms.Open(t.Sim, door.Id) ? Open(t, $"{Rooms.Label(door.Id)}: OPEN, CLICK TO GO IN", new Color("3fa356"), world) : Open(t, $"{door.Tag}: {DoorQuests.Status(t.Sim, door.Id)}", door.Lamp, world);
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

    /// <summary>A line on its own plate, centred on a spot of the deck.</summary>
    public static Callout Caption(string text, Vector2 at)
    {
        var size = new Vector2(Mathf.Ceil(Width(text, 10)) + 26f, 21f);
        return new Callout(text, new Color("d9952e"), new Rect2((at - size / 2f).Round(), size));
    }

    public static void Draw(TankScene t, Callout c)
    {
        t.DrawRect(c.Plate, new Color(0.02f, 0.03f, 0.025f, 0.97f));
        t.DrawRect(c.Plate, new Color(c.Lamp, 0.6f), false, 1f);
        t.DrawCircle(new Vector2(c.Plate.Position.X + 9f, c.Plate.GetCenter().Y), 3f, c.Lamp);
        t.DrawString(UI.CrtSkin.Mono, c.Plate.Position + new Vector2(18, 14), c.Text, HorizontalAlignment.Left, -1, 10, new Color(1f, 0.93f, 0.7f));
    }
}
