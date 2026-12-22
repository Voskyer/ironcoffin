using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.UI;

namespace IronCoffin.Phase1;

/// <summary>Phase 1 HUD: countdown, the slow alarm light, 6-slot carry bar, crew roll call, prompts.</summary>
public partial class ShipHud : CanvasLayer
{
    public ShipScene Ship;
    TextureRect _glow;
    UiRoot _root;
    Label _timer, _prompt, _flash, _roll, _banked;
    CarryBar _bar;

    public override void _Ready()
    {
        var root = _root = new UiRoot();
        AddChild(root);
        root.AddChild(_glow = UiKit.FullRect(AlertGlow.Vignette()));

        _timer = UiKit.Title("01:30", 48, UiKit.Alarm);
        _timer.AddThemeColorOverride("font_outline_color", CrtSkin.Ink);
        _timer.AddThemeConstantOverride("outline_size", 8);
        _timer.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        _timer.HorizontalAlignment = HorizontalAlignment.Center;
        _timer.OffsetLeft = -130; _timer.OffsetRight = 130; _timer.OffsetTop = 8; _timer.OffsetBottom = 78;
        root.AddChild(_timer);

        var obj = UiKit.Panel(UiKit.Amber);
        obj.Position = new Vector2(12, 12);
        obj.AddChild(UiKit.Label("ORDERS: Grab supplies, bank them at the DROP HATCH (right).\n" +
                                 "Wake the crew with [E] - they run to the hatch themselves.\n" +
                                 "WASD/Arrows sprint  |  [E]/click grab or bark  |  [Enter] seal early  |  [Esc] pause", 13, UiKit.Amber));
        root.AddChild(obj);

        var rollPanel = UiKit.Panel();
        rollPanel.Position = new Vector2(12, 110);
        _roll = UiKit.Label("", 13);
        rollPanel.AddChild(_roll);
        root.AddChild(rollPanel);

        var bankPanel = UiKit.Panel();
        bankPanel.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        bankPanel.OffsetLeft = -300; bankPanel.OffsetRight = -12; bankPanel.OffsetTop = 12;
        bankPanel.GrowHorizontal = Control.GrowDirection.Begin;
        _banked = UiKit.Label("", 13);
        bankPanel.AddChild(_banked);
        root.AddChild(bankPanel);

        // bottom: prompt + 6-slot bar
        var bottom = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        bottom.SetAnchorsPreset(Control.LayoutPreset.CenterBottom);
        bottom.GrowHorizontal = Control.GrowDirection.Both;
        bottom.GrowVertical = Control.GrowDirection.Begin;
        bottom.Alignment = BoxContainer.AlignmentMode.End;
        bottom.OffsetLeft = -330; bottom.OffsetRight = 330; bottom.OffsetTop = -140; bottom.OffsetBottom = -12;
        root.AddChild(bottom);

        _flash = UiKit.Label("", 16, UiKit.Amber, outline: 4);
        _flash.HorizontalAlignment = HorizontalAlignment.Center;
        bottom.AddChild(_flash);
        _prompt = UiKit.Label("", 18, Colors.White, outline: 4);
        _prompt.HorizontalAlignment = HorizontalAlignment.Center;
        bottom.AddChild(_prompt);

        bottom.AddChild(_bar = new CarryBar());
    }

    public override void _Process(double delta)
    {
        if (Ship == null) return;
        _root.Visible = Ship.Opening == null; // the cold open has the screen to itself
        if (!_root.Visible) return;
        int secs = Mathf.CeilToInt(Ship.TimeLeft);
        _timer.Text = $"{secs / 60:00}:{secs % 60:00}";
        // the last ten seconds: the figures go pale and stay pale
        _timer.AddThemeColorOverride("font_color", UiKit.Alarm.Lerp(new Color("cdbf9c"), Mathf.Clamp((10f - Ship.TimeLeft) / 3f, 0f, 1f)));
        _glow.Modulate = AlertGlow.Edge(Ship.Glow);

        _prompt.Text = Ship.Prompt;
        _flash.Text = Ship.FlashTime > 0 ? Ship.Flash : "";

        _bar.Show(Ship.Carry);

        var st = Ship.State;
        _roll.Text = "CREW ROLL CALL\n" + string.Join("\n", st.Crew.Select(c => $"{c.Name,-15} {c.StatusLabel}"));
        _banked.Text = $"BANKED AT HATCH  [{Ship.Carry.UsedSlots}/{CarryInventory.Capacity} carried]\n" +
                       (st.Banked.Count == 0 ? "  (nothing yet)" :
                           string.Join("\n", st.Banked.Select(kv => $"  {Items.Get(kv.Key).Name} x{kv.Value}")));
    }
}
