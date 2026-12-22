using System.Collections.Generic;
using Godot;

namespace IronCoffin.Core;

public enum ItemSize { Small = 1, Medium = 2, Large = 3 }

public sealed record ItemDef(string Id, string Name, ItemSize Size, Color Color)
{
    public int Slots => (int)Size;
    /// <summary>The pickup lying on the ship deck.</summary>
    public string Sprite => "items/" + Id;
}

public static class Items
{
    static readonly Color Food = new(0.78f, 0.62f, 0.32f);
    static readonly Color Med = new(0.80f, 0.30f, 0.28f);
    static readonly Color Gun = new(0.45f, 0.50f, 0.36f);
    static readonly Color Tech = new(0.35f, 0.62f, 0.68f);
    static readonly Color Fun = new(0.70f, 0.45f, 0.75f);

    public static readonly Dictionary<string, ItemDef> All = new()
    {
        // Small (1 slot)
        ["ration"] = new("ration", "Ration Tin", ItemSize.Small, Food),
        ["water"] = new("water", "Water Flask", ItemSize.Small, new Color(0.4f, 0.6f, 0.85f)),
        ["medstrip"] = new("medstrip", "Medkit Strip", ItemSize.Small, Med),
        ["ammo"] = new("ammo", "Ammo Clip", ItemSize.Small, Gun),
        ["tape"] = new("tape", "Entertainment Tape", ItemSize.Small, Fun),
        // Medium (2 slots)
        ["rifle"] = new("rifle", "Rifle", ItemSize.Medium, Gun),
        ["coolant"] = new("coolant", "Coolant Canister", ItemSize.Medium, Tech),
        ["pucks"] = new("pucks", "Replicator Puck Bundle", ItemSize.Medium, Food),
        ["battery"] = new("battery", "S-Cell Battery", ItemSize.Medium, new Color(0.85f, 0.75f, 0.25f)),
        // aboard the Small Mercy only
        ["fuel"] = new("fuel", "Cutting Fuel", ItemSize.Medium, new Color(0.75f, 0.42f, 0.2f)),
        ["spares"] = new("spares", "Tray of Spares", ItemSize.Medium, Tech),
        // Large (3 slots)
        ["puckcrate"] = new("puckcrate", "Bulk Puck Crate", ItemSize.Large, Food),
        ["shells"] = new("shells", "Heavy Cannon Shell Box", ItemSize.Large, Gun),
        ["traumakit"] = new("traumakit", "Trauma Kit", ItemSize.Large, Med),
        ["radarcoil"] = new("radarcoil", "Radar Coil", ItemSize.Large, Tech),
    };

    public static ItemDef Get(string id) => All[id];
}
