using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;

namespace IronCoffin.Tests;

/// <summary>`--work-only`: the trades at work (v0.24), each caught in the act, close up.</summary>
public static class WorkShots
{
    public static async Task Run(TankScene t, Func<string, Task> shot)
    {
        var s = t.Sim;
        s.ContactChance = 0f; s.Shells = 4f;
        t.Cycle.StoryChance = 0f;
        if (t.Aegis.AwaitingReply) t.Aegis.Answer(OrderReply.Obey);
        t.Cycle.CloseTerminal();
        while (t.Cycle.Briefing.Current is { } line) t.Cycle.Briefing.Answer(line, 0);
        t.Cycle.EndBriefing();
        t.CareOpen = false;
        CrewMember Who(string id) => t.Crew.First(c => c.Id == id);
        async Task Catch(string id, CrewAction act, float into, string name, Func<CrewMember, bool> also = null)
        {
            var c = Who(id);
            for (int i = 0; i < 240 * 30 && !(c.Anim.Action == act && c.Anim.Clock > into && also?.Invoke(c) != false); i++) t.Tick(1.0 / 30.0);
            if (c.Anim.Action != act) GD.Print($"never caught {id} at {act}");
            t.SetDeck(c.Deck);
            float zoom = t.View.Node.Zoom.X;
            t.View.Node.Position = Iso.ToScreen(c.Pos) + new Vector2(0, -20);
            t.View.Node.Zoom = Vector2.One * 3f;
            Input.WarpMouse(Vector2.One); // no callout over the picture
            await shot(name);
            t.View.Node.Zoom = Vector2.One * zoom;
        }
        foreach (bool uniform in new[] { false, true })
        {
            foreach (var c in t.Crew.Where(c => c.IsHuman)) c.Uniform = uniform;
            string u = uniform ? "_uniform" : "";
            t.SetZone(Who("volkova"), Zone.Command);
            t.SetZone(Who("brandt"), Zone.Command);
            await Catch("brandt", CrewAction.Carry, 0.4f, "work_carry_brandt" + u);
            await Catch("brandt", CrewAction.Load, 1.4f, "work_load_brandt" + u);
            await Catch("volkova", CrewAction.Carry, 0.6f, "work_carry_volkova" + u);
            await Catch("volkova", CrewAction.Load, 1.6f, "work_load_volkova" + u);
            await Catch("pereira", CrewAction.Cook, 1f, "work_cook" + u);
            await Catch("pereira", CrewAction.Chop, 1f, "work_chop" + u);
            await Catch("tanaka", CrewAction.Treat, 1f, "work_dressings" + u);
        }
        var bay = t.StationById("medbay");
        var hurt = Who("kessler");
        for (int i = 0; i < 3000 && !(Who("tanaka").Checking is { Act: CrewAction.Treat, Look: Facing.NW }); i++)
        {
            hurt.AssignedStation = null; hurt.Post = null; hurt.Zone = Zone.OffDuty; hurt.Activity = Activity.Treatment;
            hurt.PlaceAt(bay.Deck, bay.Access[1]);
            t.Tick(1.0 / 30.0);
        }
        await Catch("tanaka", CrewAction.Treat, 1f, "work_patient");
        hurt.Activity = Activity.Idle;
        t.SetZone(Who("volkova"), Zone.Habitat); t.SetZone(Who("brandt"), Zone.Habitat);
        var okafor = Who("okafor");
        t.Assign(okafor, t.StationById("cannon"));
        await Catch("okafor", CrewAction.Carry, 0.5f, "work_carry_anybody");
        await Catch("okafor", CrewAction.Load, 0.4f, "work_load_anybody");
    }
}
