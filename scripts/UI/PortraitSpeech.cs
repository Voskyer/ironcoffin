using System;
using System.Collections.Generic;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>What a portrait does while its owner talks. People: the painting's own lower lip drops, the brow lifts and the chin dips on the weighted
/// syllables. CANTOR: the lens steps between two fixed brightnesses, one step to a syllable, and the slit stops to read you. WARDEN: the
/// glow swells and sinks with the voice and the iris opens. No new art: everything is cut from the approved paintings.</summary>
public partial class MoodPortrait
{
    /// <summary>The line this person is saying at the moment, or null.</summary>
    public Func<Speech> Voice;
    Speech Saying => Voice?.Invoke() is { Over: false } s ? s : null;

    /// <summary>The line between the lips on each 128px painting: left end, right end, row.</summary>
    static readonly Dictionary<string, (int x0, int x1, int y)> Mouths = new()
    {
        ["hale"] = (75, 90, 73), ["hale_f"] = (76, 89, 72), ["okafor"] = (76, 90, 74), ["brandt"] = (76, 91, 76), ["reyes"] = (75, 89, 74), ["tanaka"] = (77, 91, 74),
        ["volkova"] = (74, 88, 75), ["pereira"] = (75, 91, 75), ["novak"] = (76, 89, 74), ["kessler"] = (77, 90, 74), ["ashdown"] = (71, 85, 72), ["rook"] = (72, 86, 60),
    };
    const int LipRows = 5;
    /// <summary>The strip of forehead the brows move in: across, and down.</summary>
    static readonly Rect2 Brow = new(64f, 44f, 36f, 7f);
    static readonly Color Throat = new("1c0b0a");

    public static bool HasMouth(string id) => Mouths.ContainsKey(id);

    /// <summary>The chin goes down with the weight of a word.</summary>
    Vector2 Nod(float k) => Saying is { Silent: false, Stressed: true } ? new Vector2(0f, Mathf.Max(1f, k)) : Vector2.Zero;

    /// <summary>Drawn over the face: lips apart and brows up, by moving pieces of the same picture.</summary>
    void Talk(Texture2D face, Vector2 at, float k, Color light)
    {
        if (Saying is not { } s) return;
        if (s.Stressed) DrawTextureRectRegion(face, new Rect2(at + (Brow.Position - Vector2.Down) * k, Brow.Size * k), Brow, light);
        if (s.Mouth == 0 || !Mouths.TryGetValue(_who.BaseLook, out var m)) return;
        if (_mood == CrewMood.Content) m = (m.x0 - 3, m.x1 - 1, m.y - 1); // a smile sits higher and wider
        float open = Mathf.Max(1f, Mathf.Round(s.Mouth * k)), wide = (m.x1 - m.x0 + 1) * k;
        var lip = at + new Vector2(m.x0, m.y + 1) * k;
        DrawTextureRectRegion(face, new Rect2(lip + new Vector2(0f, open), new Vector2(wide, LipRows * k)), new Rect2(m.x0, m.y + 1, m.x1 - m.x0 + 1, LipRows), light);
        DrawRect(new Rect2(lip + new Vector2(k, 0f), new Vector2(wide - 2f * k, open)), Throat * light);
    }

    /// <summary>How bright a lens is drawn: 1 = as on the deck.</summary>
    float Lamp(Speech s) => _who.Id == TankSim.WardenId ? 0.62f + 0.75f * s.Loud : s.Mouth >= 2 ? 1.35f : 0.5f;

    /// <summary>The lens while it talks. Dimmer than at rest between words, and past its normal glow on them.</summary>
    void Pulse(Rect2 box, Vector2 mid, float r, Speech s)
    {
        float lamp = Lamp(s);
        var eye = _who.Anim.Eye;
        var tex = Art.Tex(Face + "_eye");
        DrawTextureRect(tex, box, false, new Color(eye * Mathf.Min(1f, lamp), eye.A));
        if (lamp <= 1f) return;
        DrawTextureRect(tex, box, false, new Color(eye.Lightened(0.6f), (lamp - 1f) * eye.A));
        for (int i = 3; i > 0; i--) DrawCircle(mid, r * (1f + 0.45f * i), new Color(eye, 0.16f * (lamp - 0.8f)));
    }
}
