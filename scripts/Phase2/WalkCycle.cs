using Godot;

namespace IronCoffin.Phase2;

/// <summary>The rhythm of a machine this size walking: a foot every couple of seconds, a jolt through the hull when it lands, a slow lean
/// from side to side between. For show only: no dice, no simulation, nothing saved.</summary>
public sealed class WalkCycle
{
    /// <summary>Seconds from one footfall to the next, and seconds to get going or come to a stand.</summary>
    public const float StepTime = 1.9f, Ramp = 2.4f;
    /// <summary>How much of the shaking reaches each deck: the legs hang from Deck 3.</summary>
    public static readonly float[] DeckShake = { 0.55f, 0.75f, 1f };
    const float Jolt = 4.2f, Lean = 1.5f, Hum = 0.3f;

    /// <summary>0 = standing, 1 = full stride. Follows what it is told gradually.</summary>
    public float Force { get; private set; }
    /// <summary>How far through the present stride, 0 to 1.</summary>
    public float Phase { get; private set; }
    public int Steps { get; private set; }
    float _time;

    /// <summary>How hard the hull is moving in each part of the day: full stride while the watches run, kept down while the player reads.</summary>
    public static float Wanted(bool walking, DayPhase phase) => !walking ? 0f : phase switch
    {
        DayPhase.Resolving => 1f, DayPhase.Event => 0.55f, DayPhase.Planning or DayPhase.Briefing => 0.45f, DayPhase.Morning => 0.3f, _ => 0f,
    };

    /// <summary>Move the clock on. True on the frame a foot comes down.</summary>
    public bool Tick(float dt, float wanted)
    {
        _time += dt;
        Force = Mathf.MoveToward(Force, wanted, dt / Ramp);
        if (Force <= 0.001f) { Phase = 0.5f; return false; } // the next foot is already half way down when she sets off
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
