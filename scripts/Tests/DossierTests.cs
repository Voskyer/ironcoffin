using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;
using IronCoffin.UI;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>v0.11 through the real scene: portraits, the dossier window, station tags, the crew strip's width, and people on their rounds.</summary>
public static class DossierTests
{
    const double Dt = 1.0 / 30.0;

    static InputEventMouseButton LeftClick() => new() { Pressed = true, ButtonIndex = MouseButton.Left };
    static CrewBar Bar(TankScene t) => t.GetChildren().OfType<TankHud>().First().FindChildren("*", "PanelContainer", true, false).OfType<CrewBar>().Last(b => !b.IsQueuedForDeletion());
    static DossierPanel Panel(TankScene t) { var p = t.GetChildren().OfType<DossierPanel>().First(); p._Process(Dt); return p; }
    static void ClickPicture(TankScene t, CrewMember c) => Bar(t).Pictures[c].EmitSignal(Control.SignalName.GuiInput, LeftClick());

    /// <summary>Called during planning on day 1, before the Stewards are found.</summary>
    public static void InTank(TankScene t)
    {
        var mate = t.Crew.First(c => c.IsHuman && !c.IsCommander && !c.IsDead);
        var keep = (mate.Trust, mate.Stress, mate.Resentment, t.CareOpen, t.Selected);
        t.CareOpen = true;
        ClickPicture(t, mate);
        var p = Panel(t);
        Check("dossier: clicking a portrait opens that person's file and closes the other sheets", t.FileOn == mate && p.Open && !t.CareOpen && p.TalkKeys.Count == 6, $"{t.FileOn?.Id} {p.TalkKeys.Count}");
        p.TalkKeys["holding"].EmitSignal(BaseButton.SignalName.Pressed);
        p._Process(Dt);
        string said = t.FileReply;
        Check("dossier: pressing a talk key gets an answer, then the key is dead for the day", said != "" && p.TalkKeys["holding"].Disabled && !p.TalkKeys["outside"].Disabled);
        float stress = mate.Stress;
        Check("dossier: asking again is refused and costs nothing", !t.Talk("holding") && mate.Stress == stress && t.FileReply == said);
        ClickPicture(t, t.Crew[0]);
        Panel(t);
        Check("dossier: another portrait turns to that file; the Commander's has no trust gauge to talk up", t.FileOn == t.Crew[0] && p.TalkKeys.Keys.SequenceEqual(new[] { "self" }));
        foreach (var hidden in t.Crew.Where(c => c.IsSteward && !t.Shown(c))) t.OpenFile(hidden);
        var seen = new HashSet<CrewMember>();
        for (int i = 0; i < t.Crew.Count + 2; i++) { t.TurnFile(1); seen.Add(t.FileOn); }
        Check("dossier: NEXT goes round everyone aboard and never shows an undiscovered Steward", seen.SetEquals(t.Crew.Where(t.Shown)) && (t.Sim.StewardsKnown || seen.All(c => c.IsHuman)));
        t.CloseFile(); Panel(t);
        Check("dossier: closes", !p.Open);
        (mate.Trust, mate.Stress, mate.Resentment, t.CareOpen, _) = keep;

        Tags(t);
        Rounds(t);
    }

    /// <summary>Called once the Stewards are awake: the strip is at its fullest and both have files.</summary>
    public static void WithStewards(TankScene t)
    {
        var unit = t.Crew.First(c => c.IsSteward);
        ClickPicture(t, unit);
        var p = Panel(t);
        Check("dossier: a found Steward has a file too, with its own subjects", t.FileOn == unit && p.TalkKeys.Count == 4 && p.TalkKeys.ContainsKey("report"));
        t.CloseFile(); Panel(t);
        Tags(t);
        // eleven aboard (the most there can be) on a 1600 pixel strip: nothing on a card may be wider than the card
        float width = CrewBar.CardFor(1570f, 11);
        var bar = Bar(t);
        foreach (var card in bar.Cards) card.CustomMinimumSize = Vector2.Zero;
        var wide = bar.Cards.Select(c => c.GetCombinedMinimumSize().X).ToList();
        Check("crew strip: every card, Stewards included, fits its share of the strip with eleven aboard", width * 11 + 40 <= 1570f && wide.Count >= 3 && wide.All(w => w <= width), $"{width}: {string.Join(",", wide)}");
    }

    /// <summary>One plate per post, bolted to the post or to what stands beside it, none over another, none on furniture anybody can recognise.</summary>
    static void Tags(TankScene t)
    {
        var bad = new List<string>();
        foreach (var s in t.Stations)
        {
            var mine = TankSigns.All.Where(p => p.Of == s.Id).ToList();
            bool plain = TankSigns.Plain.Contains(s.Id);
            if (mine.Count != (plain ? 0 : 1)) { bad.Add($"{s.Id}: {mine.Count} plates"); continue; }
            if (plain) continue;
            var g = t.Decks[s.Deck];
            bool near = Enumerable.Range(0, g.Width * g.Height).Select(i => new Vector2I(i % g.Width, i / g.Width)).Any(c => g.At(c) == s.Prop && (c - mine[0].Cell).LengthSquared() <= 2);
            if (mine[0].Deck != s.Deck || g.Walkable(mine[0].Cell) || !near) bad.Add($"{s.Id}: plate is not on its station");
        }
        for (int d = 0; d < 3; d++)
        {
            var plates = TankSigns.All.Where(p => p.Deck == d).Select(p => (p.Text, box: TankSigns.Corners(p))).ToList();
            for (int i = 0; i < plates.Count; i++)
                for (int j = i + 1; j < plates.Count; j++)
                    if (Geometry2D.IntersectPolygons(plates[i].box, plates[j].box).Count > 0) bad.Add($"{plates[i].Text} over {plates[j].Text}");
        }
        Check($"signs: every post has one plate of its own, none over another, and beds, table and couch have none{(t.Sim.StewardsKnown ? " (Stewards known)" : "")}", bad.Count == 0, string.Join("; ", bad.Take(6)));
    }

    static void Rounds(TankScene t)
    {
        var was = t.Crew.Select(c => (c, c.Zone, c.Shift, c.Resentment, c.Forced)).ToList();
        var (heat, silent) = (t.Sim.Heat, t.Sim.SilentRunning);
        foreach (var c in t.Crew) { c.Forced = null; c.Resentment = 0f; c.Shift = ShiftKind.Day; if (c.IsHuman) c.Zone = Zone.Engineering; }
        t.Sim.Heat = 20f;
        t.Replan();
        var walkers = t.Crew.Where(c => c.IsHuman && !c.IsDead && t.Sim.OnRounds(c, 0)).ToList();
        string Print() { var d = t.Sim.Capture(); d.Remove("seed"); return Json.Stringify(d); }
        string before = Print();
        t.Sim.Reseed(99);
        var used = new HashSet<(CrewMember, GridPos)>();
        bool strayed = false, noWall = false, sameSpot = false;
        for (int i = 0; i < 30 * 60; i++)
        {
            t.Tick(Dt);
            foreach (var c in walkers)
            {
                if (c.Checking is not { Act: CrewAction.OperateStation } look) continue;
                used.Add((c, c.GridPos));
                strayed |= Rooms.Main(c.Deck) != 2; // an open room on their deck is theirs to look into
                var ahead = c.Cell + (Vector2I)look.Look.Grid();
                noWall |= t.Decks[c.Deck].Walkable(ahead);
            }
            sameSpot |= walkers.Where(c => c.Checking != null).GroupBy(c => c.GridPos).Any(k => k.Count() > 1);
        }
        Check("rounds: people walk to gauges, lockers and pipes, work at them, and move on", walkers.Count > 0 && walkers.All(c => used.Count(u => u.Item1 == c) >= 3), string.Join(",", walkers.Select(c => used.Count(u => u.Item1 == c))));
        Check("rounds: in their own zone, always facing something, never two at one spot", !strayed && !noWall && !sameSpot, $"strayed {strayed} air {noWall} shared {sameSpot}");
        Check("rounds: wandering is only for show: the simulation is untouched", t.Sim.NextSeed() == new System.Random(99).Next() && Print() == before);

        t.Sim.Heat = AutoDuty.CrisisHeat + 5f;
        t.Replan();
        var called = walkers.Where(c => c.Post != null).ToList();
        bool ran = called.Count > 0 && called.All(c => c.Speed > TankScene.WalkSpeed || !c.IsMoving);
        for (int i = 0; i < 30 * 8; i++) t.Tick(Dt);
        Check("rounds: a core crisis ends the wandering: engineers run to the core and stay there", ran && called.All(c => c.GridPos == c.Post && !t.Wandering(c) && c.Checking == null)
            && called.Any(c => c.AssignedStation == "reactor"), string.Join(",", called.Select(c => $"{c.Id}:{c.AssignedStation}")));

        t.Sim.Heat = heat;
        foreach (var (c, zone, shift, grudge, forced) in was) { c.Zone = zone; c.Shift = shift; c.Resentment = grudge; c.Forced = forced; }
        t.Replan();
    }
}
