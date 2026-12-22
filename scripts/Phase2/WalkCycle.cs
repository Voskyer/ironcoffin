using Godot;

namespace IronCoffin.Phase2;

/// <summary>The rhythm of a machine this size walking: a foot every couple of seconds, a jolt through the hull when it lands, a slow lean
/// from side to side between. For show only: no dice, no simulation, nothing saved.</summary>
public sealed class WalkCycle
{
    /// <summary>Seconds from one footfall to the next, seconds to get going, and seconds for the hull to settle once it is told to stand.</summary>
    public const float StepTime = 1.9f, Ramp = 2.4f, Settle = 0.6f;
    /// <summary>How much of the shaking reaches each deck: the legs hang from Deck 3.</summary>
    public static readonly float[] DeckShake = { 0.55f, 0.75f, 1f };
    const float Jolt = 4.2f, Lean = 1.5f, Hum = 0.3f;

    /// <summary>0 = standing, 1 = full stride. Follows what it is told gradually.</summary>
    public float Force { get; private set; }
    /// <summary>How far through the present stride, 0 to 1.</summary>
    public float Phase { get; private set; } = 0.5f;
    public int Steps { get; private set; }
    float _time;

    /// <summary>Both feet together, 0 to 1: a foot comes down at 0 and the other one at a half. The hologram on the map steps to this.</summary>
    public float Stride => (Steps % 2 + Phase) / 2f;

    /// <summary>Move the clock on by `dt` with the hull walking as hard as `wanted` (HullMotion.Force). True on the frame a foot comes down.
    /// Told to stand, the cycle stops dead: no further step, only the sway dying away.</summary>
    public bool Tick(float dt, float wanted)
    {
        if (wanted <= 0f)
        {
            Force = Mathf.MoveToward(Force, 0f, dt / Settle);
            if (Force <= 0f) Phase = 0.5f; // the next foot is already half way down when she sets off
            return false;
        }
        _time += dt;
        Force = Mathf.MoveToward(Force, wanted, dt / Ramp);
        Phase += dt / StepTime;
        if (Phase < 1f) return false;
        Phase -= Mathf.Floor(Phase);
        Steps++;
        return true;
    }

    /// <summary>Where the camera sits against its rest position, in pixels.</summary>
    public Vector2 Offset(int deck, float rumble) => Offset(Force, Phase, Steps, _time, deck, rumble);

    public static Vector2 Offset(float force, float phase, int steps, float time, int deck, float rumble)
    {
        float amp = Mathf.Max(0f, force) * Mathf.Clamp(rumble, 0f, 1f) * DeckShake[Mathf.Clamp(deck, 0, 2)];
        if (amp <= 0f) return Vector2.Zero;
        float since = phase * StepTime;
        float jolt = steps > 0 ? Jolt * Mathf.Exp(-5f * since) * Mathf.Cos(since * 24f) : 0f;
        float lean = Lean * Mathf.Sin(phase * Mathf.Pi) * (steps % 2 == 0 ? 1f : -1f);
        return new Vector2(lean + Hum * Mathf.Sin(time * 61f), jolt + Hum * Mathf.Sin(time * 53f)) * amp;
    }

    /// <summary>The furthest the camera can be pushed at this setting (the check that OFF means off and the rest stays gentle).</summary>
    public static float Furthest(int deck, float rumble) => (Jolt + Lean + 2f * Hum) * Mathf.Clamp(rumble, 0f, 1f) * DeckShake[Mathf.Clamp(deck, 0, 2)];
}
