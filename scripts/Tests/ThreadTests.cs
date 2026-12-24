using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>The story threads of v0.27: what follows from the captain's ledger, the vault, the last crew of this hull, the people off the Small Mercy, and the two units.</summary>
public static class ThreadTests
{
    static readonly string[] Files = { "events_apart", "events_seals", "events_lantern", "events_guests", "events_units" };
    static readonly string[] UnitChain = { "unit_receipt", "unit_voice", "unit_gauges", "unit_list", "unit_fitness", "unit_door" };

    static TankSim Later(int seed, params string[] flags)
    {
        var r = new StoryRig(seed);
        r.Morning(_ => OrderReply.Defy);
        r.Sim.Story.Flags.UnionWith(flags);
        return r.Sim;
    }

    static List<StoryEvent> New()
    {
        var ids = Files.SelectMany(f => DataFile.Objects(DataFile.Files(StoryData.AegisDir, new List<string>()).First(x => x.file.Contains(f)).root, "events")).Select(e => Sv.S(e, "id")).ToHashSet();
        return StoryData.Events.Where(e => ids.Contains(e.Id)).ToList();
    }

    static bool Due(TankSim s, string id) => s.Story.Due.Any(d => d.id == id);

    public static void Run()
    {
        EveryCard();
        Ledger();
        Vault();
        LastCrew();
        Guests();
        Units();
        Voices();
    }

    /// <summary>Every option of every new card, with nothing in the stores and with plenty.</summary>
    static void EveryCard()
    {
        var bad = new List<string>();
        var cards = New().Where(e => e.When == "watch").ToList();
        foreach (var e in cards)
            for (int pick = 0; pick < e.Options.Count; pick++)
            {
                var poor = Later(7100);
                poor.Rations = poor.Water = poor.Shells = poor.Medkits = poor.SpareParts = poor.Fuel = poor.Ammo = 0f;
                if (!StoryData.Card(poor, e).Options[^1].Enabled) bad.Add($"{e.Id}: the last option is shut with empty stores");
                var s = Later(7100, "mercy_aboard", "mercy_saved_renn", "stow_here", "vault_found", "ledger_names");
                s.SpareParts = s.Fuel = 5f;
                var o = StoryData.Card(s, e).Options[pick];
                string said = o.Enabled ? o.Apply() : "";
                if (said.Length < 40 || said.Contains('{')) bad.Add($"{e.Id}/{pick}: says \"{said}\"");
                if (s.Rations < 0f || s.Living.Count() != 11) bad.Add($"{e.Id}/{pick}: somebody or something is gone");
            }
        Check("threads: every new card can be played to the end every way, and the last way is always open", cards.Count >= 25 && bad.Count == 0, $"{cards.Count} cards  {string.Join("; ", bad)}");
    }

    static void Ledger()
    {
        TankSim After(string id, int pick, params string[] flags)
        {
            var s = Later(7200, flags);
            StoryData.Card(s, StoryData.Event(id)).Options[pick].Apply();
            return s;
        }
        bool alone = Due(After("ledger_read", 1), "ledger_found_out");
        bool pinned = Due(After("ledger_back_page", 0), "same_order"), taped = Due(After("ledger_back_page", 1), "taped_key") && !Due(After("ledger_back_page", 1), "same_order");
        bool peeled = Due(After("taped_key", 0, "ledger_silence"), "same_order");
        var met = After("same_order", 0, "ledger_names");
        bool list = Due(met, "relisted") && Due(met, "41-APART") && Conditions.All(StoryData.Order("41-APART").Requires, met);
        Effects.Apply(met, StoryData.Order("41-APART").Defy.Effects);
        bool net = met.Story.Has("open_net") && Due(met, "patience_calls") && RadioData.All.First(t => t.Id == "patience_net").Requires.All(r => Conditions.Met(r, met)) && !Conditions.All(RadioData.All.First(t => t.Id == "hull_echo").Requires, met);
        Check("threads: the ledger leads on whichever way it is read, and the other hull can be answered, ignored or reported", alone && pinned && taped && peeled && list && net, $"{alone} {pinned} {taped} {peeled} {list} {net}");
        var given = Later(7201, "ledger_names", "ledger_given");
        StoryData.Card(given, StoryData.Event("eight_copies")).Options[0].Apply();
        Check("threads: a ledger that was handed over can still be pieced together from memory", !given.Story.Has("ledger_given") && given.Story.Has("ledger_shared") && Due(given, "stamp_check"));
    }

    static void Vault()
    {
        var s = Later(7300);
        StoryData.Card(s, StoryData.Event("vault_open")).Options[0].Apply();
        bool before = Due(s, "vault_dates") && Due(s, "1C-COUNT") && s.Overnight.Contains("vault");
        Effects.Apply(s, StoryData.Order("1C-SEAL").Obey.Effects);
        Check("threads: the vault has two more things to say, and chaining it again leaves only the scale", before && !Due(s, "vault_dates") && !Due(s, "1C-COUNT") && Due(s, "vault_weight"));
        var live = Later(7301, "vault_found", "vault_live");
        live.SpareParts = 1f;
        StoryData.Card(live, StoryData.Event("vault_lamp")).Options[0].Apply();
        Check("threads: a wire that was left alone can still be cut later", live.Story.Has("vault_safe") && !live.Story.Has("vault_live"));
    }

    static void LastCrew()
    {
        // wherever Pell and Strand leave the hull, nothing that needs them may still be on its way
        var bad = new List<string>();
        int ways = 0;
        foreach (var (id, fx) in StoryData.Events.SelectMany(e => e.Options.Select(o => (e.Id, o.Effects))).Concat(StoryData.Orders.SelectMany(o => new[] { (o.Id, o.Obey.Effects), (o.Id, o.Defy.Effects) })))
        {
            if (!Sv.Strings(fx, "clear").Contains("stow_here")) continue;
            ways++;
            var s = Later(7400, "stow_here");
            foreach (string next in new[] { "stow_story", "stow_names", "stow_pipe", "stow_teaches", "stow_marrow", "stow_sick" }) s.Story.Schedule(next, s.Day + 2);
            s.Rations = s.Water = 20f;
            Effects.Apply(s, fx);
            if (s.Story.Due.Any(d => d.id is "stow_story" or "stow_names" or "stow_pipe" or "stow_teaches" or "stow_marrow" or "stow_sick")) bad.Add(id);
        }
        Check("threads: once Pell and Strand have gone, nothing still expects them at the table", ways >= 3 && bad.Count == 0, $"{ways} ways  {string.Join(", ", bad)}");
        var told = Later(7401, "stow_here");
        foreach (var (now, next) in new[] { ("stow_story", "stow_names"), ("stow_names", "stow_pipe"), ("stow_pipe", "stow_teaches") })
        {
            StoryData.Card(told, StoryData.Event(now)).Options[0].Apply();
            if (!Due(told, next)) bad.Add(next);
        }
        Check("threads: their story, the names, the voice on the pipe and the lessons come one after another", bad.Count == 0 && told.Story.Has("pipe_rule"), string.Join(", ", bad));
    }

    static void Guests()
    {
        var s = Later(7500, "mercy_aboard", "mercy_saved_renn", "mercy_saved_goat");
        Effects.Apply(s, StoryData.Event("mercy_first_night").Effects);
        var fit = s.Story.Due.Select(d => StoryData.Event(d.id)).Where(e => e?.Id.StartsWith("guest_") == true && Conditions.All(e.Requires, s)).Select(e => e.Id).OrderBy(x => x).ToArray();
        Check("threads: only the people who were really saved get a scene of their own", fit.SequenceEqual(new[] { "guest_goat", "guest_renn" }), string.Join(", ", fit));
        float renn = s.SpiritOf("renn"), hask = s.SpiritOf("hask");
        Effects.Apply(s, new Godot.Collections.Dictionary { ["guests"] = 8 });
        bool up = s.SpiritOf("renn") == renn + 8f && s.SpiritOf("hask") == hask;
        s.Story.Flags.Remove("mercy_aboard");
        Effects.Apply(s, new Godot.Collections.Dictionary { ["guests"] = 8 });
        Check("threads: \"guests\" lifts the spirits of those aboard and nobody else", up && s.SpiritOf("renn") == renn + 8f);
    }

    static void Units()
    {
        var r = new StoryRig(7600);
        var s = r.Sim;
        s.ActivateStewards();
        s.StewardMorning();
        bool begun = Due(s, UnitChain[0]);
        // nothing before a mission is finished, however late it gets
        s.Story.Due.RemoveAll(d => d.id != UnitChain[0]);
        s.Day += 6;
        bool early = Shown(r) == null && Due(s, UnitChain[0]);
        var seen = new List<string>();
        var bad = new List<string>();
        for (int missions = 1; missions <= 3; missions++)
        {
            s.March.Done.Add("test" + missions);
            s.Story.Stage = missions == 3 ? StewardStage.Logging : StewardStage.Docile;
            for (int n = 0; n < 3; n++)
            {
                s.Day += 5;
                s.Story.Due.RemoveAll(d => !UnitChain.Contains(d.id));
                if (Shown(r) is not { } card) break;
                int at = seen.Count;
                if (at >= UnitChain.Length || card.Title != s.Fill(StoryData.Event(UnitChain[at]).Title)) { bad.Add($"{card.Title} out of turn"); break; }
                seen.Add($"{missions}");
                card.Options[at % card.Options.Count].Apply();
            }
        }
        Check("threads: the units wait for a finished mission, then get worse two steps at a time through missions 2, 3 and 4", begun && early && bad.Count == 0 && string.Concat(seen) == "112233", $"{begun} {early} {string.Concat(seen)} {string.Join("; ", bad)}");
        var open = UnitChain.SkipLast(1).Where((id, i) => StoryData.Event(id).Options.Any(o => !DataFile.Objects(o.Effects, "schedule").Any(d => Sv.S(d, "id") == UnitChain[i + 1]))).ToList();
        Check("threads: no answer to a unit ends the story early", open.Count == 0, string.Join(", ", open));
        var cut = Later(7601, "steward_link_cut");
        Check("threads: with the control cable pulled out they do none of it", UnitChain.All(id => !Conditions.All(StoryData.Event(id).Requires, cut)));
        // the terminal must not say that somebody is waiting for the lift when it is only a unit waiting for a mission
        CargoLift.StartsMended = false;
        var broken = new StoryRig(7602).Sim;
        _ = broken.Lift; // made when it is first asked for
        CargoLift.StartsMended = true;
        broken.Day = 5;
        string plain = broken.Lift.Notice;
        broken.Story.Schedule(UnitChain[2], 2);
        bool same = broken.Lift.Notice == plain;
        broken.Story.Schedule("ally_distress", 2);
        Check("threads: only the Small Mercy's call makes the lift notice more urgent", plain != "" && same && broken.Lift.Notice != plain);
    }

    /// <summary>Today's story card, with the dice for chance ones never thrown.</summary>
    static GameEvent Shown(StoryRig r) => r.Aegis.WatchStory(0f);

    /// <summary>CANTOR only ever speaks in capitals, WARDEN never does.</summary>
    static void Voices()
    {
        var bad = new List<string>();
        foreach (var talk in StewardData.Crosstalk)
            foreach (string line in talk.Lines)
            {
                string said = line.Replace("{survivor}", "").Replace("{survivor2}", "").Replace("{expendable}", "");
                bool caps = said == said.ToUpperInvariant();
                if (line.StartsWith("CANTOR: ") != caps && !line.StartsWith("A.E.G.I.S.")) bad.Add($"{talk.Id}: {line}");
            }
        foreach (var root in DataFile.Files(StewardData.Dir, new List<string>()).Select(f => f.root).Where(d => d.ContainsKey("zone_acts")))
            foreach (var act in DataFile.Objects(root, "zone_acts"))
            {
                string text = Sv.S(act, "text").Replace("{survivor}", "").Replace("{expendable}", "");
                if (text == text.ToUpperInvariant() != (Sv.S(root, "name") == "CANTOR")) bad.Add(Sv.S(act, "id"));
            }
        Check("threads: CANTOR speaks in capitals and WARDEN never does", bad.Count == 0, string.Join("; ", bad));
    }
}
