using System;
using System.Linq;
using System.Threading.Tasks;
using IronCoffin.Core;
using IronCoffin.Phase2;

namespace IronCoffin.Tests;

/// <summary>The crew-pose part of the screenshot walk: a full crew staged through the real routine (posts, table, bunks, shower, cot).</summary>
public static class LivingShots
{
    public static async Task Run(TankScene t, Func<string, Task> shot)
    {
        void Pass(float seconds) { for (int i = 0; i < seconds * 30; i++) t.Tick(1.0 / 30.0); }
        var hale = t.Crew.First(c => c.IsCommander);
        t.CareOpen = false;
        t.Select(null);
        var humans = t.Crew.Where(c => c.IsHuman).ToList();
        // the Commander at each kind of console
        foreach (var id in new[] { "radar", "scope", "terminal", "reactor", "coolant", "replicator", "medbay" })
        {
            t.Assign(hale, t.StationById(id));
            Pass(24f);
            t.SetDeck(t.StationById(id).Deck);
            await shot("pose_hale_" + id);
        }
        foreach (var (who, what) in new[] { ("washroom", "shower"), ("bunks", "bunk"), ("dining", "table") })
        {
            t.Assign(hale, t.StationById(who));
            Pass(24f);
            t.SetDeck(1);
            await shot("pose_hale_" + what);
        }
        // battle stations: chairs at the consoles, crews on the guns, then the weapons below
        void Post(int deck, params string[] posts)
        {
            foreach (var h in humans) { h.Forced = null; h.AssignedStation = null; h.Post = null; h.OnStation = false; }
            for (int i = 0; i < posts.Length && i < humans.Count; i++) t.Assign(humans[i], t.StationById(posts[i]));
            t.SetDeck(deck);
            Pass(24f);
        }
        Post(0, "wartable", "radar", "scope", "wartable", "wartable", "cannon", "magazine", "mgport", "mgstar");
        await shot("pose_battle_stations");
        Post(2, "reactor", "coolant", "torpedo", "reactor", "cbrn", "mgbelly", "torpedo", "reactor", "hullhatch");
        await shot("pose_engine_deck");
        // everyone at once: two asleep, one washing, one on the cot, the rest at the table
        string[] places = { "bunks", "dining", "washroom", "dining", "bunks", "entertainment" };
        foreach (var h in humans) h.Forced = null;
        for (int i = 0; i < humans.Count; i++) t.Assign(humans[i], t.StationById(places[i % places.Length]));
        Pass(24f);
        t.SetDeck(1);
        await shot("pose_full_habitat");
        foreach (var h in humans) { h.AssignedStation = h.Forced = null; h.Post = null; h.OnStation = false; }
    }
}
