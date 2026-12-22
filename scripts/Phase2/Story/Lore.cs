using System.Collections.Generic;
using System.Linq;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>What the crew know about their own machine and the world it walks in: the hull's name and class, and the pages of the
/// codex (the five Titan tiers, ORTHO, the builder's plate). All of it is written in res://data/lore/codex.json.</summary>
public static class Lore
{
    public const string Dir = "res://data/lore/";
    public static readonly List<string> Errors = new();
    static Dict _hull;
    static List<Record> _pages;

    static Dict HullData => _hull ??= DataFile.Files(Dir, Errors).Select(f => f.root).FirstOrDefault(r => r.ContainsKey("hull")) is { } root ? Sv.D(root, "hull") : new Dict();

    /// <summary>A line about the player's hull: name, class, designation, tier, authority, menu, terminal, ticker, welcome, lost, boarding, left_behind.</summary>
    public static string Hull(string key) => Sv.S(HullData, key);
    /// <summary>The name on the HUD, the terminal and every dossier.</summary>
    public static string Designation => Hull("designation");
    public static string Tier => Hull("tier");
    public static string Authority => Hull("authority");

    /// <summary>The codex, in the order it is written. Kind is always CODEX; pages are never saved, since they never change.</summary>
    public static List<Record> Pages => _pages ??= DataFile.List(Dir, "codex", Errors).Select(p => new Record
    {
        Kind = "CODEX", Id = Sv.S(p.entry, "id"), Title = Sv.S(p.entry, "title"), Source = Sv.S(p.entry, "source"), Text = Sv.S(p.entry, "text"), Note = Sv.S(p.entry, "note"),
    }).ToList();
}
