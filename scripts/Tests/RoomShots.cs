using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;

namespace IronCoffin.Tests;

/// <summary>`--rooms-only`: every room behind a sealed door, whole and with the panels off, then the same thing the way it is played:
/// the door's card, the open door on the deck, one room with the panels on and one thing in it looked at.</summary>
public static class RoomShots
{
    public static async Task Run(TankScene t, Func<string, Task> shot)
    {
        var s = t.Sim;
        void Wait(int frames) { for (int i = 0; i < frames; i++) t.Tick(1.0 / 30.0); }
        t.CloseFile();
        t.CareOpen = false;
        t.Guide.Shut(s);
        t.Select(null);
        foreach (string done in new[] { "m1", "m2", "m3", "m4" }) if (!s.March.Done.Contains(done)) s.March.Done.Add(done);
        s.SpareParts = 9f;

        var door = Bulkheads.All.First(d => d.Id == "2b");
        t.SetDeck(door.Deck);
        t.View.Frame(t.Decks[door.Deck], false, recentre: true);
        t.Click(Iso.ToScreen(door.Cell) + new Vector2(0, -30));
        await shot("room_card_before");
        t.Cycle.Choose(1);
        await shot("room_card_opened");
        while (t.Cycle.Phase == DayPhase.Event) t.Cycle.Choose(0);
        t.SetDeck(door.Deck);
        await shot("room_door_open_deck2");

        foreach (var d in TankLayout.Doors) s.Story.Flags.Add(Rooms.Flag(d.id));
        Rooms.Join(t.Decks, s);
        var people = t.Crew.Where(c => c.IsHuman && !c.IsDead).ToList();
        Input.WarpMouse(new Vector2(4, 4));
        int turn = 0;
        foreach (var plan in RoomPlans.All)
        {
            int room = Rooms.IndexOf(plan.Door);
            // two people in each, so that the size of things can be read
            foreach (var at in InspectSpots.On(room).Where((_, i) => i % 5 == 2).Take(2))
            {
                var c = people[turn++ % people.Count];
                c.PlaceAt(room, at.At.Cell);
                c.AssignedStation = null; c.Post = null;
                c.Checking = (CrewAction.OperateStation, at.Look);
            }
            t.SetDeck(room);
            t.View.Frame(t.Decks[room], false, recentre: true);
            var up = t.FindChildren("*", "CanvasLayer", true, false).OfType<CanvasLayer>().Where(l => l.Visible).ToList();
            foreach (var l in up) l.Visible = false;
            var zoom = t.View.Node.Zoom;
            t.View.Node.Zoom = Vector2.One * (plan.Rows[0].Length >= 12 ? 1.75f : 2f);
            t.View.Node.Position += new Vector2(0, -22);
            t.Animate(0.4f);
            await shot($"room_{plan.Door}");
            t.View.Node.Zoom = zoom;
            foreach (var l in up) l.Visible = true;
        }

        t.SetDeck(Rooms.IndexOf("3a"));
        t.View.Frame(t.Decks[t.CurrentDeck], false, recentre: true);
        await shot("room_in_play");
        t.Click(Iso.ToScreen(new Vector2I(1, 6)) + new Vector2(0, -20));
        await shot("room_look");
        t.Cycle.Choose(0);
        await shot("room_look_after");
        while (t.Cycle.Phase == DayPhase.Event) t.Cycle.Choose(0);
        Wait(5);
    }
}
