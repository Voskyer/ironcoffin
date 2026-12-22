using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;

namespace IronCoffin.Tests;

/// <summary>The gunnery station (v0.19): a stop with nobody about, the range before and after the ping and the mark, the shot, a contact on the
/// road, an ambush, and what the scope shows of each kind of country.</summary>
public static class GunneryShots
{
    static void Pass(TankScene t, float seconds) { for (int i = 0; i < seconds * 30; i++) t.Tick(1.0 / 30.0); }

    /// <summary>`--gunnery-only`: Mission 1 from the map to the range, then the rest.</summary>
    public static async Task Run(TankScene t, Func<string, Task> shot)
    {
        var s = t.Sim;
        t.Opening.Skip(); t.Opening.Skip();
        t.TakeRoad(true);
        t.CommitRoad();
        t.Guide.Shut(s);
        t.Cycle.WatchDelay = 0.05f;
        t.EndDay();
        int halts = 0;
        for (int i = 0; i < 9000 && !(t.Cycle.Phase == DayPhase.Action && s.OnRange); i++)
        {
            t.Tick(1.0 / 30.0);
            if (t.Cycle.Phase == DayPhase.Event) t.Cycle.Choose(t.Cycle.Current.Options.FindLastIndex(o => o.Enabled));
            else if (t.Cycle.Phase == DayPhase.Action && !s.OnRange)
            {
                halts++;
                if (!t.ScopeOpen) t.ToggleScope();
                t.PingRadar();
                if (t.Scope.Visible().FirstOrDefault() is { } f) t.Scope.Point(f.Bearing);
                for (int k = 0; k < 45; k++) t.Scope.Tick(1f / 30f);
                await shot($"gun_stop_{halts}");
                t.CarryOn();
            }
        }
        await Range(t, shot);
        s.March.Done.Add("live_fire"); // the rest is about contacts, which Mission 1 never has
        await Country(t, shot);
        await Contact(t, shot);
        await Ambush(t, shot);
    }

    /// <summary>The same target three times: into the dark, pinged, pinged and marked.</summary>
    public static async Task Range(TankScene t, Func<string, Task> shot)
    {
        var s = t.Sim;
        if (!t.ScopeOpen) t.ToggleScope();
        t.Scope.Point(s.Sights.Now.Bearing + 40f);
        await shot("gun_1_blind");
        t.PingRadar(); Pass(t, 0.5f);
        await shot("gun_2_radar");
        t.Scope.Point(s.Sights.Now.Bearing);
        for (int k = 0; k < 90; k++) t.Scope.Tick(1f / 30f);
        t.Scope.Mark();
        await shot("gun_3_marked");
    }

    static async Task Country(TankScene t, Func<string, Task> shot)
    {
        var s = t.Sim;
        foreach (string vista in Outside.All.OrderBy(v => v, StringComparer.Ordinal))
        {
            s.March.Vista = vista;
            if (!t.ScopeOpen) t.ToggleScope();
            // where the ground stands highest, there is most to see
            t.Scope.Point(Enumerable.Range(0, 24).Select(i => i * 15f).MaxBy(b => Enumerable.Range(-6, 13).Sum(k => Outside.Height(vista, b + k * 3f) is > 0.05f and < 0.95f ? 1f : 0f)));
            await shot("gun_country_" + vista);
        }
        s.March.Vista = "";
    }

    static async Task Contact(TankScene t, Func<string, Task> shot)
    {
        var s = t.Sim;
        s.March.OnTarget = false;
        foreach (string kind in Threat.Kinds)
        {
            s.Threat.Active = true; s.Threat.Kind = kind; s.Threat.Distance = 44f; s.Threat.Bearing = 118f; s.Threat.Scene = "";
            s.Sights.Moved(false);
            if (!t.ScopeOpen) t.ToggleScope();
            t.PingRadar();
            t.Scope.Point(118f);
            for (int k = 0; k < 90; k++) t.Scope.Tick(1f / 30f);
            t.Scope.Mark();
            await shot("gun_contact_" + kind.ToLowerInvariant().Replace(' ', '_'));
        }
        s.Threat.Active = false;
        s.Sights.Moved(false);
    }

    public static async Task Ambush(TankScene t, Func<string, Task> shot)
    {
        var s = t.Sim;
        if (t.ScopeOpen) t.CloseScope();
        s.Shells = 6f; s.Ammo = 9f;
        foreach (string id in new[] { "siege_walker_wall", "boarders" })
        {
            if (!t.Cycle.AtInstruments) return;
            t.Cycle.Interrupt(s.EncounterCard(RouteData.Encounters.First(e => e.Id == id)));
            await shot("gun_ambush_" + id);
            t.Cycle.Choose(t.Cycle.Current.Options.FindIndex(o => o.Enabled));
            await shot("gun_after_" + id);
            while (t.Cycle.Phase == DayPhase.Event) t.Cycle.Choose(t.Cycle.Current.Options.FindIndex(o => o.Enabled));
        }
    }
}
