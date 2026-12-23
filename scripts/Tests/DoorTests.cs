using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Audio;
using IronCoffin.Core;
using IronCoffin.Phase2;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>Sealed doors since v0.20: no way in before the crew have talked it over, done a job and paid; the beds of 2-A; and who shut themselves into Yard Access; and the shells in 1-C.</summary>
public static class DoorTests
{
    static GameEvent Card(TankSim s, string id) => Bulkheads.Card(s, Bulkheads.All.First(d => d.Id == id));
    static bool Openable(TankSim s, string id) => DoorQuests.Way(s, id) is { } w && Card(s, id).Options.Any(o => o.Label == w.Open && o.Enabled);

    static TankSim Rich(int missions)
    {
        var r = new StoryRig(6100 + missions);
        r.Morning(_ => OrderReply.Defy);
        var s = r.Sim;
        for (int i = 0; i < missions; i++) s.March.Done.Add("test" + i);
        s.Fuel = s.SpareParts = 9f; s.Coolant = 90f; s.Heat = 35f;
        s.StaffCount = _ => 0;
        s.Story.Flags.Remove(Rooms.Flag(CargoLift.Door)); // the other tests start with the cargo lift mended, which opens its room
        return s;
    }

    /// <summary>Everything between a shut door and an open one, for the other tests: talk, job, stores.</summary>
    public static void Prepare(TankSim s, string door, int way = 0)
    {
        DoorQuests.Debate(s, door).Options[way].Apply();
        s.Doors[door].Done = 9;
        s.Fuel = Mathf.Max(s.Fuel, 9f); s.SpareParts = Mathf.Max(s.SpareParts, 9f); s.Coolant = Mathf.Max(s.Coolant, 90f); s.Heat = Mathf.Min(s.Heat, 50f);
    }

    public static void Pure()
    {
        Hideout.Force = null;
        Gating();
        Mornings();
        Beds();
        Noises();
        Payoff();
        VaultTests.Run();
        Hideout.Force = null;
    }

    static void Gating()
    {
        var bad = new List<string>();
        foreach (var door in TankLayout.Doors.Select(d => d.id))
        {
            var s = Rich(0);
            if (Card(s, door).Options.Count != 3 || Card(s, door).Options[1].Enabled || Card(s, door).Options[1].Hint == "") bad.Add($"{door}: open to a crew that has finished nothing");
            for (int way = 0; way < 2; way++)
            {
                s = Rich(4);
                var first = Card(s, door);
                if (DoorQuests.Stage(s, door) != DoorStage.Undiscussed || first.Options.Count != 3 || !first.Options[^1].Enabled) bad.Add($"{door}: can be opened without a word");
                first.Options[1].Apply();
                var talk = first.Then;
                if (talk == null || talk.Voices.Count != 3 || talk.Options.Count != 3 || Rooms.Open(s, door)) { bad.Add($"{door}: no proper debate"); continue; }
                talk.Options[2].Apply();
                if (DoorQuests.Stage(s, door) != DoorStage.Undiscussed) bad.Add($"{door}: leaving it shut still counts as a plan");
                DoorQuests.Debate(s, door).Options[way].Apply();
                var plan = DoorQuests.Of(door).Ways[way];
                if (Openable(s, door) || Card(s, door).Options[1].Hint == "") bad.Add($"{door}/{plan.Id}: opens before the job is done");
                DoorQuests.Watch(s);
                if (s.Doors[door].Done != 0) bad.Add($"{door}/{plan.Id}: the job does itself");
                float idle = AutoDuty.Need(s, plan.Post);
                if (idle < 60f) bad.Add($"{door}/{plan.Id}: nobody would go to {plan.Post} ({idle:0})");
                s.StaffCount = id => id == plan.Post ? 1 : 0;
                for (int i = 0; i < plan.Watches; i++) { if (Openable(s, door)) bad.Add($"{door}/{plan.Id}: opens too early"); DoorQuests.Watch(s); }
                if (DoorQuests.Stage(s, door) != DoorStage.Ready || !Openable(s, door)) { bad.Add($"{door}/{plan.Id}: work done and paid for, still shut"); continue; }
                // each store it asks for, one at a time, is really needed
                (s.Fuel, s.SpareParts, s.Coolant) = (0f, 0f, 0f);
                bool free = plan.Needs.Length == 0; // the pins of 3-D: the one door that can always be opened, or nobody would ever get out
                if (!free && (Openable(s, door) || Card(s, door).Options[1].Hint != plan.Lack)) bad.Add($"{door}/{plan.Id}: opens with empty stores");
                (s.Fuel, s.SpareParts, s.Coolant) = (9f, 9f, 90f);
                Card(s, door).Options[1].Apply();
                float Paid(string k) => -Sv.F(plan.Effects, k);
                if (!Rooms.Open(s, door) || s.Fuel != 9f - Paid("fuel") || s.SpareParts != 9f - Paid("spares") || s.Coolant != 90f - Paid("coolant") || !free && s.Fuel + s.SpareParts + s.Coolant >= 108f) bad.Add($"{door}/{plan.Id}: the price was not taken");
            }
        }
        Check("doors: none of the nine opens before the crew have talked, done the job and paid, by either way", bad.Count == 0, string.Join("; ", bad.Take(6)));

        var hot = Rich(4);
        Prepare(hot, "3b");
        hot.Heat = 80f;
        bool tooHot = !Openable(hot, "3b") && Card(hot, "3b").Options[1].Hint == DoorQuests.Of("3b").Ways[0].Unmet;
        hot.Heat = 40f;
        Check("doors: the drive hall also waits for a cool core", tooHot && Openable(hot, "3b"));
        Check("doors: every door has a way that burns no cutting fuel, and fuel comes with every mission after the first, so no run is ever stuck",
            DoorQuests.All.All(d => d.Ways.Any(w => Sv.F(w.Effects, "fuel") == 0f) || d.Id == "2b" && d.Ways.Any(w => Sv.F(w.Effects, "fuel") == 0f))
            && RouteData.Missions.Skip(1).All(m => Sv.F(m.D("accept"), "fuel") >= 1f) && new TankSim(1).Fuel >= 1f);

        // changing your mind: once a day, and the work starts again
        var c = Rich(1);
        Card(c, "1c").Options[1].Apply();
        DoorQuests.Debate(c, "1c").Options[0].Apply();
        c.Doors["1c"].Done = 1;
        bool once = !Card(c, "1c").Options[2].Enabled;
        c.Day++;
        var again = Card(c, "1c");
        again.Options[2].Apply();
        again.Then.Options[1].Apply();
        Check("doors: the plan can be changed once a day, and the new job starts from nothing", once && c.Doors["1c"] is { Way: "quiet", Done: 0 } && Card(c, "1c").Options[^1].Enabled);

        var kept = Rich(4);
        DoorQuests.Debate(kept, "1a").Options[1].Apply();
        kept.Doors["1a"].Done = 1; kept.Fuel = 4f;
        var copy = new TankSim(2);
        copy.Restore(kept.Capture(), _ => null);
        var old = kept.Capture();
        old.Remove("doors"); old.Remove("fuel");
        var before = new TankSim(3);
        before.Restore(old, _ => null);
        Check("doors: the plan, the work and the fuel are saved, and a save from before them still loads", copy.Doors["1a"] is { Way: "mount", Done: 1 } && copy.Fuel == 4f && before.Doors.Count == 0 && before.Fuel == 1f);
    }

    static void Mornings()
    {
        var r = new StoryRig(6200);
        r.Sim.March.Done.Add("live_fire");
        r.Morning(_ => OrderReply.Defy);
        r.Cycle.Tick(0.1);
        bool yard = r.Cycle.Phase == DayPhase.Event && r.Cycle.Current.Title == DoorQuests.Of("3c").Title;
        r.Cycle.Choose(2);
        r.Cycle.Choose(0);
        r.Cycle.Tick(0.1);
        bool one = r.Cycle.Phase == DayPhase.Planning;
        r.Sim.Day++;
        bool lift = DoorQuests.Morning(r.Sim)?.Title == DoorQuests.Of("1c").Title, done = DoorQuests.Morning(r.Sim) == null;
        r.Sim.March.Stations = true;
        r.Sim.March.Done.Add("another");
        Check("doors: the crew bring a new door up by themselves after breakfast, one a morning, never at battle stations", lift && one && yard && done && DoorQuests.Morning(r.Sim) == null, $"{lift} {one} {yard} {done}");
    }

    static void Beds()
    {
        var bad = new List<string>();
        var plan = RoomPlans.All.First(p => p.Door == "2a");
        int room = Rooms.IndexOf("2a");
        var g = TankLayout.Plan[room];
        var single = Art.Tex("props/bunk_hale").GetSize();
        var tower = Art.Tex("props/bunkbed_a").GetSize();
        var feet = plan.Props.Where(p => p.Value.StartsWith("props/room_bed_") || p.Value.StartsWith("props/room_double_")).ToDictionary(p => p.Key, p => p.Value);
        var taken = new HashSet<Vector2I>();
        foreach (var (foot, tile) in feet)
        {
            var head = foot + Vector2I.Up;
            if (g.At(foot) != 'B' || g.At(head) != 'B' || plan.Props[head] != TankArt.Covered) bad.Add($"{tile} is not one by two cells");
            if (!taken.Add(foot) || !taken.Add(head)) bad.Add($"{tile} lies on another bed");
            if (Art.Tex(tile).GetSize() != (tile.Contains("double") ? tower : single)) bad.Add($"{tile} is not the size of a Deck 2 bed");
            if (!new[] { foot + Vector2I.Down, foot + Vector2I.Left, foot + Vector2I.Right, head + Vector2I.Left, head + Vector2I.Right }.Any(g.Walkable)) bad.Add($"{tile}: nobody can get into it");
        }
        int cells = 0;
        for (int y = 0; y < g.Height; y++) for (int x = 0; x < g.Width; x++) if (g.At(x, y) == 'B') cells++;
        int berths = feet.Values.Sum(t => t.Contains("double") ? 2 : 1);
        Check("room 2-A: fifteen real beds, each one by two cells and the size of a Deck 2 bunk, inside the walls, none on another, no two the same",
            bad.Count == 0 && feet.Count == 15 && berths == 20 && cells == 30 && feet.Values.Distinct().Count() == 15 && !plan.Props.Values.Any(v => v.Contains("triple") || v.Contains("tower")), string.Join("; ", bad.Take(4)) + $" {feet.Count} beds, {cells} cells");
    }

    static void Noises()
    {
        var count = Hideout.Kinds.ToDictionary(k => k, _ => 0);
        for (int i = 0; i < 3000; i++) count[Hideout.Kind(i * 7919 + 13)]++;
        Check("yard access: most runs hide two people, some a nest, some a dog, and one run never changes its mind",
            count["people"] is > 1350 and < 1950 && count["nest"] is > 500 and < 1000 && count["hound"] is > 350 and < 850 && Hideout.Kind(4242) == Hideout.Kind(4242), string.Join(" ", count));

        var s = Rich(0);
        var heard = new List<(string name, float db)>();
        var noise = new HideoutNoise();
        void Listen(float seconds, int deck = 2, bool quiet = false) { heard.Clear(); for (float t = 0f; t < seconds; t += 0.1f) noise.Tick(s, deck, 0.1f, quiet, (n, db, _) => heard.Add((n, db))); }
        Listen(120f);
        bool lonely = heard.Count == 0 && Hideout.Listen(s) == null;
        s.March.Done.Add("test");
        Listen(120f);
        bool stirs = heard.Count is >= 3 and <= 9 && Hideout.Listen(s) != null && Card(s, "3c").Options[0].Enabled;
        float near = heard.Max(h => h.db);
        Listen(120f, 0);
        bool fainter = heard.Count > 0 && heard.Max(h => h.db) < near;
        Listen(60f, 2, quiet: true);
        bool held = heard.Count == 0;
        s.March.Stations = true;
        Listen(60f);
        held &= heard.Count == 0;
        s.March.Stations = false;
        s.Story.Flags.Add(Rooms.Flag("3c"));
        Listen(120f);
        Check("yard access: silent until the test is over, then heard now and then, faint on other decks, gone once the door is open", lonely && stirs && fainter && held && heard.Count == 0, $"{lonely} {stirs} {fainter} {held}");

        var sounds = Synth.Build();
        Check("yard access: three sounds of its own on the ambience slider, none of them one of the hull's footfalls",
            HideoutNoise.Cues.All(c => sounds.TryGetValue(c, out var x) && x.Bus == AudioBuses.Ambience && !TankScene.MarchSounds.Contains(c)));

        var bad = new List<string>();
        foreach (string kind in Hideout.Kinds)
        {
            Hideout.Force = kind;
            var n = Rich(1);
            n.Rations = 20f;
            int log = n.Log.Count;
            for (int d = 0; d < 9; d++) { n.Day = 3 + d; Hideout.Night(n); }
            if (n.Log.Count != log + 3 || n.Rations is >= 20f or < 18.5f) bad.Add($"{kind}: {n.Log.Count - log} traces, {n.Rations} rations");
        }
        Check("yard access: whatever it is leaves a trace every third night and never takes more than half a ration", bad.Count == 0, string.Join("; ", bad));
    }

    static void Payoff()
    {
        var bad = new List<string>();
        foreach (string kind in Hideout.Kinds)
        {
            Hideout.Force = kind;
            int options = StoryData.Event("hide_" + kind).Options.Count;
            for (int pick = 0; pick < options; pick++)
            {
                var r = new StoryRig(6300 + pick);
                r.Morning(_ => OrderReply.Defy);
                var s = r.Sim;
                s.March.Done.Add("test"); s.Rations = 40f; s.Water = 80f; s.Ammo = 5f;
                Prepare(s, "3c");
                s.Doors["1c"] = new DoorWork(); // that one can wait
                var shown = r.Play(Card(s, "3c"), 1, pick);
                if (!shown.Contains(StoryData.Event("hide_" + kind).Title)) { bad.Add($"{kind}: the door opens on {string.Join(" / ", shown)}"); continue; }
                bool stay = kind == "people" && pick is 0 or 3 && kind == "people";
                if (s.Guests != (stay ? 2 : 0)) bad.Add($"{kind}/{pick}: {s.Guests} guests");
                for (int d = 0; d < 6 && !r.Over; d++) { r.Night(); if (!r.Over) r.Morning(_ => d % 2 == 0 ? OrderReply.Obey : OrderReply.Defy); }
                if (r.Over) bad.Add($"{kind}/{pick}: the run ended");
            }
        }
        Check("yard access: people, nest or dog, every choice can be made and none of them ends the run", bad.Count == 0, string.Join("; ", bad.Take(5)));

        Hideout.Force = "people";
        TankSim After(int pick)
        {
            var s = Rich(1);
            s.Rations = s.Water = 60f; s.QuotaDays = 3;
            foreach (var c in s.Living) c.Food = c.Water = Share.Normal;
            Hideout.Breach(s).Options[pick].Apply();
            return s;
        }
        var (taken, off, told, hidden) = (After(0), After(1), After(2), After(3));
        int crew = taken.Living.Count();
        Check("last crew: at the table they eat two plates that count against the quota; hidden, two half plates that do not",
            taken.FoodIssue == crew + 2f && taken.WaterIssue == crew + 2f && hidden.FoodIssue == crew + 1f && off.FoodIssue == crew && off.Rations == 57f && told.FoodIssue == crew
            && taken.Story.Due.Any(d => d.id == "3C-AIR") && hidden.Story.Due.Any(d => d.id == "stow_pantry"));
        Check("last crew: reporting them pleases A.E.G.I.S. and costs the crew's trust; taking them in does the reverse",
            told.Compliance > taken.Compliance && told.Living.Where(c => !c.IsCommander).Average(c => c.Trust) < taken.Living.Where(c => !c.IsCommander).Average(c => c.Trust) - 5f);
        var order = StoryData.Order("3C-AIR");
        var sent = After(0);
        Effects.Apply(sent, order.Obey.Effects);
        Effects.Apply(taken, order.Defy.Effects);
        Check("last crew: the order about the air in 3-C takes them away if obeyed, and only then", order.Fits(After(0)) && !order.Fits(off) && sent.Guests == 0 && sent.Story.Due.All(d => d.id is not ("stow_story" or "stow_pantry")) && taken.Guests == 2);

        var help = Rich(4);
        DoorQuests.Debate(help, "1a").Options[0].Apply();
        int alone = DoorQuests.Watches(help, DoorQuests.Way(help, "1a"));
        help.Story.Flags.Add("stow_here");
        help.Hull = 50f;
        Hideout.Night(help);
        Check("last crew: they know these doors: the work takes a watch less, and the hull is mended a little every night", alone == 2 && DoorQuests.Watches(help, DoorQuests.Way(help, "1a")) == 1 && help.Hull == 52f);

        int lift = Rooms.IndexOf("3c");
        string There(TankSim s) => Rooms.At(s, lift, new(1, 5)) is { } f ? Sv.S(f, "id") : "";
        var dog = Rich(1); dog.Story.Flags.Add("hound_kept");
        var nest = Rich(1); nest.Story.Flags.Add("nest_kept");
        Check("yard access: whoever stays is there to be visited, and nobody else is", There(hidden) == "stowaways" && There(dog) == "hound" && There(nest) == "nest" && There(off) == ""
            && Hideout.Shown(hidden).Count() == 2 && Hideout.Shown(dog).Count() == 1 && !Hideout.Shown(off).Any() && new[] { hidden, dog, nest }.SelectMany(Hideout.Shown).All(x => Art.Exists(x.tile)));
    }
}
