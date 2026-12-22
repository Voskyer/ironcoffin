using Godot;
using IronCoffin.Core;

namespace IronCoffin.UI;

/// <summary>The Commander's six slots along the bottom of the screen: the scramble on the ship and the Small Mercy use the same bar.</summary>
public partial class CarryBar : HBoxContainer
{
    readonly PanelContainer[] _slots = new PanelContainer[CarryInventory.Capacity];
    readonly Label[] _labels = new Label[CarryInventory.Capacity];

    public override void _Ready()
    {
        Alignment = AlignmentMode.Center;
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeConstantOverride("separation", 4);
        for (int i = 0; i < _slots.Length; i++)
        {
            var p = UiKit.Card(UiKit.PhosphorDim, 2);
            p.CustomMinimumSize = new Vector2(104, 52);
            _labels[i] = UiKit.Label("", 11);
            _labels[i].HorizontalAlignment = HorizontalAlignment.Center;
            _labels[i].VerticalAlignment = VerticalAlignment.Center;
            _labels[i].AutowrapMode = TextServer.AutowrapMode.WordSmart;
            p.AddChild(_labels[i]);
            AddChild(p);
            _slots[i] = p;
        }
    }

    /// <summary>`full` is written across all six when both arms are taken by something that is not an item.</summary>
    public void Show(CarryInventory carry, string full = "")
    {
        var view = carry.SlotView();
        for (int i = 0; i < view.Length; i++)
        {
            var it = view[i];
            bool first = it != null && (i == 0 || view[i - 1] != it || StartsNew(view, i));
            _labels[i].Text = full != "" ? full : it == null ? $"[{i + 1}]" : first ? $"{it.Name}\n({it.Slots})".ToUpper() : "...";
            var col = full != "" ? CrtSkin.Blood2 : it?.Color ?? CrtSkin.Crt1;
            _slots[i].AddThemeStyleboxOverride("panel", CrtSkin.Card(col, 2, it == null ? CrtSkin.Glass : new Color(col.Darkened(0.6f), 0.96f)));
        }
    }

    // Two identical items side by side: a new copy starts every Slots cells.
    static bool StartsNew(ItemDef[] view, int i)
    {
        int run = 0;
        for (int j = i - 1; j >= 0 && view[j] == view[i]; j--) run++;
        return run % view[i].Slots == 0;
    }
}
