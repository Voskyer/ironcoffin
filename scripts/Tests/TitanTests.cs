using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase1;
using IronCoffin.Phase2;
using IronCoffin.UI;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>v0.12: the hull's name and the Titan ladder, beds two cells long, sealed bulkhead doors, the second cannon and the new
/// ordnance, the painted Steward portraits, and the cold open before the 90 seconds.</summary>
public static class TitanTests
{
    const double Dt = 1.0 / 30.0;
    const string Command = "Continue the mission. Do not stray.";

    public static void Pure()
    {
        Codex();
        Beds();
        Doors();
        Guns();
        Portraits();
    }

    static IEnumerable<Vector2I> Cells(DeckGrid g) => Enumerable.Range(0, g.Height).SelectMany(y => Enumerable.Range(0, g.Width).Select(x => new Vector2I(x, y)));

    static void Codex()
    {
        Check("lore: the hull is COLOSSUS-IV // PALE ANCHOR, a Tier III Colossus routed by ORTHO",
            Lore.Designation == "COLOSSUS-IV // PALE ANCHOR" && Lore.Tier.Contains("TIER III") && Lore.Tier.Contains("COLOSSUS") && Lore.Authority == "ORTHO", $"{Lore.Designation} / {Lore.Tier}");
        string[] ladder = { "TIER I: SKIRMISH STRIDERS", "TIER II: BASTION WALKERS", "TIER III: COLOSSUS-CLASS", "TIER IV: SIEGE CITADELS", "TIER V: CATHEDRAL HULKS" };
        var titles = Lore.Pages.Select(p => p.Title).ToList();
        Check("lore: the codex holds the five Titan tiers in order, the hull and ORTHO", ladder.All(titles.Contains) && ladder.Select(l => titles.IndexOf(l)).SequenceEqual(ladder.Select(l => titles.IndexOf(l)).OrderBy(i => i))
            && titles.Contains(Lore.Designation) && titles.Contains("ORTHO") && Lore.Pages.All(p => p.Text.Length > 80), string.Join(" | ", titles));
        Check("lore: the codex says out loud that this crew should never have been given the hull",
            Lore.Pages.First(p => p.Id == "tier_3").Note.Contains("scrap") && Lore.Pages.First(p => p.Id == "hull").Text.Contains("forty"));
        Check("lore: A.E.G.I.S. is still the terminal aboard; ORTHO is who routes it", Lore.Pages.First(p => p.Id == "ortho").Text.Contains(AegisTerminal.Name) && Lore.Hull("terminal").Contains("ORTHO"));
        var beats = PrologueData.Beats;
        Check("cold open: chores, a mock battle, and ORTHO answers the Commander twice with the same line, word for word",
            beats.Count >= 5 && beats.Any(b => b.Id == "drill") && beats.SelectMany(b => b.Lines).Count(l => l.Who == "ORTHO" && l.Text == Command) == 2 && beats[^1].Alarm && beats[^1].Asleep,
            string.Join(",", beats.Select(b => b.Id)));
        var rig = new StoryRig(7171);
        rig.Morning(_ => OrderReply.Defy);
        var mates = rig.Sim.Humans.Where(c => !c.IsCommander).ToList();
        Check("talk: everybody can be asked what they make of the hull, and is amazed to have it",
            mates.All(c => CrewTalk.For(rig.Sim, c).Any(t => t.Id == "hull") && CrewTalk.Lines(c, "hull_new").Length == 2 && CrewTalk.Lines(c, "hull_known").Length == 2)
            && rig.Sim.Talks.Ask(rig.Sim, mates[0], "hull") is { } said && CrewTalk.Lines(mates[0], "hull_new").Contains(said));
    }

    static void Beds()
    {
        var g = TankLayout.Plan[1];
        var bad = new List<string>();
        var beds = Cells(g).Where(c => g.At(c) is 'B' or 'Y' && TankArt.PropTile(1, c) != TankArt.Covered).ToList();
        foreach (var foot in beds)
        {
            var head = foot + Vector2I.Up;
            string tile = TankArt.PropTile(1, foot);
            if (g.At(head) != g.At(foot) || TankArt.PropTile(1, head) != TankArt.Covered) bad.Add($"{tile} at {foot} is not two cells long");
            if (Art.Tex(tile).GetWidth() != 128) bad.Add($"{tile} is not drawn as one piece");
        }
        int cells = Cells(g).Count(c => g.At(c) is 'B' or 'Y');
        var owners = CrewRoster.Crewmates().Append(CrewRoster.Commander()).Where(c => c.Id is not ("ashdown" or "rook")).Select(c => "props/bunk_" + c.Id).ToList();
        var bunks = TankLayout.BuildStations().First(s => s.Id == "bunks");
        Check("bunks: every bed is one piece exactly 1x2 cells, nine with an owner and two double bunks for the science section, none shared and none cut off",
            bad.Count == 0 && beds.Count == 11 && cells == 22 && owners.All(o => beds.Count(b => TankArt.PropTile(1, b) == o) == 1)
            && beds.Select(b => TankArt.PropTile(1, b)).Distinct().Count() == 11, string.Join("; ", bad.Take(4)) + $" {beds.Count} beds on {cells} cells");
        Check("bunks: each bed has its own place to stand at its foot", bunks.Access.Length == 11 && bunks.Access.All(a => g.Walkable(a) && g.At(a + Vector2I.Up) is 'B' or 'Y')
            && bunks.Access.Select(a => a + Vector2I.Up).All(beds.Contains));
    }

    static void Doors()
    {
        var bad = new List<string>();
        foreach (var d in Bulkheads.All)
        {
            var g = TankLayout.Plan[d.Deck];
            if (g.At(d.Cell) != '#' || g.Walkable(d.Cell)) bad.Add($"{d.Id} is not wall");
            if (!TankLayout.TallWall(g, d.Cell)) bad.Add($"{d.Id} is not on a tall wall");
            if (!g.Walkable(d.Cell + Vector2I.Right) && !g.Walkable(d.Cell + Vector2I.Down)) bad.Add($"{d.Id} has no floor in front of it");
            if (TankArt.WallTile(d.Deck, d.Cell) != "tank_wall/" + d.Look || !Art.Exists("tank_wall/" + d.Look)) bad.Add($"{d.Id} is not drawn as a door");
            var lift = Cells(g).First(c => g.At(c) == 'L');
            if (Pathfinder.FindPath(TankLayout.Plan, GridPos.Of(d.Deck, lift), GridPos.Of(d.Deck, d.Cell)) is { Count: > 0 }) bad.Add($"{d.Id} can be walked into");
            if (TankLayout.BuildStations().Any(s => s.Deck == d.Deck && s.Access.Contains(d.Cell))) bad.Add($"{d.Id} is somebody's post");
            if (new[] { d.Tag, d.Name, d.Text, d.Listen, d.Inspect, d.Leave }.Any(string.IsNullOrEmpty)) bad.Add($"{d.Id} has words missing");
        }
        Check("doors: nine sealed bulkheads over three decks, each on a tall wall with floor in front, and no path leads through one",
            bad.Count == 0 && Bulkheads.All.Count == 9 && TankLayout.Doors.Length == 9 && Enumerable.Range(0, 3).All(d => Bulkheads.All.Count(b => b.Deck == d) >= 2), string.Join("; ", bad.Take(4)));
        Check("doors: welded, quarantined, flooded, chained, barred from inside and locked, each with its own nameplate", Bulkheads.All.Select(d => d.Look).Distinct().Count() == 6 && Bulkheads.All.Select(d => d.Name).Distinct().Count() == 9);

        var r = new StoryRig(8181);
        r.Morning(_ => OrderReply.Defy);
        var door = Bulkheads.All[0];
        int pages = r.Sim.Story.Dossier.Count;
        var shown = r.Play(Bulkheads.Card(r.Sim, door), 0);
        bool filed = r.Sim.Story.Dossier.Count == pages + 1 && r.Sim.Story.Dossier[^1].Id == "door_" + door.Id;
        r.Play(Bulkheads.Card(r.Sim, door), 0);
        Check("doors: inspecting one is a card; listening files a page once, and planning carries on", shown.Count == 1 && shown[0] == door.Name && filed
            && r.Sim.Story.Dossier.Count == pages + 1 && r.Cycle.Phase == DayPhase.Planning);
    }

    static void Guns()
    {
        var r = new StoryRig(9191);
        r.Morning(_ => OrderReply.Defy);
        var s = r.Sim;
        var manned = new HashSet<string>();
        s.StaffCount = id => manned.Contains(id) ? 1 : 0;
        s.Shells = 6f; s.Ammo = 6f; s.Noise = 15f;
        void Contact(float range) { s.Threat.Active = true; s.Threat.Kind = "ENEMY WALKER"; s.Threat.Distance = range; s.Threat.Bearing = 90f; s.Sights.Moved(false); }

        manned.Add("cannon2");
        Contact(70f);
        float one = s.HitChance; bool second = s.CanFire, early = s.CanSalvo;
        manned.Add("cannon"); manned.Add("radar");
        Check("cannons: there are two; either breech can fire the gun, and both crewed can fire together",
            TankLayout.BuildStations().Count(st => st.Id is "cannon" or "cannon2" && st.Deck == 0 && st.Battle) == 2 && second && !early && s.CanSalvo && s.SalvoChance > one && s.SalvoChance <= 0.98f, $"{one} {s.SalvoChance}");
        s.Reseed(1);
        bool open = s.WhyNot("salvo") == "";
        string fired = s.Trigger("salvo");
        Check("cannons: BOTH GUNS costs two shells, is the loudest thing aboard, and has to be loaded again", open && s.Shells == 4f && s.NoiseSpike >= 55f && fired != "", fired);
        Contact(70f);
        s.Trigger("cannon");
        Contact(70f); s.Sights.Fired("cannon");
        Check("cannons: a gun that has just fired is being loaded until the target moves", s.WhyNot("salvo").StartsWith("Loading") && s.WhyNot("cannon") == "");
        manned.Remove("cannon"); Contact(70f);
        Check("cannons: one gunner cannot fire both", s.WhyNot("salvo") != "" && s.WhyNot("cannon") == "");

        manned.Clear(); manned.Add("mortar"); manned.Add("radar");
        s.NoiseSpike = 0f; s.Shells = 3f;
        Contact(70f);
        bool offered = s.WhyNot("mortar") == "" && s.WhyNot("cannon") != "";
        s.Trigger("mortar");
        float mortarNoise = s.NoiseSpike;
        Contact(30f); bool close = s.CanMortar;
        Contact(70f); bool ready = s.CanMortar; float guess = s.MortarChance;
        s.Sights.Ping(); float surer = s.MortarChance;
        Check("mortar: fires over the horizon with nobody on a cannon, for one shell and half the noise; not inside range 40, and no better than its instruments",
            offered && s.Shells == 2f && mortarNoise is > 0f and < 20f && !close && ready && guess < surer, $"{offered} {s.Shells} {mortarNoise} {close} {guess} {surer}");

        manned.Clear(); manned.Add("mines");
        Contact(40f);
        s.Noise = 15f;
        float ammo = s.Ammo = 6f;
        s.ResolveThreat();
        bool pushed = s.Threat.Active && s.Threat.Distance == 65f && s.Ammo == ammo - TankSim.AmmoPerMine;
        s.Threat.Distance = 40f; s.Ammo = 1f;
        s.ResolveThreat();
        Check("mine chute: a manned chute drops one on a close contact for 2 ammo and pushes it back; no ammo, no mine", pushed && s.Threat.Distance == 40f && s.Ammo == 1f, $"{pushed} {s.Threat.Distance}");

        manned.Clear(); manned.Add("torpedo"); manned.Add("mgbelly");
        s.Shells = 4f; s.Ammo = 4f; s.Hull = 90f; s.Noise = 40f;
        s.Threat.Active = true; s.Threat.Distance = 5f;
        s.ResolveThreat();
        Check("close range: the belly gun still halves an impact, the torpedo can be fired, the mortar and both cannons cannot, and no card asks",
            s.Hull == 84f && s.WhyNot("torpedo") == "" && s.WhyNot("mortar") != "" && s.WhyNot("salvo") != "" && s.Events.Count == 0 && s.Sights.Take());
        s.Threat.Active = false;

        // nobody has to be told: the zones find the new posts
        s.StaffCount = id => s.Humans.Count(c => c.AssignedStation == id);
        s.Shells = 6f; s.Ammo = 6f; s.Heat = 20f; s.Rations = 80f; s.SuitDays = 3; s.PackedDay = s.Day; s.Noise = 15f;
        foreach (var c in s.Humans) { c.Zone = c.Id is "reyes" or "novak" ? Zone.Engineering : Zone.Command; c.Shift = ShiftKind.Day; c.Resentment = 0f; c.Forced = null; }
        AutoDuty.Plan(s, 0);
        bool quiet = s.Humans.All(c => c.AssignedStation is not ("cannon" or "cannon2" or "mortar" or "mines"));
        s.Threat.Active = true; s.Threat.Distance = 60f; s.Threat.Bearing = 90f;
        AutoDuty.Plan(s, 0);
        var posts = s.Humans.Where(c => c.AssignedStation != null).Select(c => c.AssignedStation).ToList();
        Check("duty: both cannons, the mortar and the mine chute stand empty on a quiet day and are manned by zone crews when something is out there",
            quiet && new[] { "cannon", "cannon2", "mortar", "mines", "scope", "radar" }.All(posts.Contains) && posts.Distinct().Count() == posts.Count, string.Join(",", posts));
        Check("duty: the new posts belong to their zones", AutoDuty.ZoneOf("cannon2") == Zone.Command && AutoDuty.ZoneOf("mortar") == Zone.Command && AutoDuty.ZoneOf("mines") == Zone.Engineering);
        s.Threat.Active = false;
    }

    static void Portraits()
    {
        var bad = new List<string>();
        foreach (string id in new[] { "steward1", "steward2" })
        {
            var tex = Art.Tex("people/portrait_" + id);
            var im = tex.GetImage();
            if (im.IsCompressed()) im.Decompress();
            if (tex.GetWidth() != 128 || tex.GetHeight() != 128) { bad.Add($"{id} is {tex.GetWidth()}px"); continue; }
            // an enlarged sprite is made of flat 4x4 squares; a painting is not
            int flat = 0;
            for (int y = 0; y < 128; y += 4)
            for (int x = 0; x < 128; x += 4)
            {
                var first = im.GetPixel(x, y);
                bool same = true;
                for (int j = 0; j < 4 && same; j++) for (int i = 0; i < 4 && same; i++) same = im.GetPixel(x + i, y + j) == first;
                if (same) flat++;
            }
            if (flat > 1024 * 0.7f) bad.Add($"{id} is blocky ({flat} of 1024 squares flat)");
            if (!Art.Exists($"people/portrait_{id}_eye") || Art.Tex($"people/portrait_{id}_eye").GetWidth() != 128) bad.Add($"{id} has no eye layer");
        }
        var two = new[] { "steward1", "steward2" }.Select(id => Art.Tex("people/portrait_" + id).GetImage().GetData()).ToList();
        Check("portraits: CANTOR and WARDEN have painted 128px portraits of their own, with the eye on its own layer", bad.Count == 0 && !two[0].SequenceEqual(two[1]), string.Join("; ", bad));
    }

    /// <summary>Called during planning on day 1, before the Stewards are found.</summary>
    public static void InTank(TankScene t)
    {
        var hud = t.GetChildren().OfType<TankHud>().First();
        hud._Process(Dt);
        var words = hud.FindChildren("*", "Label", true, false).OfType<Label>().Select(l => l.Text).ToList();
        Check("hull: the HUD carries the hull's name, its tier and who routes it", words.Any(w => w.StartsWith(Lore.Designation)) && words.Any(w => w.Contains(Lore.Tier) && w.Contains("ORTHO")));
        Check("hull: nothing on the HUD calls it a tank", !words.Any(w => w.Contains("TANK") || w.Contains("Tank ")), words.FirstOrDefault(w => w.Contains("TANK")) ?? "");

        t.OpenFile(t.Crew[1]);
        var file = t.GetChildren().OfType<DossierPanel>().First();
        file._Process(Dt);
        bool onFile = file.FindChildren("*", "Label", true, false).OfType<Label>().Any(l => l.Text.Contains("HULL   " + Lore.Designation));
        t.CloseFile(); file._Process(Dt);
        Check("hull: every personnel file says which hull they serve in", onFile);

        var radio = t.GetChildren().OfType<RadioPanel>().First();
        t.OpenCodex(); radio._Process(Dt);
        bool codex = t.RadioOpen && radio.ShowingCodex && radio.PageText.Contains("PALE ANCHOR");
        t.OpenDossier(); radio._Process(Dt);
        bool back = radio.ShowingDossier && !radio.ShowingCodex;
        t.ToggleRadio(); radio._Process(Dt);
        Check("codex: [K] opens the codex on the hull's own page, and the dossier is still one key away", codex && back && !t.RadioOpen);

        int deck = t.CurrentDeck;
        var keep = t.Selected;
        var door = Bulkheads.All.First(d => d.Deck == 0);
        t.SetDeck(0);
        var face = Iso.ToScreen(door.Cell) + new Vector2(0, -30);
        t.Select(t.Crew[1]);
        t.Click(face);
        bool refused = t.Planning && t.Hint.Contains("is shut") && t.Crew[1].Post?.Cell != door.Cell;
        t.Select(null);
        t.Click(face);
        bool card = t.Cycle.Phase == DayPhase.Event && t.Cycle.Current.Title == door.Name && t.Cycle.Current.Options.Count == 3 && !t.Cycle.Current.Options[1].Enabled;
        if (card) t.Cycle.Choose(0);
        bool filed = t.Sim.Story.Dossier.Any(r => r.Id == "door_" + door.Id);
        Check("doors: clicking a sealed bulkhead opens its card; nobody can be posted to one", refused && card && filed && t.Planning, $"{refused} {card} {filed}");
        t.Sim.Story.Dossier.RemoveAll(r => r.Id == "door_" + door.Id);
        Check("doors: pointing at one opens its status, and only then", TankSigns.Under(t, face)?.Text.StartsWith(door.Tag) == true && TankSigns.Under(t, face + new Vector2(0, -400)) == null);
        t.SetDeck(deck);
        t.Select(keep);
    }

    /// <summary>The cold open, through a real ship scene. Run last: it takes the camera.</summary>
    public static void Opening(Main main)
    {
        ShipScene Ship(bool open) { var s = new ShipScene { State = GameState.NewRun(), ColdOpen = open }; main.AddChild(s); return s; }
        var plain = Ship(false);
        var ship = Ship(true);
        var st = ship.State;
        var pereira = st.Crew.First(c => c.Id == "pereira");
        Check("cold open: a new run opens on Hale alone: the portrait, the name, the pods with everybody asleep in them, and nobody else on deck",
            ship.Opening.Beat is { Id: "hale", Sleepers: true } first && ship.Opening.Pictured == st.Commander && st.Commander.Name == "Hale" && first.Lines.Count is >= 3 and <= 5 && st.Crew.All(ship.Opening.Hidden) && !ship.Opening.Hidden(st.Commander));
        while (ship.Opening.Index == 0) ship.Opening.Advance();
        Check("cold open: then the ship's ordinary day, people up and about, the clock standing at 90",
            ship.Opening is { Index: 1, Staged: true } && plain.Opening == null && ship.TimeLeft == ShipScene.Duration && pereira.Cell == PrologueData.Beats[1].Cast.First(c => c.Who == "pereira").At
            && ship.Opening.Hidden(st.Crew.First(c => c.Id == "okafor")) && !ship.Opening.Hidden(st.Commander));
        int loot = ship.Loot.Count;
        ship.DebugMove = Vector2.Right;
        for (int i = 0; i < 30 * 3; i++) ship.Tick(Dt);
        ship.Interact();
        Check("cold open: nothing runs down and nothing can be done while it plays", ship.TimeLeft == ShipScene.Duration && ship.Loot.Count == loot && ship.Carry.UsedSlots == 0 && st.Crew.All(c => c.Status is CrewStatus.Asleep or CrewStatus.Lax)
            && ship.Opening.Index == 1 && ship.Opening.Shown == 1 && ship.Opening.Typed >= 1f);
        ship.DebugMove = null;
        int at = ship.Opening.Index;
        ship.Opening.Advance();
        bool second = ship.Opening.Shown == 2 && ship.Opening.Typed < 1f;
        ship.Opening.Advance();
        bool finished = ship.Opening.Shown == 2 && ship.Opening.Typed >= 1f;
        while (ship.Opening.Index == at && ship.Opening.Shown < ship.Opening.Beat.Lines.Count) ship.Opening.Advance();
        ship.Opening.Advance(); ship.Opening.Advance();
        Check("cold open: a key finishes the line being typed, then brings the next, then the next scene", second && finished && ship.Opening.Index == at + 1 && ship.Opening.Shown == 1);
        var delay = Settings.ReadDelay;
        Settings.ReadDelay = 1f;
        ship.ToggleAuto();
        var seen = new HashSet<string> { PrologueData.Beats[0].Id, PrologueData.Beats[1].Id };
        for (int i = 0; i < 30 * 120 && ship.Opening != null; i++) { seen.Add(ship.Opening.Beat.Id); ship.Tick(Dt); }
        bool home = st.Commander.Cell == plain.State.Commander.Cell && st.Crew.All(c => c.Cell == plain.State.Crew.First(o => o.Id == c.Id).Cell && c.Status == plain.State.Crew.First(o => o.Id == c.Id).Status);
        Check("cold open: with Auto-Proceed on it plays through every scene by itself and hands over to the alarm with everybody where the scramble expects them",
            ship.Opening == null && seen.Count == PrologueData.Beats.Count && home && ship.TimeLeft > ShipScene.Duration - 0.1f && ship.Flash.Contains("EMERGENCY CALL"), $"{seen.Count} scenes, home {home}, {ship.TimeLeft}");
        ship.ToggleAuto();
        Settings.ReadDelay = delay;
        for (int i = 0; i < 30; i++) ship.Tick(Dt);
        Check("cold open: then the 90 seconds run", ship.TimeLeft < ShipScene.Duration - 0.9f);

        var quick = Ship(true);
        quick.Tick(Dt);
        quick.SkipOpening();
        bool skipped = quick.Opening == null && quick.TimeLeft == ShipScene.Duration && quick.State.Crew.All(c => c.Cell == ShipLayout.CrewSpawn(c.Id)) && quick.State.Commander.Cell == ShipLayout.CommanderSpawn;
        quick.Tick(1.0);
        Check("cold open: [Enter] skips straight to the alarm", skipped && quick.TimeLeft < ShipScene.Duration);
        Check("cold open: restarting a lost run does not play it again", main.Ship == null || main.Ship.Opening == null);
        foreach (var s in new[] { plain, ship, quick }) s.QueueFree();
    }
}
