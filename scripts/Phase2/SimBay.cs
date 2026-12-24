using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>The simulator bay on Deck 1: three padded drill pods with a visor on an arm, wired to two consoles behind the war table. Gun drills
/// happen here. When it is worth drilling, and how the pods are drawn (the ship's briefing room has the same model, see Phase1/ShipRenderer).</summary>
public static class SimBay
{
    public const string Id = "simulator";
    /// <summary>Hips above the floor in a pod.</summary>
    public const float SeatHeight = 10f;
    /// <summary>One pod to a cell, each a different build. Listed in the order they fill.</summary>
    public static readonly Dictionary<Vector2I, string> Pods = new() { [new(7, 10)] = "simpod_b", [new(6, 11)] = "simpod_a", [new(8, 10)] = "simpod_c" };
    public static readonly Vector2I[] Cells = Pods.Keys.ToArray();

    /// <summary>Drill is for quiet days, once a day, and rather after midday than before: everything that keeps the hull alive comes first.</summary>
    public static float Need(TankSim s) => s.Threat.Active || s.SilentRunning || s.AtStations ? 0f : s.Vetting.WantsPod ? 61f : s.DrilledDay == s.Day ? 20f : s.Watch % 2 == 1 ? 50f : 34f;

    /// <summary>The pod kicks under whoever is flying it: a pixel up now and then.</summary>
    public static float Buck(TankScene t, Vector2I cell) => Mathf.Sin(t.Anim * 5f + cell.X * 1.7f) + Mathf.Sin(t.Anim * 2.3f + cell.Y) > 0.9f ? 1f : 0f;

    public static void Draw(TankScene t, List<CrewMember> people, List<(float, System.Action)> list)
    {
        var s = t.StationById(Id);
        foreach (var (cell, look) in Pods)
        {
            var rider = people.FirstOrDefault(c => c.Anim.Action == CrewAction.Simulate && c.Anim.At.DistanceTo(cell) < 0.1f);
            Pod(t, cell, look, CrewPoses.Toward(t.Decks[s.Deck], s, cell, Facing.SE), rider, t.Sim.SilentRunning ? 0f : 1f, t.Anim, list);
        }
    }

    /// <summary>One pod in two layers with room for a person between them. It is built facing down-right and flipped to face down-left.</summary>
    public static void Pod(CanvasItem ci, Vector2I cell, string look, Facing facing, CrewMember rider, float power, float time, List<(float, System.Action)> list)
    {
        float depth = cell.X + cell.Y;
        var ground = Iso.ToScreen(cell);
        var flip = new Vector2(facing.IsLeft() ? -1f : 1f, 1f);
        void Layer(string tile, Vector2 at)
        {
            ci.DrawSetTransform(ground, 0f, flip);
            ci.DrawTexture(Art.Tex("props/" + tile), at);
            ci.DrawSetTransform(Vector2.Zero);
        }
        list.Add((depth + 0.02f, () => Layer(look, new Vector2(-32, -72))));
        list.Add((depth + 0.09f, () =>
        {
            Layer(look + "_front", new Vector2(-32, -72));
            // the visor: on their face while they fly it, hung up beside the headrest when the pod is empty
            var eyes = rider != null ? new Vector2(5f, -35f - rider.Anim.Lift) : new Vector2(5f, -66f);
            Layer("simvisor_rig", new Vector2(-32, -84)); // the arm swings with nothing on it while somebody wears the set
            Layer("simvisor_" + look[^1], eyes - new Vector2(12, 11));
            if (rider == null || power <= 0f) return;
            float flicker = 0.55f + 0.25f * Mathf.Sin(time * 9f + cell.X) + 0.2f * Mathf.Sin(time * 23f);
            IsoDraw.DrawEllipse(ci, ground + eyes * flip + new Vector2(3f * flip.X, 1f), 9f, 6f, new Color(0.4f, 1f, 0.5f, 0.16f * flicker));
        }));
    }
}
