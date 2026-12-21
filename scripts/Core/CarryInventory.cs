using System.Collections.Generic;
using System.Linq;

namespace IronCoffin.Core;

/// <summary>The Commander's 6-slot carry bar. Small=1, Medium=2, Large=3 slots.</summary>
public sealed class CarryInventory
{
    public const int Capacity = 6;
    readonly List<ItemDef> _items = new();

    public IReadOnlyList<ItemDef> Items => _items;
    public int UsedSlots => _items.Sum(i => i.Slots);
    public int FreeSlots => Capacity - UsedSlots;
    public bool CanAdd(ItemDef item) => item.Slots <= FreeSlots;

    public bool TryAdd(ItemDef item)
    {
        if (!CanAdd(item)) return false;
        _items.Add(item);
        return true;
    }

    public List<ItemDef> TakeAll()
    {
        var all = new List<ItemDef>(_items);
        _items.Clear();
        return all;
    }

    /// <summary>Per-slot view for the HUD: the item occupying each of the 6 slots (null = empty).</summary>
    public ItemDef[] SlotView()
    {
        var view = new ItemDef[Capacity];
        int i = 0;
        foreach (var it in _items)
            for (int s = 0; s < it.Slots && i < Capacity; s++) view[i++] = it;
        return view;
    }
}
