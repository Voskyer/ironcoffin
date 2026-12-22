using Godot;

namespace IronCoffin.Core;

/// <summary>The alarm light, in the 90 seconds on the ship and at battle stations aboard: one slow crimson breath, never a strobe. The rhythm
/// is fixed on purpose. As the clock runs down the light gets deeper, not faster. For show only.</summary>
public static class AlertGlow
{
    /// <summary>Seconds from one swell to the next, and seconds for the light to come up or die away.</summary>
    public const float Period = 4.8f, Fade = 1.6f;
    /// <summary>What is left of the light at the bottom of a breath.</summary>
    const float Ember = 0.22f;
    static readonly Color Crimson = new(0.62f, 0.03f, 0.04f);

    /// <summary>0..1: a long even swell that starts from the ember.</summary>
    public static float Breath(float t)
    {
        float s = 0.5f - 0.5f * Mathf.Cos(t * Mathf.Tau / Period);
        return Mathf.Lerp(Ember, 1f, s * s * (3f - 2f * s) * 0.4f + s * 0.6f);
    }

    /// <summary>How strong the light is `t` seconds after the alarm. `urgency` 0..1 deepens it.</summary>
    public static float Level(float t, float urgency = 0f) =>
        t <= 0f ? 0f : Breath(t) * Mathf.Lerp(0.7f, 1f, Mathf.Clamp(urgency, 0f, 1f)) * Mathf.Min(1f, t / Fade);

    /// <summary>What the lamps do to everything standing under them.</summary>
    public static Color Tint(float level) => new(1f - 0.06f * level, 1f - 0.45f * level, 1f - 0.48f * level);

    /// <summary>The red that gathers at the edges of the picture and leaves the middle clear to read. Full-screen, tinted by <see cref="Edge"/>.</summary>
    public static TextureRect Vignette()
    {
        var ramp = new Gradient { Offsets = new[] { 0f, 0.45f, 1f }, Colors = new[] { new Color(1, 1, 1, 0), new Color(1, 1, 1, 0.12f), new Color(1, 1, 1, 1) } };
        return new TextureRect
        {
            Texture = new GradientTexture2D { Gradient = ramp, Width = 256, Height = 144, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new(0.5f, 0.5f), FillTo = new(1.08f, 0.5f) },
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale,
            TextureFilter = CanvasItem.TextureFilterEnum.Linear, MouseFilter = Control.MouseFilterEnum.Ignore, Modulate = Edge(0f),
        };
    }

    public static Color Edge(float level) => new(Crimson, 0.5f * level);
}
