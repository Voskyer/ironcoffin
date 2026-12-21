using System;
using System.Linq;
using Godot;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>The face of the radio: an 88-148 MHz band scale with a travelling needle, a frequency readout, a signal-strength
/// meter, a carrier-lock lamp and a big tuning knob. Drag along the scale or roll the wheel over it to tune.</summary>
public partial class RadioDial : Control
{
    public RadioSet Radio;
    /// <summary>Asked for a new frequency by the mouse (the panel decides whether the set is powered).</summary>
    public event Action<float> Tuned;
    bool _drag;
    float _needle; // smoothed signal needle

    public override void _Ready()
    {
        CustomMinimumSize = new Vector2(880, 236);
        MouseFilter = MouseFilterEnum.Stop;
    }

    Rect2 Band => new(24, 86, Size.X - 48, 62);
    float XOf(float mhz) => Band.Position.X + (mhz - RadioSet.Min) / (RadioSet.Max - RadioSet.Min) * Band.Size.X;
    float MhzAt(float x) => RadioSet.Min + Mathf.Clamp((x - Band.Position.X) / Band.Size.X, 0f, 1f) * (RadioSet.Max - RadioSet.Min);

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex == MouseButton.Left) { _drag = mb.Pressed && Band.Grow(14).HasPoint(mb.Position); if (_drag) Tuned?.Invoke(MhzAt(mb.Position.X)); }
            else if (mb.Pressed && mb.ButtonIndex == MouseButton.WheelUp) Tuned?.Invoke(Radio.Frequency + 0.1f);
            else if (mb.Pressed && mb.ButtonIndex == MouseButton.WheelDown) Tuned?.Invoke(Radio.Frequency - 0.1f);
            AcceptEvent();
        }
        else if (e is InputEventMouseMotion mm && _drag) Tuned?.Invoke(MhzAt(mm.Position.X));
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree()) return;
        float jitter = Radio.Powered ? 0.03f * Mathf.Sin(Time.GetTicksMsec() / 53f) : 0f;
        _needle = Mathf.Lerp(_needle, Radio.Signal + jitter, 1f - Mathf.Exp(-(float)delta * 9f));
        QueueRedraw();
    }

    public override void _Draw()
    {
        var mono = CrtSkin.Mono;
        bool on = Radio.Powered;
        var lit = on ? UiKit.Phosphor : CrtSkin.Steel3;
        var dim = on ? UiKit.PhosphorDim : CrtSkin.Steel2;
        var amber = on ? UiKit.Amber : CrtSkin.Steel3;

        // ---- frequency readout (left) ----
        DrawRect(new Rect2(24, 8, 330, 62), CrtSkin.Ink);
        DrawRect(new Rect2(24, 8, 330, 62), CrtSkin.Crt1, false, 2f);
        string freq = on ? $"{Radio.Frequency:000.00}" : "---.--";
        DrawString(CrtSkin.Display, new Vector2(40, 56), freq, HorizontalAlignment.Left, -1, 40, amber);
        DrawString(mono, new Vector2(286, 56), "MHz", HorizontalAlignment.Left, -1, 18, dim);

        // ---- signal meter (middle) ----
        var m = new Rect2(374, 8, 250, 62);
        DrawRect(m, CrtSkin.Ink);
        DrawRect(m, CrtSkin.Crt1, false, 2f);
        DrawString(mono, m.Position + new Vector2(8, 16), "SIGNAL", HorizontalAlignment.Left, -1, 11, dim);
        var pivot = m.Position + new Vector2(m.Size.X / 2f, m.Size.Y + 34f);
        const float r = 82f;
        for (int i = 0; i <= 10; i++)
        {
            float a = Mathf.DegToRad(-140f + i * 10f);
            var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            DrawLine(pivot + dir * (r - (i % 5 == 0 ? 9 : 5)), pivot + dir * r, i >= 7 ? amber : dim, i % 5 == 0 ? 2f : 1f);
        }
        float na = Mathf.DegToRad(-140f + Mathf.Clamp(_needle, 0f, 1f) * 100f);
        DrawLine(pivot + new Vector2(Mathf.Cos(na), Mathf.Sin(na)) * 40f, pivot + new Vector2(Mathf.Cos(na), Mathf.Sin(na)) * (r - 2f), on ? CrtSkin.BloodLit : CrtSkin.Steel3, 2f);
        float ta = Mathf.DegToRad(-140f + RadioSet.LockThreshold * 100f);
        DrawString(mono, pivot + new Vector2(Mathf.Cos(ta), Mathf.Sin(ta)) * (r + 4f) + new Vector2(-6, 2), "LOCK", HorizontalAlignment.Left, -1, 9, amber);

        // ---- lock lamp + bar (right) ----
        var l = new Rect2(644, 8, Size.X - 668, 62);
        DrawRect(l, CrtSkin.Ink);
        DrawRect(l, CrtSkin.Crt1, false, 2f);
        bool locked = on && Radio.LockProgress >= 1f;
        bool blink = Time.GetTicksMsec() % 500 < 280;
        var lamp = locked ? UiKit.Phosphor : Radio.LockProgress > 0f && blink ? UiKit.Amber : CrtSkin.Steel1;
        DrawCircle(l.Position + new Vector2(22, 31), 10f, CrtSkin.Steel0);
        DrawCircle(l.Position + new Vector2(22, 31), 7.5f, lamp);
        if (locked) DrawCircle(l.Position + new Vector2(22, 31), 14f, new Color(UiKit.Phosphor, 0.18f));
        DrawString(mono, l.Position + new Vector2(42, 24), locked ? "CARRIER LOCKED" : Radio.LockProgress > 0f ? "ACQUIRING..." : on ? "NO CARRIER" : "SET DARK", HorizontalAlignment.Left, -1, 13, locked ? UiKit.Phosphor : amber);
        var bar = new Rect2(l.Position + new Vector2(42, 34), new Vector2(l.Size.X - 56, 12));
        DrawRect(bar, CrtSkin.Steel0);
        DrawRect(new Rect2(bar.Position, new Vector2(bar.Size.X * Radio.LockProgress, bar.Size.Y)), locked ? UiKit.PhosphorDim : UiKit.AmberDim);
        DrawRect(bar, CrtSkin.Steel3, false, 1f);

        // ---- band scale ----
        var s = Band;
        DrawRect(s.Grow(8), CrtSkin.Ink);
        DrawRect(s.Grow(8), CrtSkin.Crt1, false, 2f);
        for (int mhz = (int)RadioSet.Min; mhz <= (int)RadioSet.Max; mhz++)
        {
            float x = XOf(mhz);
            bool major = (mhz - 88) % 10 == 0, mid = (mhz - 88) % 5 == 0;
            DrawLine(new Vector2(x, s.Position.Y + 18), new Vector2(x, s.Position.Y + (major ? 46 : mid ? 38 : 30)), major ? lit : dim, major ? 2f : 1f);
            if (major) DrawString(mono, new Vector2(x - 10, s.Position.Y + 60), mhz.ToString(), HorizontalAlignment.Left, -1, 12, lit);
        }
        // carriers already in the dossier are pencilled onto the scale
        foreach (var hit in Radio.Log)
        {
            float x = XOf(hit.Freq);
            DrawColoredPolygon(new[] { new Vector2(x - 4, s.Position.Y + 2), new Vector2(x + 4, s.Position.Y + 2), new Vector2(x, s.Position.Y + 11) }, amber);
        }
        float nx = XOf(Radio.Frequency);
        DrawRect(new Rect2(nx - 7, s.Position.Y - 4, 14, s.Size.Y + 8), new Color(CrtSkin.BloodLit, on ? 0.16f : 0.05f));
        DrawLine(new Vector2(nx, s.Position.Y - 6), new Vector2(nx, s.End.Y + 6), on ? CrtSkin.BloodLit : CrtSkin.Steel3, 2f);

        // ---- tuning knob ----
        var k = new Vector2(Size.X / 2f, 196f);
        DrawCircle(k + new Vector2(0, 3), 34f, CrtSkin.Ink);
        DrawCircle(k, 32f, CrtSkin.Steel2);
        DrawArc(k, 31f, 0, Mathf.Tau, 40, CrtSkin.Steel4, 2f);
        DrawCircle(k, 22f, CrtSkin.Steel1);
        float turn = (Radio.Frequency - RadioSet.Min) * 1.9f;
        for (int i = 0; i < 12; i++)
        {
            var d = Vector2.FromAngle(turn + i * Mathf.Tau / 12f);
            DrawLine(k + d * 25f, k + d * 31f, CrtSkin.Steel0, 2f);
        }
        DrawLine(k, k + Vector2.FromAngle(turn - Mathf.Pi / 2f) * 20f, amber, 3f);
        DrawString(mono, k + new Vector2(-210, 6), "<< A   TUNE", HorizontalAlignment.Left, -1, 13, dim);
        DrawString(mono, k + new Vector2(118, 6), "TUNE   D >>", HorizontalAlignment.Left, -1, 13, dim);
        DrawString(mono, new Vector2(24, 226), $"ON FILE: {Radio.Log.Count}", HorizontalAlignment.Left, -1, 12, dim);
        string hint = "SHIFT = FINE   WHEEL = 0.1   DRAG THE SCALE";
        DrawString(mono, new Vector2(Size.X - 24 - mono.GetStringSize(hint, HorizontalAlignment.Left, -1, 12).X, 226), hint, HorizontalAlignment.Left, -1, 12, dim);
    }
}
