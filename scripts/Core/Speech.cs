using System.Collections.Generic;
using Godot;

namespace IronCoffin.Core;

/// <summary>One line being said out loud: the text cut into syllables, each with a length and an open mouth, so a portrait can keep time with
/// the words as they appear. No sound and no dice, only a clock.</summary>
public sealed class Speech
{
    /// <summary>Seconds a syllable takes, and the breath after a comma and after a full stop.</summary>
    public const float Syllable = 0.13f, Comma = 0.14f, Stop = 0.28f;
    const float LastBreath = 0.4f;

    public readonly CrewMember Who;
    public readonly string Text;
    /// <summary>Thinking, not talking: the brow moves, the mouth does not.</summary>
    public readonly bool Silent;
    readonly List<(float from, float to, int open, int chars, bool stress)> _beats = new();
    readonly float _length;
    float _t;

    public Speech(CrewMember who, string text, bool silent = false)
    {
        (Who, Text, Silent) = (who, text ?? "", silent);
        float at = 0f;
        int since = 0;
        for (int i = 0; i < Text.Length; i++)
        {
            char ch = char.ToLowerInvariant(Text[i]);
            bool ends = i + 1 == Text.Length;
            if (IsVowel(ch) && (ends || !IsVowel(char.ToLowerInvariant(Text[i + 1]))) || char.IsDigit(ch))
            {
                since++;
                _beats.Add((at, at + Syllable, ch is 'a' or 'o' ? 3 : ch is 'u' or 'y' ? 1 : 2, i + 1, since % 4 == 1));
                at += Syllable;
            }
            else if (ch is '.' or '!' or '?' or ':' or ';' && !ends || ch is ',') { at += ch == ',' ? Comma : Stop; since = 0; }
        }
        _length = at;
    }

    static bool IsVowel(char ch) => ch is 'a' or 'e' or 'i' or 'o' or 'u' or 'y';

    public float Seconds => _length;
    public bool On => _t < _length;
    /// <summary>Long enough after the last word for the face to settle.</summary>
    public bool Over => _t > _length + LastBreath;
    public void Tick(float dt) => _t += dt;
    public void Finish() => _t = Mathf.Max(_t, _length);

    (float from, float to, int open, int chars, bool stress)? Beat
    {
        get
        {
            foreach (var b in _beats) if (_t >= b.from && _t < b.to) return b;
            return null;
        }
    }

    /// <summary>How far the lips are apart, 0-3 pixels of the 128 pixel painting. Closed between syllables and in every pause.</summary>
    public int Mouth => Silent || Beat is not { } b ? 0 : (_t - b.from) / (b.to - b.from) < 0.62f ? b.open : Mathf.Min(1, b.open - 1);
    /// <summary>The weight falls on this syllable: brow up, chin down.</summary>
    public bool Stressed => Beat is { stress: true };
    /// <summary>0-1, how loud it is right now, rising and falling with each syllable. What a lens does instead of a mouth.</summary>
    public float Loud => Beat is { } b ? (0.45f + 0.18f * b.open) * Mathf.Sin(Mathf.Pi * Mathf.Clamp((_t - b.from) / (b.to - b.from), 0f, 1f)) + (b.stress ? 0.1f : 0f) : 0f;

    /// <summary>How much of the text has been said.</summary>
    public int Said
    {
        get
        {
            if (!On || _beats.Count == 0) return Text.Length;
            int from = 0;
            float then = 0f;
            foreach (var b in _beats)
            {
                if (_t < b.to) return from + (int)((b.chars - from) * Mathf.Clamp((_t - then) / (b.to - then), 0f, 1f));
                (from, then) = (b.chars, b.to);
            }
            return from;
        }
    }
}
