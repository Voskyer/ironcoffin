using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>The rooms behind the sealed doors as places in the hull. Each is a plan of its own after the three decks (index 3 and up), shown one at a
/// time like any deck, and joined to its deck by the door once that is open. Words and prices are data/lore/rooms.json.</summary>
public static class Rooms
{
    /// <summary>The first plan that is a room and not a deck.</summary>
    public const int First = 3;
    static Dictionary<string, Dict> _words;
    static Dictionary<string, Dict> Words => _words ??= DataFile.List(Bulkheads.Dir, "rooms", Bulkheads.Errors).ToDictionary(r => Sv.S(r.entry, "id"), r => r.entry);

    public static bool Is(int deck) => deck >= First;
    public static RoomPlan Plan(int deck) => RoomPlans.All[deck - First];
    public static int IndexOf(string door) => First + System.Array.FindIndex(RoomPlans.All, r => r.Door == door);
    static (int deck, Vector2I cell, string id) Door(int room) => TankLayout.Doors.First(d => d.id == Plan(room).Door);

    /// <summary>The deck a plan belongs to: itself for the three decks, the deck its door is on for a room.</summary>
    public static int Main(int deck) => Is(deck) ? Door(deck).deck : deck;
    public static string Label(string door) => Sv.S(Words[door], "label");
    /// <summary>How a place is written on a card: DECK 2, or ROOM 2-B.</summary>
    public static string Where(int deck) => Is(deck) ? "ROOM " + Label(Plan(deck).Door).Split(' ')[0] : $"DECK {deck + 1}";
    public static string Short(int deck) => Is(deck) ? Label(Plan(deck).Door).Split(' ')[0] : $"D{deck + 1}";

    public static string Flag(string door) => "door_open_" + door;
    public static bool Open(TankSim s, string door) => s.Story.Has(Flag(door));
    public static bool Open(TankSim s, int room) => Open(s, Plan(room).Door);

    /// <summary>The floor cell in front of a door, on the deck side.</summary>
    public static Vector2I Front(int room)
    {
        var (deck, cell, _) = Door(room);
        var g = TankLayout.Plan[deck];
        return g.Walkable(cell + Vector2I.Right) ? cell + Vector2I.Right : cell + Vector2I.Down;
    }

    public static IEnumerable<DeckGrid> Build() => RoomPlans.All.Select(r => new DeckGrid(Label(r.Door), r.Rows) { Level = TankLayout.Doors.First(d => d.id == r.Door).deck });

    /// <summary>Join every open door to its room, and nothing else. Called whenever a door opens and when a save is loaded.</summary>
    public static void Join(IReadOnlyList<DeckGrid> decks, TankSim s)
    {
        foreach (var g in decks) g.Links.Clear();
        for (int i = First; i < decks.Count; i++)
        {
            if (!Open(s, i)) continue;
            var (inside, outside) = (GridPos.Of(i, Plan(i).Exit), GridPos.Of(Main(i), Front(i)));
            decks[i].Links[inside.Cell] = outside;
            decks[outside.Deck].Links[outside.Cell] = inside;
        }
    }

    // ---------- opening a door ----------
    /// <summary>Adds the way in to a sealed door's card. Until the campaign is far enough along, or the stores allow it, the card says what is missing.</summary>
    public static void AddOpening(GameEvent card, TankSim s, string door)
    {
        var w = Words[door];
        bool time = Conditions.All(Sv.Strings(w, "requires"), s), stores = Conditions.All(Sv.Strings(w, "needs"), s);
        card.Add(Sv.S(w, "open"), () =>
        {
            Effects.Apply(s, Sv.D(w, "opening"));
            s.Story.Flags.Add(Flag(door));
            s.DoorOpened?.Invoke(door);
            card.ShowOutcome = true;
            return s.Fill(Sv.S(w, "reveal"));
        }, !time ? Sv.S(w, "refuse") : !stores ? Sv.S(w, "lack") : Sv.S(w, "hint"), time && stores);
    }

    // ---------- what is inside ----------
    public static List<Dict> Features(int room) => DataFile.Objects(Words[Plan(room).Door], "features");
    static Vector2I Cell(Dict f) => new(f["at"].AsGodotArray()[0].AsInt32(), f["at"].AsGodotArray()[1].AsInt32());

    /// <summary>The thing standing on this cell, if it is worth a closer look. A big machine answers on all four of its cells.</summary>
    public static Dict At(int room, Vector2I cell) => Is(room)
        ? Features(room).FirstOrDefault(f => Cell(f) == cell || Plan(room).Rows[cell.Y.Clamp(0, Plan(room).Rows.Length - 1)] is { } row && cell.X >= 0 && cell.X < row.Length && row[cell.X] == 'O'
            && Cell(f) - cell is { X: 0 or 1, Y: 0 or 1 }) : null;

    /// <summary>The thing under a point of the screen: tall machines answer for their whole height.</summary>
    public static Dict Under(int room, Vector2 world) => !Is(room) ? null : At(room, Iso.ToCell(world)) ?? Features(room).Where(f =>
        {
            var size = Art.Tex(Plan(room).Props[Cell(f)]).GetSize();
            var p = world - Iso.ToScreen(Cell(f));
            return Mathf.Abs(p.X) < size.X * 0.45f && p.Y < 12f && p.Y > 26f - size.Y;
        }).OrderByDescending(f => Cell(f).X + Cell(f).Y).FirstOrDefault();

    static string Key(int room, Dict f) => Plan(room).Door + ":" + Sv.S(f, "id");
    public static bool Spent(TankSim s, int room, Dict f) => s.RoomUses.TryGetValue(Key(room, f), out int day) && (!Sv.B(f, "daily") || day == s.Day);

    public static GameEvent Card(TankSim s, int room, Dict f)
    {
        bool spent = Spent(s, room, f);
        var card = new GameEvent { Kind = "hatch", Title = Sv.S(f, "title"), Body = s.Fill(Sv.S(f, spent ? "again" : "text")), ShowOutcome = !spent };
        if (!spent) card.Add(Sv.S(f, "do"), () =>
        {
            s.RoomUses[Key(room, f)] = s.Day;
            Effects.Apply(s, Sv.D(f, "effects"));
            return s.Fill(Sv.S(f, "result"));
        }, Sv.S(f, "hint"));
        return card.Add("LEAVE IT", () => { card.ShowOutcome = false; return ""; });
    }

    static int Clamp(this int v, int low, int high) => Mathf.Clamp(v, low, high);
}
