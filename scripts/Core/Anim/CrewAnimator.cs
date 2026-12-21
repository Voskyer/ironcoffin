using Godot;

namespace IronCoffin.Core;

/// <summary>Where and how someone should be shown. At = grid point of the anchor (feet, seat or bunk head), Lift = pixels above the floor.</summary>
public readonly record struct CrewPose(CrewAction Action, Facing Facing, Vector2 At, float Lift = 0f)
{
    public bool Seated => Action is CrewAction.Sit or CrewAction.EatDrink;
}

/// <summary>One person's animation state machine. Each tick it is told the pose the routine wants; it walks the last step to the anchor,
/// restarts the clip when the action changes, and picks the frame. It only affects drawing: the simulation never reads it.</summary>
public sealed class CrewAnimator
{
    /// <summary>Tiles covered by one full walk cycle (two steps), measured from the sheets, so feet do not slide.</summary>
    public const float TilesPerCycle = 1.6f;
    /// <summary>Speed of the last step from the access cell onto a seat, tray or cot.</summary>
    const float StepIn = 3f;

    public CrewAction Action { get; private set; } = CrewAction.Idle;
    public Facing Facing { get; private set; } = Facing.SE;
    public Vector2 At { get; private set; }
    public float Lift { get; private set; }
    public float Clock { get; private set; }
    public float Travelled { get; private set; }
    /// <summary>The body is where the pose wants it (not still stepping in).</summary>
    public bool Settled { get; private set; } = true;
    public bool Seated => Action is CrewAction.Sit or CrewAction.EatDrink;

    int _deck = -1;
    float _still;

    public void Tick(CrewPose want, int deck, float dt)
    {
        bool cut = deck != _deck;
        _deck = deck;
        var from = At;
        float gap = At.DistanceTo(want.At);
        // Following a walk is exact. Anything further than a step is a cut: a lift ride, a loaded save, the watch being settled.
        if (cut || want.Action == CrewAction.Walk || want.Action == CrewAction.Sleep || gap > 1.6f) At = want.At;
        else At = At.MoveToward(want.At, StepIn * dt);
        Settled = At.DistanceTo(want.At) < 0.01f;

        var moved = cut ? Vector2.Zero : At - from;
        float dist = moved.Length();
        if (dist < 1.6f) Travelled += dist;
        _still = dist > 0.0005f ? 0f : _still + dt;

        // walking while covering ground; a short hop onto a stool belongs to the sit-down frames instead
        bool stepping = !Settled && gap > 0.45f;
        var action = want.Action == CrewAction.Walk ? (_still > 0.12f ? CrewAction.Idle : CrewAction.Walk) : stepping ? CrewAction.Walk : want.Action;
        Facing = stepping ? Facings.FromGrid(want.At - At, Facing) : want.Facing;
        Lift = stepping ? 0f : want.Lift;
        if (action == Action) { Clock += dt; return; }
        bool wasSeated = Seated;
        Action = action;
        if (!(wasSeated && Seated)) Clock = 0f; // putting the mug down and staying seated is not a new sit-down
    }

    /// <summary>Which frame of a sheet to show now. Seed keeps a table of people from raising their mugs in unison.</summary>
    public int Frame(SheetRef sheet, int seed = 0)
    {
        var clip = sheet.Clip;
        int f;
        if (Action == CrewAction.Walk)
            f = clip.Loop[Mathf.PosMod((int)(Travelled / TilesPerCycle * clip.Loop.Length), clip.Loop.Length)];
        else
        {
            int n = (int)(Clock * clip.Fps);
            f = n < clip.Intro.Length ? clip.Intro[n] : clip.Loop[(n - clip.Intro.Length + (clip.Intro.Length > 0 ? seed % 5 : seed)) % clip.Loop.Length];
        }
        return Mathf.Clamp(f, 0, sheet.Frames - 1);
    }
}
