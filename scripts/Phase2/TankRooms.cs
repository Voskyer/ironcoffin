using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>Going through an opened door: looking at the room behind it, walking people in, and using what stands there.</summary>
public partial class TankScene
{
    /// <summary>What can be heard from the shell lift while its door is shut.</summary>
    public readonly HideoutNoise HideNoise = new();

    /// <summary>The seal is off. Join the room to the deck and go and look.</summary>
    void DoorOpened(string door)
    {
        Rooms.Join(Decks, Sim);
        Sfx?.Play("thud", -2f, 0.8f);
        SetDeck(Rooms.IndexOf(door));
    }

    /// <summary>The pointer is on the gap in the kerb, or on the lit bit of deck beyond it.</summary>
    public bool OnWayOut(Vector2 world)
    {
        if (!Rooms.Is(CurrentDeck)) return false;
        var step = Iso.ToCell(world) - Rooms.Plan(CurrentDeck).Exit;
        var way = RoomArt.WayOut(CurrentDeck);
        return step == Vector2I.Zero || step == way || step == way * 2;
    }

    /// <summary>Click on an open door: whoever is selected walks in, and the view goes with them.</summary>
    void GoIn(string door)
    {
        int room = Rooms.IndexOf(door);
        if (Selected != null && Planning) MoveTo(Selected, GridPos.Of(room, Rooms.Plan(room).Exit - RoomArt.WayOut(room)));
        SetDeck(room);
    }

    void ClickRoom(Vector2 world, Vector2I cell)
    {
        int room = CurrentDeck;
        if (OnWayOut(world))
        {
            if (Selected != null && Planning) MoveTo(Selected, GridPos.Of(Rooms.Main(room), Rooms.Front(room)));
            SetDeck(Rooms.Main(room));
            return;
        }
        if (Selected != null && Decks[room].Walkable(cell)) { MoveTo(Selected, GridPos.Of(room, cell)); return; }
        if (Rooms.Under(Sim, room, world) is not { } thing) return;
        if (Planning) Interrupt(Rooms.Card(Sim, room, thing)); else Refuse("There is time for that during planning.");
    }
}
