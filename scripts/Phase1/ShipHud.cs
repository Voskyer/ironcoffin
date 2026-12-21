using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.UI;

namespace IronCoffin.Phase1;

/// <summary>Phase 1 HUD: countdown, red strobe, 6-slot carry bar, crew roll call, prompts.</summary>
public partial class ShipHud : CanvasLayer
{
    public ShipScene Ship;
    ColorRect _strobe;
    Label _timer, _prompt, _flash, _roll, _banked;
    readonly PanelContainer[] _slots = new PanelContainer[CarryInventory.Capacity];
    readonly Label[] _slotLabels = new Label[CarryInventory.Capacity];

    public override void _Ready()
    {
        var root = UiKit.FullRect(new Control());
        AddChild(root);
        _strobe = new ColorRect { Color = new Color(1f, 0f, 0f, 0f) };
        root.AddChild(UiKit.FullRect(_strobe));

        _timer = UiKit.Label("00:60", 56, UiKit.Alarm);
        _timer.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        _timer.HorizontalAlignment = HorizontalAlignment.Center;
        _timer.OffsetLeft = -90; _timer.OffsetRight = 90; _timer.OffsetTop = 8; _timer.OffsetBottom = 78;
        root.AddChild(_timer);

        var obj = UiKit.Panel(UiKit.Amber);
        obj.Position = new Vector2(12, 12);
        obj.AddChild(UiKit.Label("ORDERS: Grab supplies, bank them at the DROP HATCH (right).\n" +
                                 "Wake the crew with [E] - they run to the hatch themselves.\n" +
                                 "WASD/Arrows sprint  |  [E]/click grab or bark  |  [Enter] seal early", 13, UiKit.Amber));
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

        _flash = UiKit.Label("", 16, UiKit.Amber);
        _flash.HorizontalAlignment = HorizontalAlignment.Center;
        bottom.AddChild(_flash);
        _prompt = UiKit.Label("", 18, Colors.White);
        _prompt.HorizontalAlignment = HorizontalAlignment.Center;
        bottom.AddChild(_prompt);

        var bar = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
        bar.AddThemeConstantOverride("separation", 4);
        bottom.AddChild(bar);
        for (int i = 0; i < _slots.Length; i++)
        {
            var p = UiKit.Panel(UiKit.PhosphorDim, 2);
            p.CustomMinimumSize = new Vector2(104, 52);
            _slotLabels[i] = UiKit.Label("", 11);
            _slotLabels[i].HorizontalAlignment = HorizontalAlignment.Center;
            _slotLabels[i].VerticalAlignment = VerticalAlignment.Center;
            _slotLabels[i].AutowrapMode = TextServer.AutowrapMode.WordSmart;
            p.AddChild(_slotLabels[i]);
            bar.AddChild(p);
            _slots[i] = p;
        }
    }

    public override void _Process(double delta)
    {
        if (Ship == null) return;
        int secs = Mathf.CeilToInt(Ship.TimeLeft);
        _timer.Text = $"00:{secs:00}";
        bool blink = Ship.TimeLeft < 10f && Mathf.PosMod(Ship.TimeLeft, 0.5f) < 0.25f;
        _timer.AddThemeColorOverride("font_color", blink ? Colors.White : UiKit.Alarm);
        _strobe.Color = new Color(0.9f, 0.05f, 0.02f, 0.28f * Ship.Strobe);

        _prompt.Text = Ship.Prompt;
        _flash.Text = Ship.FlashTime > 0 ? Ship.Flash : "";

        var view = Ship.Carry.SlotView();
        for (int i = 0; i < view.Length; i++)
        {
            var it = view[i];
            bool first = it != null && (i == 0 || view[i - 1] != it || StartsNew(view, i));
            _slotLabels[i].Text = it == null ? $"[{i + 1}]" : first ? it.Def().ToUpper() : "...";
            var col = it?.Color ?? new Color(0.06f, 0.09f, 0.07f);
            _slots[i].AddThemeStyleboxOverride("panel",
                UiKit.Box(it == null ? new Color(0.05f, 0.07f, 0.06f, 0.9f) : col.Darkened(0.45f), it == null ? UiKit.PhosphorDim : col, 2, 2));
        }

        var st = Ship.State;
        _roll.Text = "CREW ROLL CALL\n" + string.Join("\n", st.Crew.Select(c => $"{c.Name,-15} {c.StatusLabel}"));
        _banked.Text = $"BANKED AT HATCH  [{Ship.Carry.UsedSlots}/{CarryInventory.Capacity} carried]\n" +
                       (st.Banked.Count == 0 ? "  (nothing yet)" :
                           string.Join("\n", st.Banked.Select(kv => $"  {Items.Get(kv.Key).Name} x{kv.Value}")));
    }

    // Two identical items side by side: a new copy starts every Slots cells.
    static bool StartsNew(ItemDef[] view, int i)
    {
        int run = 0;
        for (int j = i - 1; j >= 0 && view[j] == view[i]; j--) run++;
        return run % view[i].Slots == 0;
    }
}

static class ItemDefText
{
    public static string Def(this ItemDef d) => $"{d.Name}\n({d.Slots})";
}
