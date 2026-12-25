using System.Collections.Generic;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Away;

/// <summary>Somebody or something as it is seen in a room off the hull: where it stands on the grid, which way it looks, what it is doing.
/// For the picture only: the rules never read it.</summary>
public sealed class Actor
{
    public string Key = "", Look = "", Name = "";
    public bool Foe, Machine, Down, Gone, Selected;
    public Vector2 Pos;
    public Facing Face = Facing.NE;
    public string Clip = "idle";
    /// <summary>How far into the clip, in frames.</summary>
    public float Frame;
    public bool Once;
    /// <summary>What to turn to once they have stopped walking.</summary>
    public Vector2? Toward;
    public readonly Queue<Vector2I> Path = new();
    public float Speed = 3.2f;
    /// <summary>Words over the head for a moment: MISS, -4, SEARCHING.</summary>
    public string Said = ""; public float SaidFor; public Color SaidIn = Colors.White;
    public bool Moving => Path.Count > 0;
    /// <summary>Still walking, or in the middle of a blow or a shot.</summary>
    public bool Busy => Moving || Once;

    public void Walk(IEnumerable<Vector2I> path)
    {
        Path.Clear();
        foreach (var c in path) Path.Enqueue(c);
    }

    public void Put(Vector2 at) { Path.Clear(); Pos = at; }

    public void Play(string clip, Vector2 toward)
    {
        Clip = clip; Frame = 0f; Once = true;
        Turn(toward - Pos);
    }

    public void Turn(Vector2 dir) => Face = Facings.FromGrid(dir, Face);

    public void Say(string text, Color colour, float secs = 1.3f) { Said = text; SaidIn = colour; SaidFor = secs; }

    public void Tick(float dt)
    {
        SaidFor = Mathf.Max(0f, SaidFor - dt);
        if (Moving)
        {
            float left = Speed * dt;
            while (left > 0f && Path.Count > 0)
            {
                Vector2 to = Path.Peek();
                float d = Pos.DistanceTo(to);
                if (d > 0.001f) Turn(to - Pos);
                if (d <= left) { Pos = to; left -= d; Path.Dequeue(); Frame += d / 1.6f * 8f; }
                else { Pos = Pos.MoveToward(to, left); Frame += left / 1.6f * 8f; left = 0f; }
            }
            if (!Once) Clip = "walk";
            if (!Moving && Toward is { } look) { Turn(look - Pos); Toward = null; }
            return;
        }
        if (Once)
        {
            Frame += dt * 10f;
            if (Frame >= 8f) { Once = false; Clip = "idle"; Frame = 0f; }
            return;
        }
        if (Clip == "walk") { Clip = "idle"; Frame = 0f; }
        Frame += dt * (Clip == "work" ? 7f : 4f);
    }
}

/// <summary>Draws the suited people, the raiders and the machines from assets/art/away/: one row of 96x96 frames a clip, south-east and north-east painted,
/// the other two mirrored. A clip nobody painted falls back to standing still; a look with no sheets to the approved single sprite.</summary>
public static class AwayArt
{
    public const int Size = 96;
    static readonly Vector2 Foot = new(47, 80);

    static string Sheet(string look, string clip, bool back)
    {
        string dir = back ? "ne" : "se";
        foreach (string c in new[] { clip, "idle" })
        {
            if (Art.Exists($"away/{look}/{c}_{dir}")) return $"away/{look}/{c}_{dir}";
            if (Art.Exists($"away/{look}/{c}_se")) return $"away/{look}/{c}_se";
        }
        return "";
    }

    public static bool Has(string look) => Sheet(look, "idle", false) != "";

    public static void Draw(CanvasItem ci, Actor a, float time, Color tint)
    {
        var at = Iso.ToScreen(a.Pos);
        if (!a.Down) IsoDraw.DrawEllipse(ci, at + new Vector2(0, 1), 15f, 7f, new Color(0, 0, 0, 0.4f));
        if (a.Selected) IsoDraw.DrawEllipseRing(ci, at, 19f, 9f, new Color(1f, 0.85f, 0.3f, 0.75f + 0.25f * Mathf.Sin(time * 5f)), 2f);
        string clip = a.Down ? "work" : a.Clip;
        string sheet = Sheet(a.Look, clip, a.Face.IsBack());
        if (sheet == "") { Single(ci, a, at, time, tint); return; }
        var tex = Art.Tex(sheet);
        int frames = Mathf.Max(1, tex.GetWidth() / Size);
        int f = a.Down ? frames - 1 : a.Once ? Mathf.Min(frames - 1, (int)a.Frame) : (int)a.Frame % frames;
        float bob = a.Machine && !a.Down ? Mathf.Round(Mathf.Sin(time * 3f + a.Pos.X) * 1.2f) : 0f;
        bool flip = a.Face.IsLeft();
        var src = new Rect2(f * Size, 0, Size, Size);
        var dst = new Rect2(at - new Vector2(flip ? Size - Foot.X : Foot.X, Foot.Y - bob - (a.Down ? 6f : 0f)), flip ? -Size : Size, Size);
        ci.DrawTextureRectRegion(tex, dst, src, a.Down ? tint * new Color(0.5f, 0.48f, 0.5f) : tint);
    }

    /// <summary>One of the two heavy units, or anybody else with only one picture: the approved sprite, turned the right way.</summary>
    static void Single(CanvasItem ci, Actor a, Vector2 at, float time, Color tint)
    {
        string sprite = Art.Exists("people/" + a.Look) ? "people/" + a.Look : "people/steward1";
        var tex = Art.Tex(sprite);
        bool flip = a.Face.IsLeft();
        float w = tex.GetWidth(), bob = a.Moving ? Mathf.Abs(Mathf.Sin(time * 6f)) * 2f : 0f;
        ci.DrawTextureRect(tex, new Rect2(at + new Vector2(-w / 2f, -58f - bob), flip ? -w : w, tex.GetHeight()), false, a.Down ? tint * new Color(0.45f, 0.45f, 0.45f) : tint);
    }

    /// <summary>The name over a head, and what was last said there.</summary>
    public static void Tag(CanvasItem ci, Actor a, Color colour, bool named = true)
    {
        var at = Iso.ToScreen(a.Pos);
        if (named && !a.Down) IsoDraw.Label(ci, at + new Vector2(0, a.Machine ? -44f : -72f), a.Name, colour, 10);
        if (a.SaidFor > 0f) IsoDraw.Label(ci, at + new Vector2(0, (a.Machine ? -58f : -86f) - (1.3f - Mathf.Min(1.3f, a.SaidFor)) * 10f), a.Said, new Color(a.SaidIn, Mathf.Min(1f, a.SaidFor * 2f)), 13);
    }
}
