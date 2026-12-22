using System.Linq;
using Godot;
using IronCoffin.Audio;
using IronCoffin.Core;
using IronCoffin.Phase2;
using IronCoffin.UI;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>The opening through the real scene (v0.15): hatch, dispatch, battle stations, map, first morning, a watch on the road, the shake
/// slider, the map and the intercom as sheets, and a save in the middle of a march.</summary>
public static class MissionTests
{
    const double Dt = 1.0 / 30.0;

    public static TankScene Board(Main main)
    {
        main.StartScramble();
        foreach (var c in main.State.Crew) c.Status = CrewStatus.Boarded;
        main.PlayOpening = true;
        main.StartTank();
        main.PlayOpening = false;
        return main.Tank;
    }

    static void Settle(TankScene t)
    {
        foreach (var l in t.GetChildren().OfType<CanvasLayer>()) l._Process(Dt);
        foreach (var c in t.FindChildren("*", "Container", true, false).OfType<Container>()) c.Notification((int)Container.NotificationSortChildren);
        foreach (var l in t.GetChildren().OfType<CanvasLayer>()) l._Process(Dt);
    }
    static T Panel<T>(TankScene t) where T : Node => t.GetChildren().OfType<T>().First();

    public static void Run(Main main)
    {
        var t = Board(main);
        var s = t.Sim;
        t.Cycle.WatchDelay = 0f; t.Cycle.StoryChance = 0f; t.Cycle.BroadcastChance = 0f; s.ContactChance = 0f;
        Check("opening: straight after boarding comes the dispatch for Mission 1, before any terminal or breakfast", t.Cycle.Phase == DayPhase.Opening && t.Opening is { Step: OpeningStep.Dispatch } && s.March.Mission?.Id == "live_fire"
            && t.Opening.Printout.Contains("LIVE-FIRE WEAPONS TEST") && !t.Cycle.CanSave && Panel<OpeningView>(t).Visible);
        t.Opening.Next(); t.Opening.Next();
        for (int i = 0; i < 60; i++) t.Tick(Dt);
        var deck = t.Crew.Where(c => c.IsHuman).ToList();
        Check("opening: battle stations, and the crew run for their posts", t.Opening.Step == OpeningStep.Stations && t.CurrentDeck == 0 && deck.Count(c => c.IsMoving) >= 6);
        string all = "";
        bool face = false;
        for (int i = 0; i < 60 && t.Opening.Step == OpeningStep.Stations; i++) { all += " " + t.Opening.Now.Text; face |= t.Opening.Now.Who == "hale" && t.VoiceOf(t.Crew[0]) != null; t.Opening.Next(); }
        Check("opening: Hale speaks to all decks (keep calm, the drill, each other's backs)", face && new[] { "calm", "drill", "backs" }.All(w => all.ToLower().Contains(w)));
        var panel = Panel<RoutePanel>(t);
        Settle(t);
        Check("opening: the pep talk ends at the map, with its boost given", t.Opening.Step == OpeningStep.Route && t.RouteOpen && s.March.SteelUntil == s.Day + 1 && panel.Sheet.IsVisibleInTree() && panel.Commit.Disabled);
        var view = panel.View;
        int next = s.March.Next.First();
        view.EmitSignal(Control.SignalName.GuiInput, new InputEventMouseButton { Pressed = true, ButtonIndex = MouseButton.Left, Position = view.At(s.March.Map.Node(next)) });
        bool clicked = s.March.Plan.Count == 2 && s.March.Plan[1] == next;
        t.TakeRoad(true);
        panel.Refresh(true);
        Check("route map: clicking a place draws the road; ground, distance, difficulty and risk are read out and the crew speak up", clicked && !panel.Commit.Disabled && panel.Legs.Contains(" km") && panel.Legs.Contains("diff") && panel.Legs.Contains("risk")
            && panel.Total.Contains("TOTAL") && panel.VoicesShown is >= 1 and <= 3);
        bool set = panel.Commit.IsVisibleInTree(); // the key itself, pressed the way a player does
        panel.Commit.EmitSignal(BaseButton.SignalName.Pressed);
        Settle(t);
        Check("opening: with the road set the first day begins at the morning terminal", set && t.Opening == null && !t.RouteOpen && t.Cycle.Phase == DayPhase.Morning && s.March.Underway && t.Cycle.CanSave && deck.All(c => !c.IsMoving));

        if (t.Aegis.AwaitingReply) t.Aegis.Answer(OrderReply.Obey);
        t.Cycle.CloseTerminal();
        foreach (var l in t.Cycle.Briefing.Lines.ToList()) if (t.Cycle.Briefing.Current is { } line) t.Cycle.Briefing.Answer(line, 0);
        t.Cycle.EndBriefing();
        Sheets(t);
        Sliders(main);

        float km = s.March.WatchesLeft;
        HoloTests.Watching(t); // ends the day and looks at the map while it runs
        for (int i = 0; i < 4000 && t.Cycle.Phase is DayPhase.Resolving or DayPhase.Event; i++)
        {
            t.Tick(Dt);
            if (t.Cycle.Phase != DayPhase.Event) continue;
            Settle(t);
            t.Cycle.Choose(t.Cycle.Current.Options.FindLastIndex(o => o.Enabled));
        }
        Check("march: a day's watches carry the hull along the road", t.Cycle.Phase == DayPhase.Morning && s.Day == 2 && s.March.WatchesLeft < km || !s.March.HasMission, $"{km} -> {s.March.WatchesLeft} watches, {s.March.Km} km");

        // save on the road
        t.CallDeck(2);
        string want = Json.Stringify(t.Capture());
        bool wrote = SaveGame.Write(t);
        want = Json.Stringify(s.March.Capture()) + Json.Stringify(t.Intercom.Capture());
        string map = string.Join("|", s.March.Map?.Legs ?? new());
        bool back = main.ContinueRun();
        var n = main.Tank;
        Check("save/load: the mission, the sector, the road, the halts and the intercom come back exactly, without playing the opening again", wrote && back && n != t && Json.Stringify(n.Sim.March.Capture()) + Json.Stringify(n.Intercom.Capture()) == want
            && string.Join("|", n.Sim.March.Map?.Legs ?? new()) == map && n.Opening == null && n.Cycle.Phase == DayPhase.Morning);

        var skip = Board(main);
        skip.Opening.Skip();
        bool boosted = skip.Sim.March.SteelUntil > 0 && skip.Opening.Step == OpeningStep.Route;
        skip.CloseRoute();
        Check("opening: it can be skipped without losing the boost, and the road can be left for later", boosted && skip.Cycle.Phase == DayPhase.Morning && !skip.Sim.March.Underway && skip.Sim.March.HasMission);
        SaveGame.Delete();
    }

    /// <summary>The map and the intercom behave like every other sheet: one at a time, above the crew strip at every UI scale.</summary>
    static void Sheets(TankScene t)
    {
        var bar = t.GetChildren().OfType<TankHud>().First().FindChildren("*", "PanelContainer", true, false).OfType<CrewBar>().Last(b => !b.IsQueuedForDeletion());
        float scale = Settings.UiScale;
        bool fits = true;
        t.CareOpen = false;
        foreach (float ui in new[] { 0.8f, 1f, 1.2f })
        {
            Settings.UiScale = ui; Settings.Commit();
            foreach (var (open, sheet) in new (System.Action, PanelContainer)[] { (t.ToggleRoute, Panel<RoutePanel>(t).Sheet), (t.ToggleIntercom, Panel<IntercomPanel>(t).Sheet) })
            {
                open(); Settle(t);
                if (!sheet.IsVisibleInTree() || sheet.GetGlobalRect().End.Y > bar.GetGlobalRect().Position.Y + 1f) fits = false;
                open(); Settle(t);
                fits &= !sheet.IsVisibleInTree();
            }
        }
        Settings.UiScale = scale; Settings.Commit();
        Check("map and intercom: both sheets end above the crew strip at every UI scale", fits);
        t.ToggleDuty(); t.ToggleRoute();
        bool one = t.RouteOpen && !t.DutyOpen;
        t.ToggleIntercom();
        one &= t.IntercomOpen && !t.RouteOpen;
        t.ToggleGuns();
        Check("map and intercom: only one sheet is up at a time", one && t.GunsOpen && !t.IntercomOpen);
        t.ToggleGuns();
        t.Select(null);
        t.Use(t.StationById("wartable"));
        Check("route map: the war table opens it", t.RouteOpen);
        t.ToggleRoute();
        t.SetDeck(0);
        t.ToggleIntercom();
        int there = Enumerable.Range(0, 3).First(d => t.Intercom.On(d).Count > 0);
        var said = t.CallDeck(there);
        Settle(t);
        bool spoke = said.Who != null && t.VoiceOf(said.Who) != null && Panel<IntercomPanel>(t).Said.Contains(said.Text);
        t.GoToCaller(2);
        Check("intercom: a call is spoken on the panel, and GO THERE changes the deck", spoke && !t.IntercomOpen && t.CurrentDeck == 2);
    }

    static void Sliders(Main main)
    {
        float was = Settings.Rumble;
        var o = new OptionsPanel();
        main.AddChild(o);
        o.Sliders["rumble"].Value = 0.25;
        bool moved = Mathf.IsEqualApprox(Settings.Rumble, 0.25f);
        Settings.Rumble = 0.9f;
        Settings.Load();
        bool kept = Mathf.IsEqualApprox(Settings.Rumble, 0.25f);
        o.Sliders["rumble"].Value = 0.0;
        Settings.Rumble = 1f;
        Settings.Load();
        Check("options: the hull rumble slider is written to the settings file and read back, all the way down to OFF", moved && kept && Settings.Rumble == 0f && Settings.Path.Contains("smoke"), Settings.Path);
        Settings.Rumble = was;
        Settings.Commit();
        o.QueueFree();
    }
}
