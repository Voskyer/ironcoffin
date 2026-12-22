using Godot;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>The sign that says why nothing moves: up for as long as Silent Running is what keeps the hull standing, with the way out of it.
/// It sits over the crew strip and never blinks (alarm light breathes, lock 25).</summary>
public partial class SilentBanner : PanelContainer
{
    public TankScene Tank;
    Label _why;
    public string Text => _why.Text;

    /// <summary>What the sign has to explain, or "" when Silent Running is not what holds her.</summary>
    public static string Reason(TankSim s, bool planning) => !HullMotion.HeldSilent(s) ? ""
        : (s.OnRange ? "The guns have no power: the test waits until it is lifted." : "The legs have no power: she walks no further until it is lifted.")
          + (planning ? "  [SPACE] RESTORES POWER" : "  Power can be restored when this day's watches are done.");

    public override void _Ready()
    {
        AddThemeStyleboxOverride("panel", UiKit.Panel(UiKit.Alarm, 6).GetThemeStylebox("panel"));
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.CenterBottom);
        GrowHorizontal = GrowDirection.Both;
        GrowVertical = GrowDirection.Begin;
        OffsetLeft = OffsetRight = 0;
        OffsetTop = OffsetBottom = -198;
        var v = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        v.AddThemeConstantOverride("separation", 2);
        AddChild(v);
        var head = UiKit.Label("SILENT RUNNING: HULL HELD STILL", 18, UiKit.Alarm);
        _why = UiKit.Label("", 13, UiKit.Amber);
        foreach (var l in new[] { head, _why }) { l.HorizontalAlignment = HorizontalAlignment.Center; v.AddChild(l); }
        Visible = false;
    }

    public void Refresh()
    {
        string why = Tank.Cycle.Phase is DayPhase.Planning or DayPhase.Resolving or DayPhase.Event or DayPhase.Action ? Reason(Tank.Sim, Tank.Cycle.AtInstruments) : "";
        Visible = why != "";
        if (why == _why.Text || why == "") return;
        _why.Text = why;
        ResetSize();
    }
}
