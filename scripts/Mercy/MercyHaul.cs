using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Mercy;

public sealed class MercyLoot
{
    public ItemDef Def;
    public Vector2I Cell;
}

/// <summary>The other half of the 90 seconds: her stores. The same six slots as the scramble on the ship, and only what has been taken through
/// OUR HATCH counts. A full load is slow, and the captain takes both arms.</summary>
public sealed partial class MercyRun
{
    /// <summary>How much slower each filled slot makes the Commander: six of them take nearly half.</summary>
    public const float SlotDrag = 0.08f;

    public readonly CarryInventory Carry = new();
    public readonly List<MercyLoot> Loot = new();
    /// <summary>The thing that a press of [E] would pick up here.</summary>
    public MercyLoot NearLoot { get; private set; }
    /// <summary>Books go inside the coat: no slot, but they still have to get to the hatch.</summary>
    public readonly HashSet<string> Coat = new();
    bool _held;

    void LookForLoot()
    {
        NearLoot = Carried != null ? null : Loot.Where(l => (l.Cell.Y > MercyPlan.Bulkhead || DoorOpen) && Cmdr.Pos.DistanceTo(l.Cell) < Reach).OrderBy(l => Cmdr.Pos.DistanceTo(l.Cell)).FirstOrDefault();
        if (NearLoot == null) return;
        float d = Cmdr.Pos.DistanceTo(NearLoot.Cell);
        if (Near != null && Cmdr.Pos.DistanceTo(Near.Cell) <= d || NearDoor && Cmdr.Pos.DistanceTo(MercyPlan.Door) <= d) NearLoot = null;
        else { Near = null; NearDoor = false; }
    }

    /// <summary>A press of [E], or a click: into a free slot.</summary>
    public bool Take(MercyLoot it)
    {
        if (!Started || Done || Carried != null || !Loot.Contains(it) || Cmdr.Pos.DistanceTo(it.Cell) >= Reach) return false;
        if (!Carry.TryAdd(it.Def))
        {
            Said?.Invoke($"NO ROOM: {it.Def.Name.ToUpper()} NEEDS {it.Def.Slots} SLOTS ({Carry.FreeSlots} FREE). [Q] PUTS DOWN WHAT YOU HAVE.");
            Heard?.Invoke("denied", 0f, 1f);
            return false;
        }
        Loot.Remove(it);
        Heard?.Invoke("pickup", 0f, 1f);
        return true;
    }

    /// <summary>[Q], or the captain needs both arms: everything goes on the floor here, and can be picked up again.</summary>
    public bool PutDown()
    {
        if (Done || Carry.UsedSlots == 0) return false;
        foreach (var item in Carry.TakeAll()) Loot.Add(new MercyLoot { Def = item, Cell = Cmdr.Cell });
        Heard?.Invoke("pickup", -4f, 0.7f);
        return true;
    }

    void Bank()
    {
        if (!InHatch(Cmdr.Pos)) return;
        if (Carry.UsedSlots > 0)
        {
            var items = Carry.TakeAll();
            Result.Loot.AddRange(items.Select(i => i.Id));
            Said?.Invoke($"THROUGH THE HATCH: {string.Join(", ", items.Select(i => i.Name.ToUpper()))}.");
            Heard?.Invoke("bank", 0f, 1f);
        }
        Result.Log |= Coat.Contains("log");
        Result.Ledger |= Coat.Contains("ledger");
        Coat.Clear();
    }
}
