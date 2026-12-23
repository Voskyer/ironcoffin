using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>How the crew lift is drawn: the dark of the shaft, the car at its height, whoever rides in it, the armoured cage of this deck in front of
/// them, and the folding gates painted in the planes of its two doorways. Each deck has a cage of its own (tools/make_crew_lift.py).</summary>
public static class CrewLiftArt
{
    static readonly Vector2I Front = new(9, 15);
    static readonly Vector2 Size = new(128, 160);
    /// <summary>The two doorways in pixels of the picture: far top, near top, near bottom, far bottom.</summary>
    static readonly Vector2[] Port = { new(23, 62), new(49, 75), new(49, 141), new(23, 124) }, Starboard = { new(107, 61), new(79, 75), new(79, 142), new(107, 124) };
    static readonly Color Dark = new("060607"), Bar = new("666c6a"), Shine = new("a9aca0"), Amber = new("f2c45a"), Green = new("8be08a");

    static Vector2 Corner => Iso.ToScreen(Front) - new Vector2(Size.X / 2f, Size.Y - 16f);

    /// <summary>Is this point of the screen on the cage?</summary>
    public static bool Over(int deck, Vector2 world)
    {
        if (Rooms.Is(deck)) return false;
        var p = world - Corner;
        return p.X is > 2f and < 126f && p.Y > 4f + Mathf.Abs(p.X - 64f) * 0.5f && p.Y < Size.Y - Mathf.Abs(p.X - 64f) * 0.5f;
    }

    public static void Add(TankScene t, int deck, List<CrewMember> people, List<(float, System.Action)> list)
    {
        if (Rooms.Is(deck)) return;
        // like any machine two cells wide: in front of what is behind it, behind whoever stands at the gate
        list.Add((Front.X + Front.Y - 0.5f, () => Draw(t, deck, people.Where(CrewLift.Caged).OrderBy(c => c.Pos.X + c.Pos.Y))));
    }

    static void Draw(TankScene t, int deck, IEnumerable<CrewMember> inside)
    {
        var car = t.Car;
        var at = Corner;
        foreach (var door in new[] { Port, Starboard }) t.DrawColoredPolygon(door.Select(p => p + at).ToArray(), Dark);
        Cables(t, at, car.At);

        float below = car.Below(deck);
        bool here = Mathf.Abs(below) < 0.75f;
        if (here)
        {
            float shake = car.Now == CrewLift.Stage.Moving && Settings.Rumble > 0f ? Mathf.Sign(Mathf.Sin(t.Anim * 47f)) * 0.5f : 0f;
            Floor(t, at, new Vector2(shake, Mathf.Round(CrewLift.Rise * below)), Light(below));
        }
        foreach (var c in inside)
        {
            bool rides = car.Has(c);
            if (rides && Mathf.Abs(below) > 0.42f) continue; // gone into the dark
            float side = Iso.ToScreen(c.Anim.At).X - at.X, sill = at.Y + Size.Y - 6f - Mathf.Abs(side - 64f) * 0.5f;
            int cut = rides ? Mathf.Max(0, Mathf.CeilToInt(Iso.ToScreen(c.Anim.At).Y - c.Anim.Lift - sill)) : 0;
            TankRenderer.DrawCrew(t, c, c == t.Selected, rides ? Light(below) : null, cut);
        }

        t.DrawTexture(Art.Tex($"props/crew_lift_{deck + 1}"), at);
        Lattice(t, at, Port, 1f);
        Lattice(t, at, Starboard, 1f - car.GapAt(deck));
        bool open = car.GapAt(deck) > 0.5f, busy = car.Now != CrewLift.Stage.Open;
        float glow = open ? 0.16f : busy ? 0.1f + 0.08f * Mathf.Sin(t.Anim * 6f) : 0.04f;
        foreach (var lamp in new[] { new Vector2(32, 56), new Vector2(96, 56) })
            for (int i = 3; i > 0; i--) IsoDraw.DrawEllipse(t, at + lamp, 5f * i, 5f * i, new Color(open ? Green : Amber, glow));
        Plate(t, at + new Vector2(11, 51), 0.5f, "DECK");
        Plate(t, at + new Vector2(39, 65), 0.5f, (deck + 1).ToString());
        Plate(t, at + new Vector2(69, 69), -0.5f, "CREW");
        Plate(t, at + new Vector2(101, 53), -0.5f, "LIFT");
    }

    /// <summary>The lamp in the roof of the car stays with the car: it gets darker as it leaves.</summary>
    static Color Light(float below) => Colors.White.Lerp(new Color(0.05f, 0.05f, 0.06f), Mathf.Clamp(Mathf.Abs(below) * 2.1f, 0f, 1f));

    /// <summary>The car, only where a doorway shows it.</summary>
    static void Floor(CanvasItem ci, Vector2 at, Vector2 shift, Color tint)
    {
        var tex = Art.Tex("props/crew_lift_car");
        var box = new[] { shift, shift + new Vector2(Size.X, 0), shift + Size, shift + new Vector2(0, Size.Y) };
        foreach (var door in new[] { Port, Starboard })
            foreach (var piece in Geometry2D.IntersectPolygons(door, box))
                if (piece.Length > 2) ci.DrawPolygon(piece.Select(p => p + at).ToArray(), new[] { tint }, piece.Select(p => (p - shift) / Size).ToArray(), tex);
    }

    /// <summary>Two wire ropes with a clamp every few feet: they run while the car does.</summary>
    static void Cables(CanvasItem ci, Vector2 at, float height)
    {
        foreach (var (x, top, bottom, way) in new[] { (32f, 69f, 128f, 1f), (40f, 73f, 133f, -1f), (88f, 73f, 134f, 1f), (97f, 68f, 128f, -1f) })
        {
            ci.DrawLine(at + new Vector2(x, top), at + new Vector2(x, bottom), new Color("24282a"), 2f);
            for (float y = Mathf.PosMod(way * height * CrewLift.Rise * 2f, 15f); y < bottom - top; y += 15f) ci.DrawRect(new Rect2(at + new Vector2(x - 1.5f, top + y), new Vector2(3f, 3f)), new Color("4b5152"));
        }
    }

    /// <summary>A folding gate: uprights that slide together against the far jamb, and the crossed straps between them.</summary>
    static void Lattice(CanvasItem ci, Vector2 at, Vector2[] door, float shut)
    {
        const int bars = 7;
        (Vector2 top, Vector2 foot) Upright(int i)
        {
            float u = i / (bars - 1f) * Mathf.Lerp(0.16f, 1f, shut);
            return (at + door[0].Lerp(door[1], u) + new Vector2(0, 2), at + door[3].Lerp(door[2], u) - new Vector2(0, 1));
        }
        for (int i = 1; i < bars && shut > 0.05f; i++)
        {
            var (a, b) = (Upright(i - 1), Upright(i));
            for (int k = 0; k < 4; k++)
            {
                Vector2 P((Vector2 top, Vector2 foot) u, float v) => u.top.Lerp(u.foot, v);
                float v0 = k / 4f, v1 = (k + 1) / 4f;
                ci.DrawLine(P(a, v0), P(b, v1), Bar.Darkened(0.35f), 1f);
                ci.DrawLine(P(a, v1), P(b, v0), Bar.Darkened(0.35f), 1f);
            }
        }
        for (int i = 0; i < bars; i++)
        {
            var (top, foot) = Upright(i);
            ci.DrawLine(top, foot, UI.CrtSkin.Ink, 3f);
            ci.DrawLine(top, foot, i == bars - 1 ? Shine : Bar, 1f);
        }
    }

    /// <summary>A small enamel plate riveted beside the lamp, lying in the face of the cage.</summary>
    static void Plate(CanvasItem ci, Vector2 at, float slope, string text)
    {
        const float letter = 5.6f;
        float wide = Mathf.Max(8f, text.Length * letter * 0.54f + 4f);
        var plane = new Transform2D(new Vector2(1f, slope), Vector2.Down, at);
        ci.DrawSetTransformMatrix(plane);
        ci.DrawRect(new Rect2(0, 0, wide, 9f), UI.CrtSkin.Ink);
        ci.DrawRect(new Rect2(1, 1, wide - 2f, 7f), new Color("24282a"));
        float x = (wide - text.Length * letter * 0.54f) / 2f;
        foreach (char ch in text)
        {
            ci.DrawSetTransformMatrix(plane * new Transform2D(new Vector2(0.25f, 0f), new Vector2(0f, 0.25f), new Vector2(x, 6.6f)));
            ci.DrawChar(UI.CrtSkin.Mono, Vector2.Zero, ch.ToString(), Mathf.RoundToInt(letter * 4f), new Color("cdbf9c"));
            x += letter * 0.54f;
        }
        ci.DrawSetTransformMatrix(Transform2D.Identity);
    }
}
