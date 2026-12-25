using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;
using IronCoffin.UI;
using static IronCoffin.Tests.SmokeTests;
using Shutdown = IronCoffin.Phase2.Shutdown;

namespace IronCoffin.Tests;

/// <summary>Smoke part `darkrun` (v0.32): the vote, the eight drawers and the silence afterwards through the real scene, with its real screens and keys,
/// then the dark hull saved and continued, once with each Hale.</summary>
public static class DarkRunTests
{
    static TankScene _t;
    static void Go(float seconds) { for (float f = 0; f < seconds; f += 1f / 30f) _t._Process(1.0 / 30.0); }
    static T Panel<T>() where T : Node => _t.GetChildren().OfType<T>().First();
    static string Words(Node n) => string.Join("\n", n.FindChildren("*", "Label", true, false).Concat(n.FindChildren("*", "Button", true, false)).OfType<Control>().Where(c => c.IsVisibleInTree()).Select(c => (c as Label)?.Text ?? ((Button)c).Text));

    public static void Run(Main main)
    {
        bool was = App.FemaleHale;
        try { foreach (bool her in new[] { false, true }) One(main, her); }
        finally { App.FemaleHale = was; SaveGame.Delete(); }
    }

    static void One(Main main, bool her)
    {
        string who = her ? "female Hale" : "male Hale";
        App.FemaleHale = her;
        main.StartScramble();
        foreach (var c in main.State.Crew) c.Status = CrewStatus.Boarded;
        main.StartTank();
        _t = main.Tank;
        var (s, day) = (_t.Sim, _t.Cycle);
        (day.StoryChance, day.BroadcastChance, s.ContactChance, day.WatchDelay) = (0f, 0f, 0f, 0.05f);
        if (_t.Aegis.AwaitingReply) _t.Aegis.Answer(OrderReply.Obey);
        day.CloseTerminal(); Go(1f);
        while (day.Briefing.Current is { } line) day.Briefing.Answer(line, 0);
        day.EndBriefing(); Clear(); _t.CloseSheets();
        s.March.Done.AddRange(new[] { "live_fire", "relay_mast", "blind_zone", "long_table", "bone_yard" });
        s.GiveMission("salt_cistern");
        s.Story.Flags.UnionWith(new[] { "rig_seen", "rig_boarded", "rig_memo", "rig_spawn", "rook_turned", "proof_hunger", "proof_hazards" });

        if (!her) // the map window with the longest names it will ever hold
        {
            var march = s.March.Capture();
            string off = "";
            var map = Panel<RoutePanel>();
            foreach (var m in RouteData.Missions)
            {
                s.GiveMission(m.Id);
                s.March.Take(s.March.Map.Shortest);
                if (!_t.RouteOpen) _t.ToggleRoute();
                map._Process(0.03);
                foreach (var c in map.FindChildren("*", "Container", true, false).OfType<Container>()) c.Notification((int)Container.NotificationSortChildren);
                if (!CapTests.Fits(map)) off += $"{m.Id}: {CapTests.Where(map)}  ";
            }
            _t.ToggleRoute();
            Check("dark run: the map window stays on the screen in every circle", off == "", off);
            s.March.Restore(march);
            s.March.Done.AddRange(new[] { "live_fire", "relay_mast", "blind_zone", "long_table", "bone_yard" }.Except(s.March.Done).ToList());
        }

        var view = Panel<ShutdownView>();
        var modal = Panel<EventModal>();
        day.Interrupt(StoryData.Card(s, StoryData.Event("rig_hall"))); modal._Process(0.03);
        Check($"dark run ({who}): the rig's hall is shown on its card", modal.FindChildren("*", "TextureRect", true, false).OfType<TextureRect>().Any(x => x.IsVisibleInTree() && x.Texture != null));
        Clear();

        day.Interrupt(StoryData.Card(s, StoryData.Event("aegis_vote"))); modal._Process(0.03); view._Process(0.03);
        Check($"dark run ({who}): the vote is an ordinary card with the count on it", !view.Open && Words(modal).Contains(Ballot.Tally(s)), Ballot.Tally(s));
        day.Choose(0); // SHUT IT DOWN
        int seen = 0, keyed = 0; bool alone = true, slow = true, waited = true;
        for (int i = 0; i < 80 && !(s.Dark && day.Phase != DayPhase.Event); i++)
        {
            if (day.Phase != DayPhase.Event) { day.Tick(0.1); continue; }
            view._Process(0.03); modal._Process(0.03);
            if (day.Current is not { Drawer: > 0 } card) { day.Choose(0); continue; }
            alone &= view.Open && !modal.GetChildren().OfType<UiRoot>().Any(r => r.Visible);
            waited &= !view.Typing || view.Keys == 0;
            if (!card.Kind.EndsWith("_after")) { seen++; slow &= view.Typing && view.Reading.Length / ShutdownView.Pace[card.Drawer - 1] > 4f; }
            if (view.Typing) Press(view, Key.Space);
            view._Process(0.03);
            if (view.Keys == card.Options.Count) keyed++;
            var now = day.Current;
            Press(view, Key.Key1);
            if (day.Current == now && day.Phase == DayPhase.Event) break;
        }
        view._Process(0.03);
        Check($"dark run ({who}): eight drawers, each on a screen of its own, by the keyboard alone", s.Dark && seen == Shutdown.Drawers && alone && keyed >= seen && !view.Open, $"{seen} drawers, {keyed} answered, alone {alone}, dark {s.Dark}, {day.Phase} {day.Current?.Title}");
        Check($"dark run ({who}): it is given time to talk, and nothing can be pressed until it has finished", slow && waited);
        Clear(); Go(0.5f);

        float compliance = s.Compliance; s.Compliance -= 20f;
        var hud = Panel<TankHud>(); hud._Process(0.03);
        Check($"dark run ({who}): the deck says so (HUD, desk, no compliance)", _t.StationById("terminal").Name == Shutdown.Line("station") && !Words(hud).Contains("COMPLIANCE") && s.Compliance == compliance, Words(hud).Replace('\n', '|')[..200]);
        _t.EndDay();
        for (int i = 0; i < 30000 && day.Phase != DayPhase.Morning; i++)
        {
            _t._Process(1.0 / 30.0);
            if (day.Phase == DayPhase.Event) day.Choose(day.Current.Options.FindLastIndex(o => o.Enabled));
            else if (day.Phase == DayPhase.Action) _t.CarryOn();
            else if (s.MustPlot) { s.March.Take(s.March.Map.Shortest); s.March.Underway = s.March.Committed = true; }
        }
        var log = Panel<TerminalOverlay>(); for (int i = 0; i < 200; i++) log._Process(0.1);
        Check($"dark run ({who}): the morning after, no order, only a log kept by hand", day.Phase == DayPhase.Morning && !_t.Aegis.AwaitingReply && Words(log).Contains(Shutdown.Line("station")) && !Words(log).Contains("OBEY"), Words(log).Replace('\n', '|') is var w && w.Length > 300 ? w[..300] : w);

        var how = s.Shutdown.How; string kept = Json.Stringify(s.Shutdown.Capture());
        Check($"dark run ({who}): saved and continued: still dark, and still {how}", SaveGame.Write(_t) && main.ContinueRun() && (_t = main.Tank).Sim.Dark && _t.Sim.Shutdown.How == how && how != DarkKind.None && Json.Stringify(_t.Sim.Shutdown.Capture()) == kept && App.FemaleHale == her, $"{SaveGame.LastError} {kept}");
        Go(0.1f);
        Check($"dark run ({who}): and the desk is still the crew's own", _t.StationById("terminal").Name == Shutdown.Line("station"));
    }

    static void Press(ShutdownView v, Key k) => v._UnhandledInput(new InputEventKey { Pressed = true, PhysicalKeycode = k, Keycode = k });
    static void Clear() { for (int i = 0; i < 30; i++) { if (_t.Cycle.Phase == DayPhase.Event) _t.Cycle.Choose(_t.Cycle.Current.Options.FindLastIndex(o => o.Enabled)); else if (_t.Sim.Events.Count > 0) _t.Cycle.Tick(0.1); else return; } }
}
