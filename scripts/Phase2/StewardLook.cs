using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>How the two Stewards look: folded up in their bays until woken, then standing in them, working, or (once A.E.G.I.S. turns them)
/// looming. The eye says which stage they have reached. Drawing only: the simulation never reads any of it.</summary>
public static class StewardLook
{
    static readonly Color Green = new(0.45f, 1f, 0.45f), Amber = new(1f, 0.66f, 0.16f), Red = new(1f, 0.13f, 0.1f);
    /// <summary>How far a docked Steward backs into its bay, in tiles.</summary>
    public const float BackIn = 0.44f;
    const float LowBattery = 15f;

    public static bool Hostile(StewardStage stage) => stage >= StewardStage.Interfering;

    public static CrewPose Pose(TankScene t, CrewMember c)
    {
        var s = t.Stations.FirstOrDefault(s => s.Deck == c.Deck && s.Access.Contains(c.Cell));
        bool still = !c.IsMoving && c.Pos.DistanceTo(c.Cell) < 0.05f;
        bool docked = still && s is { StewardDock: true };
        var at = docked ? c.Pos + Facing.NE.Grid() * BackIn : c.Pos;
        if (c.Inert) return new(CrewAction.Dormant, Facing.SW, at);
        if (c.IsMoving) return new(CrewAction.Walk, c.Facing, c.Pos);
        var rest = Hostile(t.Sim.StageOf(c)) ? CrewAction.Menace : CrewAction.Idle;
        if (still && c.Checking is { } look) return new(look.Act == CrewAction.OperateStation ? look.Act : rest, look.Look, c.Pos);
        if (docked) return new(rest, Facing.SW, at); // back to the wall, looking out
        if (!still || s == null) return new(rest, c.Facing, c.Pos);
        var facing = CrewPoses.Toward(t.Decks[c.Deck], s, c.Cell, c.Facing);
        bool posted = c.AssignedStation == s.Id && c.Post?.Cell == c.Cell;
        return posted ? new(CrewAction.OperateStation, facing, c.Pos + facing.Grid() * CrewPoses.LeanIn) : new(rest, facing, c.Pos);
    }

    /// <summary>Dark when off; a stutter of amber while booting; then green, amber or red by stage. A dying battery makes it flicker.</summary>
    public static Color EyeColor(CrewMember c, StewardStage stage, float time)
    {
        if (c.Inert) return Colors.Transparent;
        var steady = Hostile(stage) ? Red : stage == StewardStage.Logging ? Amber : Green;
        var a = c.Anim;
        if (a.Action == CrewAction.Boot)
        {
            float k = a.Clock / CrewAnimator.BootSeconds;
            if (k < 0.2f) return Colors.Transparent;
            if (k < 0.65f) return new Color(Amber, Mathf.Sin(a.Clock * 31f) + Mathf.Sin(a.Clock * 13f) > 0f ? 0.75f : 0.15f);
            return Amber.Lerp(steady, (k - 0.65f) / 0.35f);
        }
        float glow = Hostile(stage) ? 1f : 0.86f + 0.14f * Mathf.Sin(time * 1.7f + c.Id[^1]);
        if (c.Battery < LowBattery && Mathf.PosMod(time * 2.3f + c.Id[^1], 1f) < 0.3f) glow = 0.25f;
        return new Color(steady, glow);
    }

    /// <summary>Cold and unlit while off, warming as it boots.</summary>
    public static Color Tint(CrewMember c)
    {
        var cold = new Color(0.72f, 0.77f, 0.87f);
        return c.Inert ? cold : c.Anim.Action == CrewAction.Boot ? cold.Lerp(Colors.White, Mathf.Min(1f, c.Anim.Clock / CrewAnimator.BootSeconds)) : Colors.White;
    }

    /// <summary>Dust and cold on a machine that is off, dust shaken loose as it boots, steam from the back once it runs.</summary>
    public static void Effects(TankScene t, CrewMember c, float time)
    {
        var a = c.Anim;
        var feet = Iso.ToScreen(a.At).Round();
        int seed = c.Id[^1];
        if (c.Deactivated)
        {
            t.DrawTexture(Art.Tex($"people/{c.Id}/dust"), feet - new Vector2(48, 77));
            for (int i = 0; i < 7; i++) // motes hanging in the cold air
            {
                float life = Mathf.PosMod(time * 0.07f + i * 0.31f + seed * 0.17f, 1f);
                var p = feet + new Vector2(Mathf.Sin(i * 2.7f + life * 4f) * 27f, -66f + 62f * life);
                t.DrawRect(new Rect2(p.Round(), Vector2.One), new Color(0.78f, 0.82f, 0.86f, 0.6f * Mathf.Sin(life * Mathf.Pi)));
            }
            for (int i = 0; i < 3; i++) // cold rolling out over the sill
            {
                float life = Mathf.PosMod(time * 0.11f + i / 3f + seed * 0.4f, 1f);
                Puff(t, feet + new Vector2(-10f - 12f * life + 9f * i, 4f + 7f * life), 9f + 9f * life, 0.34f, new Color(0.62f, 0.74f, 0.84f, 0.16f * Mathf.Sin(life * Mathf.Pi)));
            }
            return;
        }
        if (c.Inert) return;
        if (a.Action == CrewAction.Boot)
        {
            float k = a.Clock / CrewAnimator.BootSeconds;
            for (int i = 0; i < 16 && k > 0.35f; i++)
            {
                float fall = (k - 0.35f) * (1.1f + i % 4 * 0.3f);
                var p = feet + new Vector2(-24f + i * 3.1f, -58f + i % 5 * 4f + 62f * fall * fall);
                if (p.Y < feet.Y + 4f) t.DrawRect(new Rect2(p.Round(), Vector2.One), new Color(0.72f, 0.72f, 0.66f, 0.8f));
            }
        }
        if (a.Action == CrewAction.Walk) return;
        // a short vent every few seconds, more often once it is angry
        float every = a.Action == CrewAction.Boot ? 1.4f : Hostile(t.Sim.Story.Stage) ? 2.6f : 4.6f;
        float v = Mathf.PosMod(time + seed * 1.9f, every) / 1.1f;
        if (v >= 1f) return;
        var stack = feet + new Vector2(a.Facing.IsLeft() ? 14f : -15f, -58f);
        for (int i = 0; i < 3; i++)
            Puff(t, stack + new Vector2((a.Facing.IsLeft() ? 7f : -7f) * v + i * 3f - 3f, -(16f + 5f * i) * v), 2.5f + 6f * v, 0.8f, new Color(0.76f, 0.79f, 0.77f, 0.4f * (1f - v)));
    }

    static void Puff(CanvasItem ci, Vector2 at, float r, float flat, Color c) => IsoDraw.DrawEllipse(ci, at.Round(), r, r * flat, c);
}
