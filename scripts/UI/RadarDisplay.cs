using Godot;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>CRT radar scope. Unmanned or silent = blind: static only. The threat is never shown any other way.</summary>
public partial class RadarDisplay : Control
{
    public TankSim Sim;
    float _sweep;
    readonly RandomNumberGenerator _rng = new();

    public override void _Ready() => CustomMinimumSize = new Vector2(180, 180);

    public override void _Process(double delta)
    {
        _sweep = Mathf.PosMod(_sweep + (float)delta * 2.4f, Mathf.Tau);
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (Sim == null) return;
        var c = Size / 2f;
        float r = Mathf.Min(Size.X, Size.Y) / 2f - 6f;
        DrawCircle(c, r, new Color(0.02f, 0.07f, 0.03f));
        var ring = UiKit.PhosphorDim;
        for (int i = 1; i <= 3; i++) DrawArc(c, r * i / 3f, 0, Mathf.Tau, 48, ring, 1f);
        DrawLine(c + new Vector2(-r, 0), c + new Vector2(r, 0), ring, 1f);
        DrawLine(c + new Vector2(0, -r), c + new Vector2(0, r), ring, 1f);
        DrawCircle(c, 3f, UiKit.Phosphor); // us
        var font = CrtSkin.Mono;

        if (!Sim.RadarOnline)
        {
            for (int i = 0; i < 90; i++)
            {
                var p = c + new Vector2(_rng.RandfRange(-r, r), _rng.RandfRange(-r, r));
                if (p.DistanceTo(c) < r) DrawRect(new Rect2(p, new Vector2(2, 2)), new Color(0.3f, 0.6f, 0.35f, _rng.RandfRange(0.1f, 0.5f)));
            }
            string why = Sim.SilentRunning ? "SILENT RUNNING" : Sim.RadarJammed ? "INTERFERENCE" : "UNMANNED";
            DrawString(font, c + new Vector2(-48, -6), "RADAR BLIND", HorizontalAlignment.Left, -1, 14, UiKit.Alarm);
            DrawString(font, c + new Vector2(-48, 12), why, HorizontalAlignment.Left, -1, 11, UiKit.Amber);
            return;
        }

        var dir = Vector2.FromAngle(_sweep);
        for (int i = 0; i < 12; i++)
        {
            var dd = Vector2.FromAngle(_sweep - i * 0.04f);
            DrawLine(c, c + dd * r, new Color(UiKit.Phosphor, 0.35f * (1f - i / 12f)), 2f);
        }
        DrawLine(c, c + dir * r, UiKit.Phosphor, 2f);
        var t = Sim.Threat;
        if (t.Active)
        {
            var bp = c + Vector2.FromAngle(Mathf.DegToRad(t.Bearing - 90f)) * (r * Mathf.Clamp(t.Distance / 120f, 0.05f, 1f));
            float glow = 0.5f + 0.5f * Mathf.Sin(Time.GetTicksMsec() / 120f);
            DrawCircle(bp, 5f + 2f * glow, new Color(1f, 0.3f, 0.2f, 0.9f));
            DrawString(font, bp + new Vector2(8, -6), $"{t.Distance:0}", HorizontalAlignment.Left, -1, 10, UiKit.Alarm);
        }
        if (Sim.Story.GhostDay == Sim.Day && Time.GetTicksMsec() % 2600 < 1500)
        {
            // a return with a bearing and no range: somebody outside is feeding the set
            var gp = c + Vector2.FromAngle(Mathf.DegToRad(Sim.Story.GhostBearing - 90f)) * r * 0.62f;
            DrawArc(gp, 6f, 0, Mathf.Tau, 16, UiKit.Amber, 1f);
            DrawString(font, gp + new Vector2(8, -6), "?", HorizontalAlignment.Left, -1, 12, UiKit.Amber);
        }
        DrawString(font, new Vector2(6, 14), "SONAR/RADAR", HorizontalAlignment.Left, -1, 10, UiKit.PhosphorDim);
    }
}
