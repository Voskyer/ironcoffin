using System.Collections.Generic;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>A framed portrait that reacts. Crew: the painted face for their mood, lit and framed to match, with a tremble when stressed and a
/// torn picture when FRACTURED; a mood nobody has painted keeps the approved portrait under the same lighting. Stewards: the lens lit as on
/// the deck, CANTOR's with a scanning slit, WARDEN's with an iris that opens as it stops listening.</summary>
public partial class MoodPortrait : Control
{
    readonly TankSim _sim;
    readonly CrewMember _who;
    static readonly Dictionary<string, Rect2> Lenses = new();
    float _t, _look;
    CrewMood _mood = CrewMood.Steady;
    UnitState _state;

    /// <summary>The picture now on show (for the tests).</summary>
    public string Face { get; private set; }
    /// <summary>Follow this mood instead of reading it (the review sheet in ScreenshotTool).</summary>
    public CrewMood? Pose;

    public MoodPortrait(TankSim sim, CrewMember who, int size)
    {
        (_sim, _who) = (sim, who);
        CustomMinimumSize = new Vector2(size, size);
        MouseFilter = MouseFilterEnum.Ignore;
        SizeFlagsVertical = SizeFlags.ShrinkBegin;
        ClipContents = true;
        TextureFilter = TextureFilterEnum.Linear;
        _t = Art.Hash(new Vector2I(who.Id[0], who.Id.Length)) % 100 / 10f; // no two of them twitch together
        Read();
    }

    MoodPortrait() { }

    /// <summary>The colour of a mood: frame, lighting and the word on the card.</summary>
    public static Color Tone(CrewMood m) => m switch
    {
        CrewMood.Content => CrtSkin.Crt3, CrewMood.Stressed => CrtSkin.Amber3, CrewMood.Upset => new Color("7f9fb8"),
        CrewMood.Angry => CrtSkin.BloodLit, CrewMood.Fractured => new Color("d6cfe0"), _ => CrtSkin.Steel5,
    };

    public static Color Tone(UnitState s) => s switch
    {
        UnitState.Off or UnitState.Flat => CrtSkin.Steel4, UnitState.Docile => CrtSkin.Crt3, UnitState.Interfering or UnitState.Lockdown => CrtSkin.BloodLit, _ => CrtSkin.Amber2,
    };

    public static Color ToneOf(TankSim s, CrewMember c) => c.IsDead ? CrtSkin.Steel4 : c.IsSteward ? Tone(MoodSense.StateOf(s, c)) : Tone(MoodSense.Of(s, c).Mood);

    void Read()
    {
        if (_who.IsSteward) { _state = MoodSense.StateOf(_sim, _who); Face = Art.PortraitOf(_who); return; }
        _mood = Pose ?? MoodSense.Of(_sim, _who).Mood;
        Face = MoodArt.FaceOf(_who, _mood);
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree()) return;
        _t += (float)delta;
        _look -= (float)delta;
        if (_look <= 0f) { _look = 0.2f; Read(); }
        QueueRedraw();
    }

    public override void _Draw()
    {
        float k = Size.X / 128f;
        var box = new Rect2(Vector2.Zero, Size);
        var tone = _who.IsDead ? CrtSkin.Steel3 : _who.IsSteward ? Tone(_state) : Tone(_mood);
        DrawRect(box, _who.Color.Darkened(0.8f));
        if (_who.IsDead) DrawTextureRect(Art.Tex(Face), box, false, new Color(0.34f, 0.36f, 0.38f));
        else if (_who.IsSteward) Unit(box, k, tone);
        else Person(box, k, tone);
        DrawRect(box, CrtSkin.Ink, false, 1f);
        if (_who.IsDead || !_who.IsSteward && _mood == CrewMood.Steady) return;
        float line = Size.X >= 200f ? 3f : 1.5f;
        DrawRect(box.Grow(-line / 2f), new Color(tone, _mood is CrewMood.Angry or CrewMood.Fractured ? 0.6f + 0.4f * Mathf.Sin(_t * 5f) : 0.7f), false, line);
    }

    void Person(Rect2 box, float k, Color tone)
    {
        var face = Art.Tex(Face);
        // light from below and behind, the colour of the mood
        if (_mood != CrewMood.Steady) Glow(box, tone, _mood == CrewMood.Angry ? 0.42f + 0.08f * Mathf.Sin(_t * 6f) : 0.26f);
        var at = box;
        if (_mood == CrewMood.Stressed) at.Position += new Vector2(Mathf.Sin(_t * 23f) * 0.6f * k, 0f);
        if (_mood == CrewMood.Angry && Mathf.PosMod(_t, 2.6f) < 0.25f) at.Position += new Vector2(Mathf.Sin(_t * 60f) * 1.2f * k, 0f);
        var light = _mood switch
        {
            CrewMood.Content => new Color(1.06f, 1.04f, 0.98f), CrewMood.Upset => new Color(0.80f, 0.86f, 0.96f), CrewMood.Angry => new Color(1.08f, 0.88f, 0.84f),
            CrewMood.Fractured => new Color(0.86f, 0.88f, 0.92f), _ => Colors.White,
        };
        at.Position += Nod(k);
        if (_mood != CrewMood.Fractured) { DrawTextureRect(face, at, false, light); Talk(face, at.Position, k, light); return; }
        // the picture itself will not hold still: a quiet drift, then a tear every few seconds
        bool torn = Mathf.PosMod(_t, 3.1f) < 0.45f;
        const int bands = 16;
        for (int i = 0; i < bands; i++)
        {
            float slip = torn ? (Art.Hash(new Vector2I(i, (int)(_t * 14f))) % 13 - 6) * 1.1f * k * (i % 3 == 0 ? 1f : 0.3f) : Mathf.Sin(_t * 1.3f + i * 0.9f) * 0.5f * k;
            var from = new Rect2(0f, i * 8f, 128f, 8f);
            var to = new Rect2(slip, i * box.Size.Y / bands, box.Size.X, box.Size.Y / bands);
            if (torn) DrawTextureRectRegion(face, new Rect2(to.Position + new Vector2(2.5f * k, 0f), to.Size), from, new Color(0.9f, 0.15f, 0.15f, 0.45f));
            DrawTextureRectRegion(face, to, from, light);
        }
        if (!torn) Talk(face, Vector2.Zero, k, light);
        if (Size.X < 40f) return;
        // a crack in the glass
        var crack = new Vector2[] { new(96, 0), new(88, 22), new(101, 41), new(90, 66), new(112, 92), new(104, 128) };
        for (int i = 1; i < crack.Length; i++) DrawLine(crack[i - 1] * k, crack[i] * k, new Color(tone, 0.55f), Mathf.Max(1f, k));
        DrawLine(crack[2] * k, new Vector2(128, 30) * k, new Color(tone, 0.4f), Mathf.Max(1f, 0.7f * k));
        DrawLine(crack[3] * k, new Vector2(66, 84) * k, new Color(tone, 0.4f), Mathf.Max(1f, 0.7f * k));
    }

    void Glow(Rect2 box, Color tone, float strength)
    {
        const int steps = 8;
        for (int i = 0; i < steps; i++)
        {
            float h = box.Size.Y / steps;
            DrawRect(new Rect2(0f, i * h, box.Size.X, h + 0.5f), new Color(tone, strength * (i + 1f) / steps));
        }
    }

    /// <summary>Where the lens is on a unit's portrait, in the pixels of the 128px painting.</summary>
    static Rect2 LensOf(CrewMember c)
    {
        if (Lenses.TryGetValue(c.Id, out var r)) return r;
        var img = Art.Tex(Art.PortraitOf(c) + "_eye").GetImage();
        if (img.IsCompressed()) img.Decompress();
        Vector2 low = new(128, 128), high = Vector2.Zero;
        for (int y = 0; y < 128; y++)
        for (int x = 0; x < 128; x++)
            if (img.GetPixel(x, y).A > 0.75f) { low = low.Min(new Vector2(x, y)); high = high.Max(new Vector2(x + 1, y + 1)); }
        return Lenses[c.Id] = high == Vector2.Zero ? new Rect2(56, 40, 16, 16) : new Rect2(low, high - low);
    }

    void Unit(Rect2 box, float k, Color tone)
    {
        bool off = _state is UnitState.Off or UnitState.Flat, hostile = _state is UnitState.Interfering or UnitState.Lockdown;
        if (!off) Glow(box, tone, hostile ? 0.30f + 0.06f * Mathf.Sin(_t * 3f) : 0.12f);
        DrawTextureRect(Art.Tex(Face), box, false, off ? new Color(0.62f, 0.68f, 0.78f) : Colors.White);
        if (!Art.Exists(Face + "_eye")) return;
        var lens = LensOf(_who);
        Vector2 mid = lens.GetCenter() * k;
        float r = lens.Size.X * 0.5f * k;
        if (!off && Saying is { } s) Pulse(box, mid, r, s);
        else if (!off) DrawTextureRect(Art.Tex(Face + "_eye"), box, false, _who.Anim.Eye); // the same light as on the deck
        if (_who.Id == TankSim.WardenId) Iris(mid, r, off); else Slit(mid, r, off, hostile);
    }

    /// <summary>CANTOR: a bar that sweeps the lens at a fixed rate, like a reader. Quicker while it records; once it is correcting people it stops, on you.</summary>
    void Slit(Vector2 mid, float r, bool off, bool hostile)
    {
        float half = r * 0.92f, thick = Mathf.Max(1f, r * 0.2f);
        if (off) { DrawLine(mid + new Vector2(-half, 0f), mid + new Vector2(half, 0f), CrtSkin.Ink, thick); return; }
        float rate = _state switch { UnitState.Logging => 1.5f, UnitState.Low => 0.25f, _ => 0.7f };
        float at = hostile || Saying is { On: true } ? 0f : Mathf.PingPong(_t * rate, 1f) * 2f - 1f;
        at = Mathf.Round(at * 6f) / 6f; // steps, not glides
        float reach = Mathf.Sqrt(Mathf.Max(0.05f, 1f - at * at)) * half;
        DrawLine(mid + new Vector2(at * half, -reach), mid + new Vector2(at * half, reach), CrtSkin.Ink, thick * (hostile ? 1.6f : Saying is { Mouth: >= 2 } ? 1.5f : 1f)); // it stops reading to speak
        if (_state == UnitState.Logging) DrawLine(mid + new Vector2(-half, r * 0.45f), mid + new Vector2(half, r * 0.45f), new Color(CrtSkin.Ink, 0.7f), Mathf.Max(1f, thick * 0.5f));
        if (_state == UnitState.Lockdown) DrawLine(mid + new Vector2(-half, 0f), mid + new Vector2(half, 0f), CrtSkin.Ink, thick * 1.6f); // a cross-hair
    }

    /// <summary>WARDEN: a pupil. It breathes while it is being nice, follows somebody once it worries, and ends up wide open.</summary>
    void Iris(Vector2 mid, float r, bool off)
    {
        if (off) { DrawCircle(mid, r * 0.9f, new Color(CrtSkin.Ink, 0.8f)); DrawLine(mid - new Vector2(r * 0.8f, 0f), mid + new Vector2(r * 0.8f, 0f), CrtSkin.Steel3, Mathf.Max(1f, r * 0.12f)); return; }
        float open = _state switch { UnitState.Logging => 0.42f, UnitState.Interfering => 0.62f, UnitState.Lockdown => 0.78f, UnitState.Low => 0.24f, _ => 0.32f + 0.06f * Mathf.Sin(_t * 1.1f) };
        if (Saying is { } s) open = Mathf.Min(0.85f, open + 0.22f * s.Loud);
        var look = _state is UnitState.Logging or UnitState.Interfering ? new Vector2(Mathf.Sin(_t * 0.6f), Mathf.Sin(_t * 0.37f) * 0.4f) * r * 0.22f : Vector2.Zero;
        DrawCircle(mid + look, r * open, new Color(CrtSkin.Ink, 0.92f));
        DrawCircle(mid + look + new Vector2(-r, -r) * open * 0.4f, Mathf.Max(0.8f, r * 0.1f), new Color(1f, 1f, 1f, 0.75f));
        if (_state == UnitState.Low) // a heavy eyelid
        {
            float lid = r * (0.35f + 0.25f * Mathf.Sin(_t * 0.9f));
            DrawRect(new Rect2(mid.X - r, mid.Y - r, 2f * r, lid), new Color(CrtSkin.Steel1, 0.95f));
        }
    }
}
