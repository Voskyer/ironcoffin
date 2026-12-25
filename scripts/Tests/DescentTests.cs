using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>The nine circles (seven layers in v0.29, nine since v0.31), smoke part `descent`: the order of the road down and ORTHO's reply time, the ground of each circle, every scene
/// that pays an old choice back (weapons test, mast, beacon, 1-C, ledger, Pell and Strand, the LONG PATIENCE, the two in the bays), each of
/// them every way, and all nine ways it ends. No scene: the simulation and its cards.</summary>
public static class DescentTests
{
    static readonly string[] Road = { "long_table", "bone_yard", "salt_cistern", "wire_choir", "furnace_steps", "forgers_row", "zero_point" };

    static bool _broken;
    internal static TankSim NoLift(string mission) { _broken = true; var s = At(mission); _broken = false; return s; }

    /// <summary>A hull that has done everything above the given mission, with stores for any choice, the lift running and these flags set.</summary>
    internal static TankSim At(string mission, params string[] flags)
    {
        bool keep = CargoLift.StartsMended;
        CargoLift.StartsMended = !_broken;
        var r = new StoryRig(8100);
        _ = r.Sim.Lift; // made when first asked for
        CargoLift.StartsMended = keep;
        r.Morning(_ => OrderReply.Defy);
        var s = r.Sim;
        s.Story.Flags.UnionWith(flags);
        foreach (var m in RouteData.Missions.TakeWhile(m => m.Id != mission).Where(m => !m.Repeat)) s.March.Done.Add(m.Id);
        s.Events.Clear();
        s.GiveMission(mission);
        s.Rations = s.Water = 60f; s.Shells = 8f; s.SpareParts = s.Fuel = 5f;
        return s;
    }

    /// <summary>Close the mission by its last option and name the scenes that follow.</summary>
    static List<string> After(TankSim s, int pick = -1)
    {
        var card = s.TargetCard();
        card.Options[pick < 0 ? card.Options.Count - 1 : pick].Apply();
        return s.Events.Select(e => e.Title).ToList();
    }

    static string TitleOf(TankSim s, string id) => s.Fill(StoryData.Event(id).Title);
    static bool Follows(string mission, string scene, params string[] flags) { var s = At(mission, flags); return After(s).Contains(TitleOf(s, scene)); }

    public static void Run()
    {
        Spine();
        Ground();
        Payoffs();
        EveryCard();
        Endings();
        Scope();
    }

    static void Spine()
    {
        var m = new March();
        var order = new List<string>();
        var delay = new List<int> { m.Reply };
        for (int i = 0; i < 13; i++) { order.Add(m.Following); m.Done.Add(m.Following); delay.Add(m.Reply); }
        bool down = order.Take(10).SequenceEqual(new[] { "live_fire", "relay_mast", "blind_zone" }.Concat(Road)) && order.Skip(10).All(id => RouteData.Mission(id).Repeat);
        var layers = RouteData.Missions.Where(x => !x.Repeat).Select(x => x.Layer).ToList();
        Check("descent: after the Blind Zone the road goes down seven more circles, each once, and only then do the standing orders begin", down && layers.SequenceEqual(new[] { 1, 1, 2, 3, 4, 5, 6, 7, 8, 9 }), string.Join(" ", order));
        Check("descent: ORTHO answers in 11 minutes on the shelf and in none at the bottom, never slower on the way down",
            delay[0] == 11 && delay[3] == 9 && delay[10] == 0 && delay[^1] == 0 && Enumerable.Range(1, delay.Count - 1).All(i => delay[i] <= delay[i - 1]) && new[] { 7, 5, 4, 3, 2, 1 }.All(delay.Contains), string.Join(" ", delay));
        var s = At("salt_cistern");
        Check("descent: the depth and the reply time are told on the HUD, the map and in what is written", s.March.Depth == "CIRCLE V: THE SALT CISTERN" && s.Fill("{delay}|{layer}") == "4|CIRCLE V: THE SALT CISTERN" && March.Roman(9) == "IX", s.March.Depth);
        bool own = Road.All(id => RouteData.Mission(id) is { Own: true } x && RouteData.Encounters.Count(e => e.Missions.Contains(id)) >= 4 && RouteData.Encounters.Any(e => e.Missions.Contains(id) && e.Foe != "") && RouteData.HaltEvents.Any(e => e.Missions.Contains(id)) && x.After.Length >= 2);
        Check("descent: each circle has its own road events, one of them a fight at the guns, a halt event and scenes that wait at its target", own);
    }

    static void Ground()
    {
        var bad = new List<string>();
        foreach (int seed in new[] { 3, 77, 4242, 90001 })
            foreach (var m in RouteData.Missions)
            {
                var map = RouteMap.Build(March.Mix(seed, m.Id, 3), m.Columns, "HERE", m.Target, m.Brisk, m.Stops, m.Grounds);
                foreach (var leg in map.Legs)
                    if (m.Grounds.Length > 0 ? !m.Grounds.Contains(leg.Ground) : RouteData.Ground(leg.Ground).Deep) bad.Add($"{m.Id}: {leg.Ground}");
                foreach (var n in map.Nodes.Where(n => n.Halt != "")) if (RouteData.Place(n.Halt).Deep != (m.Layer >= 3) && !m.Stops.Contains(n.Halt)) bad.Add($"{m.Id}: halt {n.Halt}");
                if (map.Roads(0).Count == 0) bad.Add($"{m.Id}: no road");
            }
        bool two = Road.All(id => RouteData.Mission(id).Grounds.Length == 2) && Road.SelectMany(id => RouteData.Mission(id).Grounds).Distinct().Count() == 14 && RouteData.Terrains.Count(t => t.Deep) == 14;
        Check("descent: each circle is walked over its own two kinds of ground, and none of it turns up on any road above", bad.Count == 0 && two, string.Join("; ", bad.Take(5)));
    }

    static void Payoffs()
    {
        Check("payoff, weapons test: a hit, a faked report and a refusal are each answered in the Bone Yard, and by nothing else",
            Follows("bone_yard", "rank_hit", "guns_proved") && Follows("bone_yard", "rank_faked", "faked_test") && Follows("bone_yard", "rank_refused", "refused_test")
            && !Follows("bone_yard", "rank_hit", "faked_test") && !Follows("bone_yard", "rank_faked", "refused_test") && !Follows("bone_yard", "rank_refused", "guns_proved"));
        var open = At("bone_yard", "proof_vault_moves", "vault_sealed");
        bool sister = After(open).Contains(TitleOf(open, "sister_hull")) && open.Events.Any(e => e.Title == TitleOf(open, "sister_weight")) && !Follows("bone_yard", "sister_weight");
        var cut = At("bone_yard");
        var wire = StoryData.Card(cut, StoryData.Event("sister_counter"));
        wire.Options[0].Apply();
        Check("payoff, 1-C: the sister Colossus shows what the wire and the hoist are for, and the wire can be cut there", sister && cut.Story.Has("vault_safe") && cut.Story.Has("recall_cut") && !StoryData.Card(cut, StoryData.Event("sister_counter")).Options[0].Enabled);
        Check("payoff, mast: feeding the keepers, carrying them off, listening and the loudhailer each lead to a scene of their own on the Furnace Steps",
            Follows("furnace_steps", "reels_ours", "mast_awake", "keepers_fed") && Follows("furnace_steps", "reels_stop", "mast_dead", "keepers_moved", "proof_mast") && !Follows("furnace_steps", "reels_ours", "mast_dead")
            && Follows("furnace_steps", "listener_line", "mast_awake", "proof_mast") && !Follows("furnace_steps", "listener_line", "mast_awake", "keepers_fed")
            && Follows("furnace_steps", "keepers_line", "mast_awake", "keepers_left") && !Follows("furnace_steps", "keepers_line", "mast_awake", "keepers_fed"));
        Check("payoff, ledger: the three shells with no stamp are found at the proof bench of the Bone Yard, with the ledger or without it, and the empty line is under Hale's name",
            Follows("bone_yard", "proof_rounds", "mercy_ledger") && !Follows("bone_yard", "proof_rounds_blind", "mercy_ledger") && Follows("bone_yard", "proof_rounds_blind") && Follows("furnace_steps", "empty_line")
            && StoryData.Event("empty_line").Text.Contains("HALE") && StoryData.Event("proof_rounds").Text.Contains("three"));
        Check("payoff, Pell and Strand: the voice from the pipes comes up at Station Nine, and a hull without them meets it another way",
            Follows("salt_cistern", "pipe_surfaces", "stow_here") && !Follows("salt_cistern", "pipe_strangers", "stow_here") && Follows("salt_cistern", "pipe_strangers") && Follows("zero_point", "zero_pell", "stow_here") && !Follows("zero_point", "zero_pell"));
        Check("payoff, LONG PATIENCE: the open net, keeping apart and never having spoken each meet her differently at the relay hall",
            Follows("wire_choir", "patience_open", "open_net") && Follows("wire_choir", "patience_apart", "kept_apart") && Follows("wire_choir", "patience_stranger")
            && !Follows("wire_choir", "patience_stranger", "open_net") && !Follows("wire_choir", "patience_stranger", "kept_apart") && !Follows("wire_choir", "patience_open", "kept_apart"));
        Check("payoff, beacon: taking the sheet, cutting the lamp and confirming it each have their own scene under the choir loft",
            Follows("wire_choir", "beacon_week", "beacon_read") && Follows("wire_choir", "beacon_dark", "beacon_cut") && Follows("wire_choir", "beacon_said", "beacon_lit") && !Follows("wire_choir", "beacon_week", "beacon_lit") && !Follows("wire_choir", "beacon_dark"));
        var units = At("wire_choir");
        units.DiscoverStewards(); units.ActivateStewards();
        bool known = After(units).Contains(TitleOf(units, "cradles")) && !Follows("wire_choir", "cradles");
        var free = At("wire_choir");
        free.DiscoverStewards(); free.ActivateStewards(); free.CutStewardLink();
        Check("payoff, the two in the bays: they come to their cradles only once they are known, and a cut cable gives them a say", known && StoryData.Card(free, StoryData.Event("cradles")).Options[^1].Enabled && !StoryData.Card(units, StoryData.Event("cradles")).Options[^1].Enabled);
    }

    static List<StoryEvent> New() => DataFile.Objects(DataFile.Files(StoryData.AegisDir, new List<string>()).First(x => x.file.Contains("events_descent")).root, "events").Select(e => StoryData.Event(Sv.S(e, "id"))).ToList();

    /// <summary>Every option of every new card, and every way of dealing with every new target and road event.</summary>
    static void EveryCard()
    {
        var bad = new List<string>();
        string[] all = { "stow_here", "mercy_kept", "mercy_aboard", "mercy_ledger", "register_taken", "backed_neither", "vault_safe" };
        int tried = 0;
        foreach (var e in New())
            for (int pick = 0; pick < e.Options.Count; pick++)
            {
                var s = At("zero_point", all);
                s.DiscoverStewards(); s.ActivateStewards(); s.CutStewardLink();
                if (e.Options[pick].Requires.Contains("!vault_safe")) s.Story.Flags.Remove("vault_safe");
                if (e.Options[pick].Requires.Contains("proof>=3")) s.Story.Flags.UnionWith(new[] { "proof_a", "proof_b", "proof_c" });
                var o = StoryData.Card(s, e).Options[pick];
                if (!o.Enabled) { bad.Add($"{e.Id}/{pick}: cannot be chosen"); continue; }
                string said = o.Apply();
                tried++;
                if (said.Length < 40 || said.Contains('{')) bad.Add($"{e.Id}/{pick}: says \"{said}\"");
                if (s.Living.Count() != 11) bad.Add($"{e.Id}/{pick}: somebody is gone");
            }
        Check("descent cards: every option of all " + New().Count + " scenes can be chosen and says something", bad.Count == 0 && tried >= 70, string.Join("; ", bad.Take(5)));
        bad.Clear();
        foreach (string id in Road)
        {
            var m = RouteData.Mission(id);
            for (int pick = 0; pick < m.Options.Count; pick++)
            {
                var s = At(id);
                var o = s.TargetCard().Options[pick];
                if (!o.Enabled || o.Apply().Length < 40 || s.March.HasMission || !s.March.Done.Contains(id)) bad.Add($"{id}/{pick}");
            }
            var dry = NoLift(id);
            dry.Rations = dry.Water = dry.Shells = dry.SpareParts = dry.Fuel = 0f;
            if (!dry.TargetCard().Options[^1].Enabled) bad.Add($"{id}: no way on with empty stores and no lift");
            foreach (var e in RouteData.Encounters.Concat(RouteData.HaltEvents).Where(e => e.Missions.Contains(id)))
                for (int pick = 0; pick < At(id).EncounterCard(e).Options.Count; pick++) // a fight's card holds only what needs no gun
                {
                    var s = At(id);
                    var o = s.EncounterCard(e).Options[pick];
                    if (!o.Enabled) bad.Add($"{e.Id}/{pick}: shut");
                    else o.Apply();
                    if (!dry.EncounterCard(e).Options[^1].Enabled) bad.Add($"{e.Id}: no way on with empty stores");
                }
        }
        Check("descent roads: every target, road event and halt event can be dealt with every way, and always in at least one way with nothing aboard", bad.Count == 0, string.Join("; ", bad.Take(5)));
    }

    static void Endings()
    {
        var finals = StoryData.Endings.Where(e => e.Final).ToList();
        var bad = new List<string>();
        var reached = new HashSet<string>();
        string[] cards = { "zero_system", "zero_defiant", "zero_between" };
        foreach (float standing in new[] { 60f, -60f, 0f })
        {
            var probe = At("zero_point");
            probe.Story.Alignment = standing;
            var fits = cards.Where(id => Conditions.All(StoryData.Event(id).Requires, probe)).ToList();
            if (fits.Count != 1 || !After(probe).Contains(TitleOf(probe, fits[0]))) bad.Add($"standing {standing}: {string.Join(",", fits)}");
            var e = StoryData.Event(fits.FirstOrDefault() ?? cards[0]);
            for (int pick = 0; pick < e.Options.Count; pick++)
            {
                string id = Sv.S(e.Options[pick].Effects, "finale");
                var s = At("zero_point", "mercy_kept", "mercy_aboard", "backed_neither", "proof_a", "proof_b", "proof_c", "arden_met");
                s.Story.Alignment = standing;
                s.DiscoverStewards(); s.ActivateStewards(); s.CutStewardLink();
                if (!e.Options[pick].Requires.Contains("!vault_safe")) s.Story.Flags.Add("vault_safe");
                After(s);
                s.Events.Clear();
                var o = StoryData.Card(s, e).Options[pick];
                if (!o.Enabled) { bad.Add($"{e.Id}/{pick}: shut"); continue; }
                o.Apply();
                var last = s.Events.LastOrDefault();
                var end = finals.FirstOrDefault(x => x.Id == id);
                if (end == null || !s.Story.Has("end_" + id) || !s.Story.Has(TankSim.DescentDone) || s.FinaleId != id || last is not { Kind: "finale" } || !last.Body.Contains(s.Fill(end.Epilogue)) || !last.Body.Contains("Pell and Strand"))
                { bad.Add($"{e.Id}/{pick} -> {id}"); continue; }
                reached.Add(id);
                if (last.Options.Count != 2 || last.Options[0].Enabled || !last.Options[^1].Enabled || last.Options[^1].Apply() != "") bad.Add($"{id}: the last card must let her walk on");
                if (!RouteData.Mission(s.March.Following).Repeat || s.Hull <= 0f || s.Living.Count() != 11) bad.Add($"{id}: the run does not go on");
                s.Finale("walk_up");
                if (s.Events.Count(x => x.Kind == "finale") != 1) bad.Add($"{id}: it ended twice");
                if (!s.Story.Dossier.Any(d => d.Id == id)) bad.Add($"{id}: not filed");
            }
        }
        Check("finale: the Commander's standing decides which of three cards waits at Zero Point, and between them they lead to all nine endings",
            bad.Count == 0 && finals.Count == 9 && reached.Count == 9, string.Join("; ", bad.Take(5)) + " | " + string.Join(" ", finals.Select(f => f.Id).Except(reached)));
        var lock14 = NoLift("zero_point");
        After(lock14);
        var shut = StoryData.Card(lock14, StoryData.Event("zero_between"));
        var quiet = new StoryRig(8200);
        quiet.Morning(_ => OrderReply.Obey);
        Check("finale: with no lift nobody can go down to the desk, yet the road still ends; and no ending is reached by itself", shut.Options.Count(o => o.Enabled) == 1 && shut.Options[^1].Enabled
            && finals.All(f => !f.Fits(quiet.Sim)) && quiet.Sim.FinaleId == "" && TankSim.Afterwords.Count >= 10, $"{shut.Options.Count(o => o.Enabled)} open, lift {lock14.Lift.Fixed}, {finals.Count(f => f.Fits(quiet.Sim))} fit, {TankSim.Afterwords.Count} afterwords");
    }

    static void Scope()
    {
        var deep = RouteData.Terrains.Where(t => t.Deep).Select(t => t.Id).ToList();
        var bad = new List<string>();
        foreach (string v in deep)
        {
            if (!Outside.Exists(v) || !Outside.Deep(v)) bad.Add($"{v}: no picture");
            if (Periscope.All.Any(s => s.Belongs(v) && s.Grounds.Length == 0)) bad.Add($"{v}: something from the surface stands here");
            if (Periscope.All.Count(s => !s.Contact && !s.Ghost && s.Belongs(v)) < 6) bad.Add($"{v}: too little to see");
        }
        var s = At("wire_choir");
        s.March.Vista = "wire_nave";
        var air = Outside.All.Where(v => UI.ScopeAir.Of(v) != "").ToList();
        bool pictures = new[] { "steam", "sparks", "motes" }.All(f => Art.Exists("scope/fx_" + f)) && new[] { "sister", "ladle", "cast", "horns", "pump", "rack", "rows", "strider", "core", "printer" }.All(UI.ScopeArt.Shapes.ContainsKey);
        Check("descent scope: fourteen countries of their own, with only their own sightings in them, eleven with air of their own, and ten new shapes",
            bad.Count == 0 && deep.Count == 14 && Outside.Of(s) == "wire_nave" && air.Count == 11 && air.All(deep.Contains) && pictures && Periscope.All.Where(x => x.Grounds.Any(deep.Contains)).All(x => !x.Belongs("ash_plain")), string.Join("; ", bad.Take(5)));
        var up = new StoryRig(8300);
        var seen = Enumerable.Range(0, 40).Select(i => { up.Sim.March.Done.Clear(); for (int k = 0; k < i; k++) up.Sim.March.Done.Add("x" + k); return Outside.Of(up.Sim); }).Distinct().ToList();
        Check("descent scope: a hull with no road is never shown a country of the descent", seen.All(v => !Outside.Deep(v)) && seen.Count >= 3, string.Join(" ", seen));
    }
}
