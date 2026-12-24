using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;
using IronCoffin.UI;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>Menu launch, pause, radio and save/load checks (the stages after MenuTests).</summary>
public static class InfraTests
{
    static void Esc(Main main) => main.Pause._Input(new InputEventKey { PhysicalKeycode = Key.Escape, Pressed = true });
    static string Print(TankScene t) => Json.Stringify(SaveGame.CaptureRun(t.Run)) + Json.Stringify(t.Capture());

    public static void Launch(Main main)
    {
        Check("menu -> phase 1: NEW RUN boots straight into the 90-second scramble",
            CameFromMenu && main.SceneFilePath == App.GameScene && main.Ship != null && main.Tank == null && main.State.Phase == GamePhase.Scramble
            && Mathf.IsEqualApprox(main.Ship.TimeLeft, 90f));
        var tree = main.GetTree();
        Esc(main);
        Check("pause: [Esc] opens the pause menu and stops the clock", main.Pause.IsOpen && tree.Paused);
        Check("pause: nothing to save during the scramble", !main.Pause.SaveNow());
        Esc(main);
        Check("pause: [Esc] again resumes", !main.Pause.IsOpen && !tree.Paused);
        Esc(main);
        main.Pause.Options.Steppers["fps"](-1);
        Check("pause: Options work in game too", Engine.MaxFps == 30);
        main.Pause.Options.ResetDefaults();
        Esc(main);
    }

    /// <summary>Called at a morning terminal with Okafor and Reyes aboard.</summary>
    public static void Radio(Main main)
    {
        var t = main.Tank;
        var sim = t.Sim;
        var r = t.Radio;
        if (sim.SilentRunning) sim.SetSilentRunning(false);
        TankSmokeTests.ToPlanning(t);
        foreach (var c in t.Crew.Where(c => c.AssignedStation == "radio")) { c.AssignedStation = null; c.OnStation = false; }

        Check("radio: transmissions load from res://data/radio/*.json", RadioData.All.Count >= 8 && RadioData.Errors.Count == 0
            && RadioData.All.All(x => x.Freq >= RadioSet.Min && x.Freq <= RadioSet.Max && x.Text.Length > 10), string.Join("; ", RadioData.Errors));
        var set = t.StationById("radio");
        Check("radio: the comms console is built into Deck 1", set.Deck == 0 && set.Access.All(t.Decks[0].Walkable));
        t.ToggleRadio();
        Check("radio: console opens during planning [T]", t.RadioOpen && !t.CareOpen);
        t.ToggleRadio();

        Check("radio: dial clamps to 88.0 - 148.0 MHz", r.Tune(10f) && Mathf.IsEqualApprox(r.Frequency, 88f) && r.Tune(500f) && Mathf.IsEqualApprox(r.Frequency, 148f));
        float spike = sim.NoiseSpike, heat = sim.Heat;
        r.NewDay();
        r.Tune(104.7f);
        Check("radio: sweeping the band costs a little noise and heat", sim.NoiseSpike > spike && sim.Heat > heat && r.NoiseToday > 0f, $"+{r.NoiseToday} noise");
        Check("radio: tuned to 104.7, a strong carrier", Mathf.IsEqualApprox(r.Frequency, 104.7f) && r.Signal > RadioSet.LockThreshold, $"{r.Signal:0.00}");
        r.Tune(104.9f);
        float off = r.Signal;
        r.Tune(105.4f);
        Check("radio: signal fades into static off the carrier", off > 0f && off < 0.8f && r.Signal == 0f, $"{off:0.00}");
        r.Tune(104.7f);
        int before = r.Log.Count;
        spike = sim.NoiseSpike;
        Intercept hit = null;
        for (int i = 0; i < 90 && hit == null; i++) hit = r.Tick(1f / 30f);
        Check("radio: holding the carrier locks on and files the intercept in the dossier",
            hit?.Tx.Id == "numbers_orders" && r.LockProgress >= 1f && r.Log.Count == before + 1 && r.Log[^1].Day == sim.Day && r.Heard("numbers_orders"));
        Check("radio: locking on is loud (noise risk)", sim.NoiseSpike >= spike + RadioSet.LockNoise - 0.01f);
        for (int i = 0; i < 60; i++) r.Tick(1f / 30f);
        Check("radio: the same transmission is only filed once", r.Log.Count == before + 1);
        var page = sim.Story.Dossier.LastOrDefault(d => d.Kind == "RADIO");
        Check("radio: the intercept is a dossier page: what was heard against what A.E.G.I.S. claims, and it sets a flag", page?.Id == "numbers_orders"
            && page.Source.Contains("104.7") && page.Text.Contains("SEVEN") && page.Claim != "" && page.Note != "" && sim.Story.Has("heard_numbers_orders") && sim.Story.Has("proof_numbers_future"));

        // the crew left outside, each on their own suit frequency
        float suit = RadioData.SuitBand["brandt"];
        r.Tune(suit);
        var (onSuit, strength) = r.Best();
        for (int i = 0; i < 90; i++) r.Tick(1f / 30f);
        var call = sim.Story.Dossier.LastOrDefault(d => d.Kind == "RADIO");
        Check("radio: an abandoned crewmate broadcasts on their own suit frequency, by name, in the words of the stage they have reached",
            onSuit?.Cast == "brandt" && strength >= RadioSet.LockThreshold && call != null && call.Title.Contains("Viktor Brandt") && !call.Text.Contains('{')
            && call.Text.Contains(CrewVoices.Abandoned("brandt", sim.Day, onSuit.DayFrom)[..20]) && CrewVoices.StageOn(sim.Day) == "paranoia", $"{onSuit?.Id} {strength:0.00} day {sim.Day}");
        r.Tune(RadioData.SuitBand["okafor"]);
        Check("radio: nobody broadcasts for a crewmate who is aboard", r.Signal == 0f);

        // weak carrier: needs an operator on the set
        var weak = RadioData.All.First(x => x.Id == "steward_tone");
        r.Tune(weak.Freq);
        for (int i = 0; i < 90; i++) r.Tick(1f / 30f);
        Check("radio: a weak carrier will not hold with nobody at the set", !r.Manned && r.Signal < RadioSet.LockThreshold && !r.Heard(weak.Id), $"{r.Signal:0.00}");
        var okafor = t.Crew.First(c => c.Id == "okafor");
        okafor.Resentment = 0f; okafor.Health = 100f;
        t.Assign(okafor, set);
        Step(t.Tick, 40f, () => okafor.OnStation);
        for (int i = 0; i < 90; i++) r.Tick(1f / 30f);
        Check("radio: with an operator posted the weak carrier locks", r.Manned && r.Heard(weak.Id), $"{r.Signal:0.00}");

        // silent running
        sim.SetSilentRunning(true);
        float f = r.Frequency;
        Check("radio: dead during Silent Running", !r.Powered && !r.Tune(91.3f) && r.Frequency == f && r.Signal == 0f && r.Tick(1f) == null && r.Refusal != "");
        sim.SetSilentRunning(false);

        r.Tune(91.3f);
        for (int i = 0; i < 90; i++) r.Tick(1f / 30f);
        int filed = r.Log.Count;
        TankSmokeTests.ResolveDay(t);
        Check("radio: the dossier is kept across days; the emission tally resets", r.Log.Count == filed && filed >= 4 && sim.Story.Dossier.Count(d => d.Kind == "RADIO") == filed && r.NoiseToday == 0f && r.Log.Any(i => i.Day < sim.Day));
        Check("radio: static eats text until the carrier is clean",
            RadioSet.Garble("HELLO OUT THERE", 1f, 3) == "HELLO OUT THERE" && RadioSet.Garble("HELLO OUT THERE", 0.2f, 3) != "HELLO OUT THERE");
    }

    /// <summary>Called at a morning terminal, straight after Radio().</summary>
    public static void SaveLoad(Main main)
    {
        var t = main.Tank;
        t.Aegis.Live = true; // a loaded run always has the story switched on, so the control run must too
        t.Cycle.StoryChance = 0.45f;
        var saved = SaveGame.Read();
        Check("save: autosave written at the start of the day", saved != null && Sv.I(saved, "day") == t.Sim.Day && Sv.S(saved, "phase") == "Morning", SaveGame.LastError);
        string order = t.Aegis.Pending?.Code ?? "";
        string comms = t.Aegis.MorningComms;
        Check("continue: resumes at the morning terminal with the day's order unanswered",
            main.ContinueRun() && main.Continued && main.Tank != t && main.Tank.Cycle.Phase == DayPhase.Morning && (main.Tank.Aegis.Pending?.Code ?? "") == order
            && main.Tank.Aegis.AwaitingReply == t.Aegis.AwaitingReply && main.Tank.Aegis.MorningComms == comms);
        t = main.Tank;

        // ---- mid-breakfast ----
        if (t.Aegis.AwaitingReply) t.Aegis.Answer(OrderReply.Defy);
        t.Cycle.CloseTerminal();
        Step(t.Tick, 40f, () => t.Sim.Living.All(c => !c.IsMoving));
        var b = t.Cycle.Briefing;
        b.Answer(b.Current, 0);
        string table = string.Join("|", b.Lines.Select(l => $"{l.Who.Id}:{l.Topic}:{l.Outcome}"));
        Esc(main);
        Check("save: manual Save from the pause menu", main.Pause.SaveNow() && main.Pause.Status.Contains("SAVED"), main.Pause.Status);
        Esc(main);
        main.ContinueRun();
        var t2 = main.Tank;
        Check("continue: resumes mid-breakfast with the same lines and answers", t2.Cycle.Phase == DayPhase.Briefing
            && string.Join("|", t2.Cycle.Briefing.Lines.Select(l => $"{l.Who.Id}:{l.Topic}:{l.Outcome}")) == table && t2.Cycle.Briefing.Unanswered == b.Unanswered, table);
        t = t2;
        while (t.Cycle.Briefing.Current is { } line) t.Cycle.Briefing.Answer(line, 0);
        t.Cycle.EndBriefing();

        // ---- planning: a busy state ----
        var sim = t.Sim;
        var okafor = t.Crew.First(c => c.Id == "okafor");
        var reyes = t.Crew.First(c => c.Id == "reyes");
        t.CareOpen = false;
        t.SetDeck(0);
        reyes.Resentment = 20f; reyes.Health = 100f; reyes.Food = Share.Extra; reyes.Shift = ShiftKind.Night; reyes.Hygiene = 33.25f;
        t.Assign(reyes, t.StationById("reactor"));
        t.Assign(t.Crew.First(c => c.IsSteward), t.StationById("scope"));
        Step(t.Tick, 60f, () => t.Crew.All(c => !c.IsMoving));
        sim.SetCare(CareKind.Shower, okafor, toggle: false);
        sim.Promises.Add(new Promise { To = reyes, Text = "the core manned", Rule = "station:reactor" });
        sim.Compliance = 37.5f; sim.Hull = 81f; sim.Pucks = 9f; sim.Batteries = 2f; sim.QuotaDays = 2;
        t.Radio.SetFrequency(121.5f);
        // the story so far
        sim.ShiftAlignment(-40f);
        sim.Story.Flags.Add("proof_air"); sim.Story.Pressure = 7.5f; sim.Story.Stage = StewardStage.Logging;
        sim.Story.Schedule("supply_drop_small", sim.Day + 1); sim.Story.Schedule("44-ECHO", sim.Day + 2);
        sim.Story.AddFriction("okafor", "reyes", 44f);
        sim.FileRecord("LOG", "test_page", "SOURCE", "Title", "Text", "Claim", "Note");
        sim.SuitDays = 2; sim.PackedDay = sim.DrilledDay = sim.Day;
        sim.Gunlog.Add(new Shot(sim.Day, 1, "mortar", 0.6f, false, 1f, 0f, 16f, 77f, 87f, "MISS"));
        sim.Recent.Add("impact");
        sim.Story.Flags.Add(Rooms.Flag("2b")); sim.RoomUses["2b:piano"] = sim.Day; sim.RoomUses["2b:table"] = 1;
        Check("save: somebody has been talked to today", sim.Talks.Ask(sim, reyes, "aegis") != null);
        t.ToggleScope();
        var fix = t.Scope.Visible().First();
        t.Scope.Point(fix.Bearing);
        for (int i = 0; i < 90; i++) t.Scope.Tick(1f / 30f);
        t.CloseScope();
        sim.Threat.Active = true; sim.Threat.Distance = 77f; sim.Threat.Kind = "UNKNOWN MASS";
        sim.Sights.Moved(stop: false); sim.Sights.Mark(); sim.Sights.Fired("mortar"); // half laid, one tube empty
        TankSmokeTests.Answer(t); // nothing open
        t.Use(t.StationById("hullhatch"));
        TankSmokeTests.Answer(t, 1, 0);
        Check("save: written during planning", SaveGame.Write(t), SaveGame.LastError);
        string want = Print(t);
        main.ContinueRun();
        var n = main.Tank;
        t.DayStarted = () => t.Capture(); // the old scene runs on below as the control: same autosave re-seed, but only the loaded one writes the file
        string got = Print(n);
        Check("save/load: round trip restores the whole Phase 2 state exactly", got == want, FirstDifference(want, got));
        var ns = n.Sim;
        Check("save/load: day, phase and deck toggle", ns.Day == sim.Day && n.Cycle.Phase == DayPhase.Planning && n.CurrentDeck == 0);
        var nReyes = n.Crew.First(c => c.Id == "reyes");
        Check("save/load: crew stats, plates, shifts and posts", n.Crew.Count == t.Crew.Count && nReyes != reyes && nReyes.Food == Share.Extra && nReyes.Shift == ShiftKind.Night
            && nReyes.Hygiene == 33.25f && nReyes.AssignedStation == "reactor" && nReyes.Forced == reyes.Forced && nReyes.Zone == reyes.Zone && nReyes.OnStation && nReyes.Deck == 2 && ns.Staffed("reactor"));
        Check("save/load: suit filters, the packed shell, the drill and who has been talked to today", ns.SuitDays == 2 && ns.PackedDay == sim.PackedDay && ns.DrilledDay == sim.DrilledDay && ns.Drilled && ns.Talks.Ask(ns, nReyes, "aegis") == null);
        Check("save/load: the gunnery log and yesterday's news on people's faces", ns.Gunlog.Shots.Count == sim.Gunlog.Shots.Count && ns.Gunlog.Shots[^1] == sim.Gunlog.Shots[^1]
            && ns.Gunlog.Of("mortar").Shots == 1 && ns.Recent.SetEquals(sim.Recent) && ns.Recent.Contains("impact"));
        var nSteward = n.Crew.First(c => c.IsSteward);
        Check("save/load: Steward battery, oil and post", nSteward.Battery == t.Crew.First(c => c.IsSteward).Battery && nSteward.AssignedStation == "scope" && ns.Staffed("scope"));
        Check("save/load: inventory", ns.Pucks == 9f && ns.Batteries == 2f && ns.Rations == sim.Rations && ns.Water == sim.Water && ns.Coolant == sim.Coolant
            && n.Run.BankedCount("puckcrate") == 1);
        Check("save/load: A.E.G.I.S. flags and Compliance", ns.Compliance == sim.Compliance && sim.Compliance < 37.5f && ns.QuotaDays == 2 && n.Aegis.Obeyed == t.Aegis.Obeyed
            && n.Aegis.Defied == t.Aegis.Defied && n.Aegis.Deferred == t.Aegis.Deferred && (n.Aegis.Pending?.Code ?? "") == (t.Aegis.Pending?.Code ?? ""));
        Check("save/load: radio intercepts and dial", n.Radio.Log.Count == t.Radio.Log.Count && n.Radio.Heard("numbers_orders") && Mathf.IsEqualApprox(n.Radio.Frequency, 121.5f)
            && n.Radio.Log.Select(i => i.Day).SequenceEqual(t.Radio.Log.Select(i => i.Day)));
        Check("save/load: abandoned crew are still abandoned", n.Run.Abandoned.Select(c => c.Id).OrderBy(x => x).SequenceEqual(new[] { "ashdown", "brandt", "kessler", "novak", "pereira", "rook", "tanaka", "volkova" }));
        Check("save/load: alignment, flags, Steward stance, grudges and scheduled consequences", ns.Story.Alignment == sim.Story.Alignment && ns.Story.Track == Track.Defiant
            && ns.Story.Has("proof_air") && ns.Story.Has("hatch_opened") && ns.Story.Flags.SetEquals(sim.Story.Flags) && ns.Story.Stage == StewardStage.Logging
            && ns.Story.Pressure == sim.Story.Pressure && ns.Story.FrictionOf("okafor", "reyes") == 44f && ns.Story.Due.SequenceEqual(sim.Story.Due)
            && ns.Story.Due.Any(d => d.id == "44-BREACH"));
        Check("save/load: the dossier (orders, radio, periscope, hatch), periscope battery and the day's hatch use", ns.Story.Dossier.Count == sim.Story.Dossier.Count
            && ns.Story.Dossier.Select(d => d.Kind + d.Id + d.Text).SequenceEqual(sim.Story.Dossier.Select(d => d.Kind + d.Id + d.Text))
            && new[] { "RADIO", "SCOPE", "HATCH", "LOG" }.All(k => ns.Story.Dossier.Any(d => d.Kind == k))
            && n.Scope.Charge == t.Scope.Charge && n.Scope.Charge < 100f && n.Hatch.OpenedDay == sim.Day && n.Hatch.Refusal != "");
        Check("save/load: care slots, promises and the tracked contact", ns.Care.Of(CareKind.Shower).Any(c => c.Id == "okafor") && ns.Promises.Count == sim.Promises.Count
            && ns.Promises.Any(p => p.To == nReyes) && ns.Threat.Active && ns.Threat.Distance == 77f && ns.Threat.Kind == "UNKNOWN MASS"
            && ns.Sights is { Marked: true, Plotted: false, Aim: Aim.Radar } && !ns.Sights.Loaded("mortar") && ns.Sights.Loaded("cannon"));

        Check("save/load: an opened room is still open, joined to its deck, and remembers what was used", Rooms.Open(ns, "2b") && !Rooms.Open(ns, "1a") && ns.RoomUses.Count == 2 && ns.RoomUses["2b:piano"] == sim.Day
            && n.Decks[1].Links.Count == 1 && n.Decks[0].Links.Count == 0);

        // ---- the loaded run and the run that was never interrupted play out the same day ----
        foreach (var scene in new[] { t, n }) { scene.Cycle.WatchDelay = 0f; scene.Cycle.BroadcastChance = 0.5f; scene.Cycle.StoryChance = 0.45f; scene.Sim.ContactChance = 0.3f; }
        TankSmokeTests.ResolveDay(t);
        TankSmokeTests.ResolveDay(n);
        want = Print(t); got = Print(n);
        Check("save/load: the loaded run resolves the next day identically (same dice)", want == got && ns.Day == sim.Day && n.Cycle.Phase == DayPhase.Morning,
            FirstDifference(want, got));
        Check("save/load: both runs are sent the same order and the same delivery the next morning", (n.Aegis.Pending?.Id ?? "-") == (t.Aegis.Pending?.Id ?? "-")
            && n.Aegis.Pending != null && n.Aegis.Traffic.SequenceEqual(t.Aegis.Traffic) && n.Aegis.Traffic.Any(l => l.StartsWith("SUPPLY CHUTE")), n.Aegis.Pending?.Id ?? "none");
        Check("save: refused while a watch is resolving", !Refused(n));

        // ---- the menu ----
        var menu = new MainMenu();
        main.AddChild(menu);
        Check("menu: CONTINUE is enabled once a valid save exists", !menu.ContinueKey.Disabled && SaveGame.HasValidSave);
        menu.Free();
        using (var f = FileAccess.Open(SaveGame.Path, FileAccess.ModeFlags.Write)) f.StoreString("{ \"version\": 2, \"run\": {");
        Check("save: a damaged file is rejected, CONTINUE stays off", !SaveGame.HasValidSave && !main.ContinueRun() && main.Tank == n);
        using (var f = FileAccess.Open(SaveGame.Path, FileAccess.ModeFlags.Write)) f.StoreString("{ \"version\": 99, \"run\": {}, \"tank\": {} }");
        Check("save: a file from another version is rejected", !SaveGame.HasValidSave);
        SaveGame.Delete();
    }

    /// <summary>Start resolving a day and try to save in the middle of it; then finish the day.</summary>
    static bool Refused(TankScene t)
    {
        TankSmokeTests.ToPlanning(t);
        t.Cycle.WatchDelay = 5f;
        t.EndDay();
        t.Tick(0.1);
        bool wrote = SaveGame.Write(t);
        t.Cycle.WatchDelay = 0f;
        return wrote;
    }

    static string FirstDifference(string a, string b)
    {
        if (a == b) return "";
        int i = 0;
        while (i < a.Length && i < b.Length && a[i] == b[i]) i++;
        int from = Mathf.Max(0, i - 60);
        return $"at {i}: ...{a[from..Mathf.Min(a.Length, i + 40)]}  VS  ...{b[from..Mathf.Min(b.Length, i + 40)]}";
    }
}
