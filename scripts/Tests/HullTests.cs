using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;
using IronCoffin.UI;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>v0.13: the hull is a hull (tapered, mirrored, never a box), the forward screen only knows what the radar knows, faces follow
/// the person behind them and fall back to the approved portrait, the two Stewards show different optics, and every shot is written down.</summary>
public static class HullTests
{
    public static void Pure()
    {
        Shape();
        Screen();
        Moods();
        Faces();
        Units();
        Gunnery();
    }

    static void Shape()
    {
        var decks = TankLayout.BuildDecks();
        var bad = new List<string>();
        for (int d = 0; d < decks.Count; d++)
        {
            var g = decks[d];
            var ring = HullForm.Outline(d);
            if (ring.Any(p => !ring.Any(q => q.DistanceTo(new Vector2(2f * HullForm.Keel - p.X, p.Y)) < 0.01f))) bad.Add($"deck {d + 1}: the armour is not the same on both sides");
            float bow = HullForm.Beam(d, 0f), waist = HullForm.Beam(d, 9f), stern = HullForm.Beam(d, 17f);
            if (!(bow > 0f && bow < waist - 3f && stern < waist && stern > bow)) bad.Add($"deck {d + 1}: beam {bow:0.#} / {waist:0.#} / {stern:0.#} is not a prow, a waist and a stern");
            var rows = Enumerable.Range(0, g.Height).Select(y => Enumerable.Range(0, g.Width).Where(x => g.At(x, y) != ' ').ToList()).Where(r => r.Count > 0).ToList();
            if (rows.Select(r => r.Count).Distinct().Count() < 4 || rows[0].Count >= rows[rows.Count / 2].Count) bad.Add($"deck {d + 1}: the plan is a box");
            if (rows.Any(r => Mathf.Abs(r.Min() + r.Max() - 2f * HullForm.Keel) > 0.01f)) bad.Add($"deck {d + 1}: the plan is not centred on the keel");
            for (int y = 0; y < g.Height; y++)
            for (int x = 0; x < g.Width; x++)
                if (g.At(x, y) != ' ' && !Geometry2D.IsPointInPolygon(new Vector2(x, y), ring)) bad.Add($"deck {d + 1}: ({x},{y}) is outside the armour");
        }
        Check("hull: every deck is a tapered, mirrored hull (narrow prow, wide waist, stern), never a box, and the armour encloses every wall", bad.Count == 0, string.Join("; ", bad.Take(4)));
        var lifts = decks.Select(g => g.PropBounds('L')).ToList();
        Check("hull: the lift shaft is in the same place on all three decks", lifts.Distinct().Count() == 1);
        Check("hull: both main guns stand out past the bow, one a side", HullForm.Barrels.Length == 2 && HullForm.Barrels.All(b => b.to.Y < 0f)
            && Mathf.IsEqualApprox(HullForm.Barrels[0].to.X + HullForm.Barrels[1].to.X, 2f * HullForm.Keel));
    }

    static void Screen()
    {
        var deck = TankLayout.BuildDecks()[TankLayout.ScreenDeck];
        var cells = Enumerable.Range(TankLayout.ScreenFrom, TankLayout.ScreenTo - TankLayout.ScreenFrom + 1).Select(x => new Vector2I(x, TankLayout.ScreenRow)).ToList();
        Check("screen: the forward screen is a slit in the bow wall of Deck 1: wall cells, on the keel, with deck to stand on in front of it",
            cells.All(c => deck.At(c.X, c.Y) == '#' && TankLayout.IsScreen(TankLayout.ScreenDeck, c) && deck.Walkable(c + Vector2I.Down))
            && Mathf.IsEqualApprox(TankLayout.ScreenFrom + TankLayout.ScreenTo, 2f * HullForm.Keel) && !TankLayout.IsScreen(1, cells[0]) && !TankLayout.IsScreen(2, cells[0]));
        var r = new StoryRig(7171);
        var s = r.Sim;
        var manned = new HashSet<string>();
        s.StaffCount = id => manned.Contains(id) ? 1 : 0;
        s.Threat.Active = true; s.Threat.Bearing = 40f; s.Threat.Distance = 55f;
        var blind = ForwardScreen.Feed(s);
        string unseen = string.Join(" ", ForwardScreen.Caption(s));
        manned.Add("radar");
        var hot = ForwardScreen.Feed(s);
        string seen = ForwardScreen.Caption(s).reading;
        s.Threat.Active = false;
        var clear = ForwardScreen.Feed(s);
        s.SetSilentRunning(true);
        Check("screen: it shows what the radar knows and no more (snow with nobody on the radar, wireframe when clear, thermal on a contact, shutters down in Silent Running)",
            blind == ScreenFeed.NoSignal && !unseen.Contains("040") && !unseen.Contains("55") && hot == ScreenFeed.Thermal && seen == "040 / 55" && clear == ScreenFeed.Wireframe
            && ForwardScreen.Feed(s) == ScreenFeed.Shut, $"{blind} {hot} {clear} '{unseen}' '{seen}'");
        Check("screen: a bearing falls across the glass, dead ahead in the middle", ForwardScreen.Across(0f) == 0.5f && ForwardScreen.Across(45f) > 0.5f && ForwardScreen.Across(315f) < 0.5f
            && ForwardScreen.Across(180f) is >= 0.06f and <= 0.94f);
    }

    static void Calm(TankSim s)
    {
        foreach (var c in s.Humans) { c.Stress = 20f; c.Health = 100f; c.Hunger = c.Thirst = c.Fatigue = 20f; c.Hygiene = 80f; c.Trust = 60f; c.Resentment = 0f; }
        s.Recent.Clear(); s.Overnight.Clear();
        s.LastReply = () => null;
        foreach (var a in s.Humans) foreach (var b in s.Humans) if (string.CompareOrdinal(a.Id, b.Id) < 0) s.Story.AddFriction(a.Id, b.Id, -200f);
    }

    static void Moods()
    {
        var r = new StoryRig(8181);
        var s = r.Sim;
        var reyes = r.Who("reyes"); var novak = r.Who("novak"); var boss = s.Humans.First(c => c.IsCommander);
        MoodSense.Reading Read(CrewMember c, Action<CrewMember> set) { Calm(s); set(c); return MoodSense.Of(s, c); }
        Check("mood: fed, rested and trusted reads CONTENT; an ordinary hard day reads STEADY", Read(reyes, _ => { }).Mood == CrewMood.Content && Read(reyes, c => c.Stress = 45f).Mood == CrewMood.Steady);
        var hungry = Read(reyes, c => c.Hunger = 85f); var tired = Read(reyes, c => { c.Stress = 55f; c.Fatigue = 95f; });
        Check("mood: stress reads STRESSED, going without reads UPSET, and each names its cause", Read(reyes, c => c.Stress = 70f) == new MoodSense.Reading(CrewMood.Stressed, "nerves")
            && hungry == new MoodSense.Reading(CrewMood.Upset, "hunger") && Read(reyes, c => c.Thirst = 90f).Cause == "thirst" && tired == new MoodSense.Reading(CrewMood.Stressed, "fatigue"), $"{hungry} {tired}");
        Check("mood: resentment and lost trust read ANGRY", Read(reyes, c => c.Resentment = 60f) == new MoodSense.Reading(CrewMood.Angry, "resentment") && Read(reyes, c => { c.Resentment = 45f; c.Trust = 10f; }).Mood == CrewMood.Angry);
        Check("mood: past breaking point reads FRACTURED, whatever else is true", Read(reyes, c => { c.Stress = 95f; c.Resentment = 90f; }).Mood == CrewMood.Fractured && Read(reyes, c => { c.Stress = 72f; c.Fatigue = 100f; c.Health = 20f; }).Mood == CrewMood.Fractured);

        // this morning's order, taken by belief
        var rebel = s.Humans.First(c => !c.IsCommander && TankSim.Lean(c.Belief) <= -0.5f); var loyal = s.Humans.First(c => !c.IsCommander && TankSim.Lean(c.Belief) >= 0.5f);
        MoodSense.Reading After(CrewMember c, OrderReply reply) { Calm(s); c.Resentment = 38f; s.LastReply = () => reply; return MoodSense.Of(s, c); }
        Check("mood: an order obeyed angers those who hate the system, an order defied angers those who serve it, and not the other way round",
            After(rebel, OrderReply.Obey).Mood == CrewMood.Angry && After(rebel, OrderReply.Defy).Mood != CrewMood.Angry && After(loyal, OrderReply.Defy).Mood == CrewMood.Angry && After(loyal, OrderReply.Obey).Mood != CrewMood.Angry,
            $"{rebel.Id} {After(rebel, OrderReply.Obey)} / {loyal.Id} {After(loyal, OrderReply.Defy)}");

        // yesterday's news is still on their faces after breakfast has cleared it from the table
        Calm(s); reyes.Stress = 52f;
        var before = MoodSense.Of(s, reyes);
        s.Recent.Add("impact");
        var shaken = MoodSense.Of(s, reyes);
        s.Recent.Clear(); s.Recent.Add("exile");
        var grieving = MoodSense.Of(s, reyes);
        Check("mood: a hull impact frightens and somebody put out through the hatch grieves", before.Mood == CrewMood.Steady && shaken == new MoodSense.Reading(CrewMood.Stressed, "impact") && grieving.Cause == "exile" && grieving.Mood != CrewMood.Steady, $"{before} {shaken} {grieving}");
        Calm(s); s.Overnight.Add("hatch"); r.Cycle.Briefing.Build();
        Check("mood: breakfast clears the night's news from the table but not from the faces", s.Overnight.Count == 0 && s.Recent.Contains("hatch"));

        Calm(s); novak.Stress = 40f; s.Recent.Add("steward");
        var secret = MoodSense.Of(s, novak);
        bool quiet = s.Humans.All(c => !MoodSense.Why(s, c).Contains("Steward", StringComparison.OrdinalIgnoreCase));
        s.DiscoverStewards();
        var known = MoodSense.Of(s, novak);
        Check("mood: nobody's face or file gives the Stewards away before they are found; afterwards Novak cannot hide it", secret.Mood != CrewMood.Stressed && quiet && known == new MoodSense.Reading(CrewMood.Stressed, "steward")
            && MoodSense.Why(s, novak).Contains("Steward"), $"{secret} {known}");

        Calm(s); boss.Resentment = 100f; boss.Trust = 0f; s.LastReply = () => OrderReply.Obey;
        Check("mood: the Commander is never angry with the Commander", MoodSense.Of(s, boss).Mood is CrewMood.Content or CrewMood.Steady);
        var words = new List<string>();
        foreach (var c in s.Humans.Where(c => !c.IsCommander))
            foreach (Action<CrewMember> set in new Action<CrewMember>[] { _ => { }, c => c.Stress = 50f, c => c.Stress = 75f, c => c.Hunger = 90f, c => c.Resentment = 80f, c => c.Stress = 99f, c => { c.Health = 20f; }, c => c.Hygiene = 0f })
            { var m = Read(c, set); words.Add($"{MoodSense.Label(s, c)}|{MoodSense.Why(s, c)}"); if (MoodSense.Label(s, c) != m.Mood.ToString().ToUpper()) words.Add("|"); }
        Check("mood: every reading has a word for the card and a sentence for the file, with its names filled in", words.All(w => w.Split('|') is [{ Length: > 3 }, { Length: > 8 }] && !w.Contains('{')) && words.Select(w => w.Split('|')[0]).Distinct().Count() == 6,
            words.FirstOrDefault(w => w.Contains('{') || w.Split('|').Length != 2 || w.Split('|')[1].Length <= 8) ?? "");
        reyes.Health = 0f;
        Check("mood: the dead have no mood", MoodSense.Label(s, reyes) == "DEAD" && MoodSense.Why(s, reyes) == "");
    }

    static void Faces()
    {
        var people = CrewRoster.Crewmates().Append(CrewRoster.Commander()).ToList();
        var moods = Enum.GetValues<CrewMood>();
        var bad = new List<string>();
        foreach (var c in people)
            foreach (var m in moods)
            {
                string face = MoodArt.FaceOf(c, m);
                if (!Art.Exists(face) || Art.Tex(face).GetSize() != new Vector2(128, 128)) bad.Add($"{c.Id}/{m}: no 128px picture");
                else if (m == CrewMood.Steady != (face == Art.PortraitOf(c))) bad.Add($"{c.Id}/{m}: shows {face}");
            }
        Check("faces: all nine people have five painted moods beside the approved portrait, which is STEADY", people.Count == 9 && bad.Count == 0, string.Join("; ", bad.Take(4)));
        var stranger = new CrewMember { Id = "nobody_yet", Name = "New Hand", Color = Colors.Gray };
        Check("faces: a mood nobody has painted falls back to the person's portrait, never to a blank", moods.All(m => MoodArt.FaceOf(stranger, m) == Art.PortraitOf(stranger))
            && CrewRoster.Stewards().All(u => moods.All(m => MoodArt.FaceOf(u, m) == Art.PortraitOf(u))));
        Check("faces: six moods, six colours", moods.Select(MoodPortrait.Tone).Distinct().Count() == 6);
    }

    static void Units()
    {
        var r = new StoryRig(9191);
        var s = r.Sim;
        var (cantor, warden) = (s.Cantor, s.Warden);
        bool off = MoodSense.Of(s, cantor, false) == UnitState.Off;
        s.DiscoverStewards(); s.ActivateStewards();
        var seen = new List<UnitState> { MoodSense.Of(s, cantor, true), MoodSense.Of(s, cantor, false) };
        foreach (var stage in new[] { StewardStage.Logging, StewardStage.Interfering, StewardStage.Lockdown }) { s.Story.Stage = stage; seen.Add(MoodSense.Of(s, cantor, false)); }
        s.Story.Stage = StewardStage.Docile; cantor.Battery = 12f;
        seen.Add(MoodSense.Of(s, cantor, false));
        s.Story.Stage = StewardStage.Interfering;
        bool angryFirst = MoodSense.Of(s, cantor, false) == UnitState.Interfering;
        cantor.Dormant = true;
        seen.Add(MoodSense.Of(s, cantor, false));
        Check("units: a Steward's optic shows power first (off, booting, low, flat), then its stage; a hostile unit looks hostile even on a low battery", off && angryFirst
            && seen.SequenceEqual(new[] { UnitState.Boot, UnitState.Docile, UnitState.Logging, UnitState.Interfering, UnitState.Lockdown, UnitState.Low, UnitState.Flat }), string.Join(" ", seen));
        s.Story.Stage = StewardStage.Logging; s.Story.WardenDrift = 1; cantor.Dormant = false; cantor.Battery = 90f;
        Check("units: WARDEN's optic follows WARDEN's own stage, not CANTOR's", MoodSense.Of(s, cantor, false) == UnitState.Logging && MoodSense.Of(s, warden, false) == UnitState.Interfering);
        var states = Enum.GetNames<UnitState>().Select(n => n.ToLowerInvariant()).ToList();
        var c = states.Select(st => StewardData.Of(cantor.Id).State(st)).ToList(); var w = states.Select(st => StewardData.Of(warden.Id).State(st)).ToList();
        Check("units: the two never show the same status word; CANTOR's are capitals, WARDEN's never are", !c.Select(x => x.label.ToUpper()).Intersect(w.Select(x => x.label.ToUpper())).Any()
            && c.All(x => x.label == x.label.ToUpper() && x.note == x.note.ToUpper()) && w.All(x => x.label != x.label.ToUpper() && x.note != x.note.ToUpper()));
        Check("units: eight states, three lamp colours and a dead one", Enum.GetValues<UnitState>().Select(MoodPortrait.Tone).Distinct().Count() == 4 && MoodPortrait.Tone(UnitState.Docile) != MoodPortrait.Tone(UnitState.Lockdown));
    }

    static void Gunnery()
    {
        Check("gunnery: the numbers file is sound, the second cannon borrows the first one's, and reading it again changes nothing", GunTable.Check().Count == 0 && GunTable.N("cannon2", "noise") == GunTable.N("cannon", "noise")
            && GunTable.N("cannon", "noise") > 0f && GunTable.Reload() == "" && TankSim.MortarRange == GunTable.N("mortar", "range_min"), string.Join("; ", GunTable.Check().Take(3)));
        var r = new StoryRig(4343);
        r.Morning(_ => OrderReply.Defy);
        var s = r.Sim;
        var manned = new HashSet<string> { "radar", "scope" };
        s.StaffCount = id => manned.Contains(id) ? 1 : 0;
        var log = s.Gunlog;
        GameEvent Card(float range) { s.Noise = 15f; s.NoiseSpike = 0f; s.Threat.Active = true; s.Threat.Kind = "ENEMY WALKER"; s.Threat.Distance = range; s.Threat.Bearing = 90f; s.Events.Clear(); s.ResolveThreat(); return s.Events.LastOrDefault(); }
        GameEvent Contact() { s.Threat.Active = false; s.ContactChance = 1f; s.Events.Clear(); s.ResolveThreat(); s.Threat.Bearing = 90f; return s.Events.Last(); }
        void Clear() { for (int i = 0; i < 6 && r.Cycle.Phase == DayPhase.Event; i++) r.Cycle.Choose(r.Cycle.Current.Options.FindLastIndex(o => o.Enabled)); }
        void Pick(GameEvent card, string label) { r.Cycle.Interrupt(card); r.Cycle.Choose(card.Options.FindIndex(o => o.Label.Contains(label))); }

        s.Shells = 20f; s.Ammo = 20f;
        float odds = s.HitChance;
        int fired = 0;
        for (; fired < 12; fired++) { s.Threat.Active = true; s.Threat.Distance = 70f; s.Fire(); }
        var gun = log.Of("cannon");
        Check("gunnery: every main-gun shot is written down with its odds, its cost and where the contact ended up", gun.Shots == 12 && gun.Shells == 12f && s.Shells == 8f && Mathf.IsEqualApprox(gun.Promised, odds * 12f)
            && gun.Hits == log.Shots.Count(x => x.Hit) && gun.Kills == gun.Hits && gun.Hits is > 0 and < 12 && log.Shots.All(x => x.From == 70f && (x.Hit ? x.To == -1f && x.Result == "HIT" : x.To == 60f && x.Result == "MISS")),
            $"{gun.Shots} shots {gun.Hits} hits, {gun.Actual} against {gun.Expected}");
        manned.Remove("scope"); manned.Add("cannon2");
        s.Threat.Active = true; s.Fire();
        Check("gunnery: the gun that fired is the one somebody is standing at", log.Shots[^1].Weapon == "cannon2" && log.Of("cannon2").Shots == 1 && Mathf.IsEqualApprox(log.Shots[^1].Chance, GunTable.N("cannon", "chance_breech")));

        manned.Clear(); manned.UnionWith(new[] { "radar", "cannon", "cannon2", "mortar" });
        var contact = Contact();
        Pick(contact, "FIRE BOTH GUNS");
        var after = r.Cycle.Current;
        Check("gunnery: firing from a card shows the after-action line under the outcome, then carries on", log.Shots[^1] is { Weapon: "salvo", Shells: 2f } && after != null && after.Body.Contains("AFTER ACTION  BOTH GUNS") && after.Body.Contains("2 shells")
            && after.Options.Count == 1, after?.Body ?? "no card");
        r.Cycle.Choose(0);
        Pick(Contact(), "MORTAR");
        Clear();
        Check("gunnery: the mortar is logged, and a miss drives the contact off", log.Shots[^1].Weapon == "mortar" && log.Shots[^1].Shells == 1f && (log.Shots[^1].Hit ? log.Shots[^1].Kill : log.Shots[^1].To == Mathf.Min(115f, log.Shots[^1].From + 10f)), log.Shots[^1].AfterAction);
        Pick(Contact(), "HOLD");
        Check("gunnery: a card answered without shooting shows no after-action line", r.Cycle.Phase == DayPhase.Planning);

        manned.Clear(); manned.Add("mines");
        float ammo = s.Ammo;
        Card(40f);
        var mine = log.Shots[^1];
        manned.Clear(); manned.Add("mgstar");
        Card(40f);
        var burst = log.Shots[^1];
        manned.Clear(); manned.Add("mgbelly"); manned.Add("torpedo");
        var impact = Card(5f);
        var belly = log.Shots[^1];
        Check("gunnery: mines, the side bolters and the belly gun log what they did by themselves during a watch", mine is { Weapon: "mines", Ammo: 2f, From: 40f, To: 65f, Chance: 1f } && burst is { Weapon: "bolters", From: 40f, To: 54f }
            && belly is { Weapon: "mgbelly", Result: "HULL SAVED 6%" } && s.Ammo == ammo - 4f, $"{mine?.AfterAction} / {burst?.AfterAction} / {belly?.AfterAction}");
        float hull = s.Hull;
        Pick(impact, "TORPEDO");
        Clear();
        Check("gunnery: the torpedo is logged with its two shells; the hull pays for it", log.Shots[^1] is { Weapon: "torpedo", Shells: 2f } && log.Of("torpedo").Shots == 1 && s.Hull == hull - GunTable.N("torpedo", "hull_cost"));
        Pick(Card(5f), "RAKE");
        Clear();
        Check("gunnery: raking the hull is logged against the gun that did it", log.Shots[^1] is { Weapon: "mgbelly", Ammo: 1f } && log.Shots[^1].Result is "TORN OFF" or "LET GO");

        var copy = new GunLog();
        copy.Restore(log.Capture());
        Check("gunnery: the log and its totals survive a save, and only the last 40 shots are kept", Json.Stringify(copy.Capture()) == Json.Stringify(log.Capture()) && copy.Of("cannon").Shots == 12 && copy.Shots.Count == log.Shots.Count
            && log.Shots.Count <= GunLog.Keep && GunTable.Weapons.All(wp => s.Ready(wp.id).say != ""));
    }

    /// <summary>Called during planning on day 1, before the Stewards are found: the portraits and the gunnery log through the real scene.</summary>
    public static void InTank(TankScene t)
    {
        var bar = t.GetChildren().OfType<TankHud>().First().FindChildren("*", "PanelContainer", true, false).OfType<CrewBar>().Last(b => !b.IsQueuedForDeletion());
        var mate = t.Crew.First(c => c.IsHuman && !c.IsCommander && !c.IsDead);
        var picture = bar.Pictures[mate] as MoodPortrait;
        float keep = mate.Stress;
        mate.Stress = 96f;
        picture?._Process(0.3);
        string broken = picture?.Face ?? "";
        mate.Stress = 20f; float anger = mate.Resentment; mate.Resentment = 0f;
        picture?._Process(0.3);
        string calm = picture?.Face ?? "";
        (mate.Stress, mate.Resentment) = (keep, anger);
        picture?._Process(0.3);
        Check("portraits: the card in the crew strip changes face with the person, and back again", bar.Pictures.Values.All(p => p is MoodPortrait) && broken == $"people/moods/{mate.Id}_fractured" && calm != broken, $"{broken} / {calm}");

        var open = new List<string>();
        int keepDeck = t.CurrentDeck;
        for (int d = 0; d < 3; d++)
        {
            t.SetDeck(d);
            var view = t.View.Open(t.GetViewportRect().Size);
            foreach (var s in t.Stations.Where(s => s.Deck == d))
            {
                var at = Iso.ToScreen(s.Hero.Length > 0 ? s.Hero[0] : s.Access[0]);
                if (!view.HasPoint(at) || s.Hero.Length == 0) continue;
                if (TankSigns.Under(t, at) is not { } callout || !callout.Text.StartsWith(t.StationName(s)) || !view.Grow(1f).Encloses(callout.Plate)) open.Add($"deck {d + 1} {s.Id}");
            }
        }
        t.SetDeck(keepDeck);
        Check("signs: pointing at any station opens its name and state, clear of the side panels", open.Count == 0, string.Join("; ", open));

        var panel = t.GetChildren().OfType<GunneryPanel>().First();
        bool care = t.CareOpen;
        t.CareOpen = true;
        t.ToggleGuns();
        panel._Process(0.1);
        bool shown = t.GunsOpen && !t.CareOpen && GunTable.Weapons.All(w => panel.Row(w.id).StartsWith(GunTable.Name(w.id))) && panel.ShotList.Length > 0;
        t.OpenFile(mate);
        bool shut = !t.GunsOpen;
        t.CloseFile();
        t.CareOpen = care;
        Check("gunnery: [G] opens the log with a row for every weapon, and it gives way to the other sheets", shown && shut);
    }
}
