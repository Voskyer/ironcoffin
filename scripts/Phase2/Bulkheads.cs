using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>A sealed bulkhead door. It stands in a wall, so it is wall: nobody can path through it until it has been opened (DoorQuests.cs).</summary>
public sealed class Bulkhead
{
    public string Id, Look, Tag, Name, Text, Listen, Inspect, Leave, Note, Claim;
    public int Deck;
    public Vector2I Cell;
    /// <summary>What the lamp over the door says.</summary>
    public Color Lamp => Look switch { "door_flooded" => new Color(0.95f, 0.65f, 0.2f), "door_chained" => new Color(0.6f, 0.6f, 0.5f), "door_locked" => new Color(0.95f, 0.65f, 0.2f), _ => new Color(1f, 0.3f, 0.25f) };
}

/// <summary>The sealed doors of the hull. Where they are is TankLayout.Doors; what they look like and say is data/lore/doors.json.</summary>
public static class Bulkheads
{
    public const string Dir = "res://data/lore/";
    static List<Bulkhead> _all;
    public static readonly List<string> Errors = new();
    public static List<Bulkhead> All => _all ??= Load();

    static List<Bulkhead> Load()
    {
        var words = DataFile.List(Dir, "doors", Errors).ToDictionary(d => Sv.S(d.entry, "id"), d => d.entry);
        return TankLayout.Doors.Where(d => words.ContainsKey(d.id)).Select(d =>
        {
            var w = words[d.id];
            return new Bulkhead
            {
                Id = d.id, Deck = d.deck, Cell = d.cell, Look = Sv.S(w, "look"), Tag = Sv.S(w, "tag"), Name = Sv.S(w, "name"), Text = Sv.S(w, "text"),
                Listen = Sv.S(w, "listen"), Inspect = Sv.S(w, "inspect"), Leave = Sv.S(w, "leave"), Claim = Sv.S(w, "claim"), Note = Sv.S(w, "note"),
            };
        }).ToList();
    }

    public static Bulkhead At(int deck, Vector2I cell) => All.FirstOrDefault(d => d.Deck == deck && d.Cell == cell);

    /// <summary>The door under a point of the screen: the whole face counts, not just the cell it stands on.</summary>
    public static Bulkhead Under(int deck, Vector2 world) => All.Where(d => d.Deck == deck)
        .FirstOrDefault(d => { var p = world - Iso.ToScreen(d.Cell); return Mathf.Abs(p.X) <= 30f && p.Y is <= 10f and >= -64f; });

    /// <summary>Walk up to it. Reading the plate is free; putting an ear to it files a page in the dossier.</summary>
    public static GameEvent Card(TankSim s, Bulkhead d) => new GameEvent { Kind = "hatch", Title = d.Name, Body = s.Fill(d.Text) }
        .Add(d.Inspect, () =>
        {
            s.Story.Flags.Add("listened_" + d.Id); // the drawing of the hull is doubted here (FloorLog)
            string heard = s.Fill(d.Id == Hideout.Door ? Hideout.Listen(s) ?? d.Listen : d.Listen);
            s.Story.File(new Record { Kind = "LOG", Id = "door_" + d.Id, Source = $"DECK {d.Deck + 1}, {d.Tag}", Title = d.Name, Text = heard, Claim = s.Fill(d.Claim), Note = s.Fill(d.Note), Day = s.Day });
            return heard;
        }, "Filed in the dossier.")
        .Opening(s, d.Id).Add(d.Leave, () => "", "");

    static GameEvent Opening(this GameEvent card, TankSim s, string id) { DoorQuests.AddTo(card, s, id); return card; }
}
