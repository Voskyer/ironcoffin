using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>The ammunition nobody was told about (1-C), where the last crew went (3-C), what they say about it, and the size of the furniture in 2-A (v0.21).</summary>
public static class VaultTests
{
    static TankSim Later(int missions = 1)
    {
        var r = new StoryRig(6400 + missions);
        r.Morning(_ => OrderReply.Defy);
        for (int i = 0; i < missions; i++) r.Sim.March.Done.Add("test" + i);
        return r.Sim;
    }

    public static void Run()
    {
        Vault();
        LastCrew();
        OldSaves();
        Furniture();
    }

    static void Vault()
    {
        Hideout.Force = "people";
        var s = Later();
        DoorTests.Prepare(s, "1c");
        var card = Bulkheads.Card(s, Bulkheads.All.First(d => d.Id == "1c"));
        card.Options[1].Apply();
        bool shells = card.Then?.Title == StoryData.Event("vault_open").Title && s.Guests == 0 && !Hideout.Shown(s).Any() && !Rooms.Open(s, "3c") && Hideout.Stirring(s);
        Check("vault: behind 1-C there are shells and nobody else; whoever taps is still behind 3-C", shells);

        var bad = new List<string>();
        for (int pick = 0; pick < 3; pick++)
        {
            var v = Later();
            v.Story.Flags.Add(Rooms.Flag("1c"));
            StoryData.Card(v, StoryData.Event("vault_open"), "door").Options[pick].Apply();
            if (!v.Story.Has("vault_found") || v.Story.Dossier.All(d => !d.Id.StartsWith("vault_"))) bad.Add($"{pick}: nothing filed");
            foreach (string id in new[] { "1C-SEAL", "vault_wire" }) if (v.Story.Due.All(d => d.id != id)) bad.Add($"{pick}: {id} never comes");
        }
        Check("vault: whatever is done with the shells, the find is filed and A.E.G.I.S. has something to say about it", bad.Count == 0, string.Join("; ", bad));

        int room = Rooms.IndexOf("1c");
        var open = Later();
        string At(TankSim t) => Rooms.At(t, room, new(5, 1)) is { } f ? Sv.S(f, "id") : "";
        bool before = At(open) == "";
        open.Story.Flags.Add("vault_found");
        float had = open.Shells;
        var rack = Rooms.Features(room).First(f => Sv.S(f, "id") == "racks");
        Rooms.Card(open, room, rack).Options[0].Apply();
        bool daily = open.Shells == had + 1f && Rooms.Spent(open, room, rack);
        open.Day++;
        daily &= !Rooms.Spent(open, room, rack) && At(open) == "racks";
        Effects.Apply(open, StoryData.Order("1C-SEAL").Obey.Effects);
        Check("vault: one shell a day from the big rack, until the Commander obeys and has it chained again", before && daily && At(open) == "");

        var wire = StoryData.Event("vault_wire");
        var alone = Later(); alone.SpareParts = 0f;
        var helped = Later(); helped.SpareParts = 0f; helped.Story.Flags.Add("stow_here");
        bool[] On(TankSim t) => StoryData.Card(t, wire, "story").Options.Select(o => o.Enabled).ToArray();
        Check("vault: the wire can be cut with a spare part, or by the two who packed the room, or left alone", On(alone).SequenceEqual(new[] { false, false, true }) && On(helped).SequenceEqual(new[] { false, true, true }));
    }

    static void LastCrew()
    {
        var s = Later();
        string text = string.Join(" ", new[] { "hide_people", "stow_story" }.Select(id => StoryData.Event(id).Text));
        var words = DataFile.Files(Bulkheads.Dir, Bulkheads.Errors).Select(f => Json.Stringify(f.root)).Append(text).ToList();
        Check("last crew: Pell and Strand had this hull before, shut themselves in, and nobody hid during the change of crew",
            text.Contains("This was their hull") && text.Contains("They did it themselves") && text.Contains("shut ourselves in") && words.All(w => !w.Contains("changeover") && !w.Contains("ninety seconds")));
        foreach (string id in new[] { "vault", "old_crew" })
        {
            var quiet = s.Living.Where(c => !c.IsCommander).Where(c => CrewVoices.Voices[c.Id].Talk.GetValueOrDefault(id) is not { Length: >= 2 }).Select(c => c.Id).ToList();
            Check($"last crew: everybody has something to say about '{id}'", quiet.Count == 0, string.Join(" ", quiet));
        }
    }

    static void OldSaves()
    {
        var s = Later();
        s.Story.Flags.UnionWith(new[] { "stow_here", "stow_met", Rooms.Flag("1c") });
        s.Story.Due.Add(("1C-MASS", 9));
        var copy = new TankSim(5);
        copy.Restore(s.Capture(), _ => null);
        Check("last crew: in a save from v0.20 they move from the lift to Yard Access, and the order about them goes with them",
            Rooms.Open(copy, "3c") && !Hideout.Stirring(copy) && Hideout.Breach(copy) == null && copy.Story.Due.Contains(("3C-AIR", 9)) && copy.Story.Has("vault_found") && copy.Guests == 2);
    }

    /// <summary>Nothing in 2-A may look like a toy beside the beds: every piece fills its cell from side to side.</summary>
    static void Furniture()
    {
        var plan = RoomPlans.All.First(p => p.Door == "2a");
        var bad = plan.Props.Values.Where(v => v != TankArt.Covered && !v.Contains("room_bed_") && !v.Contains("room_double_")).Where(v =>
        {
            var used = Art.Tex(v).GetImage().GetUsedRect().Size;
            return used.X < 60 || used.Y < 60;
        }).ToList();
        var small = plan.Props.Values.Count(v => v != TankArt.Covered) - 15;
        Check("room 2-A: every locker, bench and stand fills its cell like the beds do", bad.Count == 0 && small >= 5, $"{small}: {string.Join(" ", bad)}");
    }
}
