using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;
using IronCoffin.UI;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>Smoke part `labrun`: the science sheet, the bench, the rig and the person in the cage through the real scene, with the real keys and buttons.</summary>
public static class LabSceneTests
{
    const double Dt = 1.0 / 30.0;
    static TankScene _t;
    static LabPanel Sheet => _t.GetChildren().OfType<LabPanel>().First();

    static void Press(Key key) => _t._UnhandledInput(new InputEventKey { Pressed = true, Keycode = key, PhysicalKeycode = key });
    static void Wait(float seconds) { for (float s = 0; s < seconds; s += (float)Dt) _t._Process(Dt); }
    static void Turn(LabPage p) { Sheet.Turn(p); Sheet._Process(Dt); }
    /// <summary>Press the key on the sheet that says this. False if it is dead or not there.</summary>
    static bool Push(string label)
    {
        if (Sheet.Keys.FirstOrDefault(b => b.Text.StartsWith(label)) is not { Disabled: false } key) return false;
        key.EmitSignal(BaseButton.SignalName.Pressed);
        Sheet._Process(Dt);
        return true;
    }

    /// <summary>An ordinary day of planning with the first mission behind them.</summary>
    static TankSim Planning(Main main)
    {
        main.StartScramble();
        foreach (var c in main.State.Crew) c.Status = CrewStatus.Boarded;
        main.StartTank();
        _t = main.Tank;
        var s = _t.Sim;
        (_t.Cycle.StoryChance, _t.Cycle.BroadcastChance, s.ContactChance, _t.Cycle.WatchDelay) = (0f, 0f, 0f, 0f);
        s.Compliance = 60f;
        if (_t.Aegis.AwaitingReply) _t.Aegis.Answer(OrderReply.Obey);
        _t.Cycle.CloseTerminal();
        while (_t.Cycle.Briefing.Current is { } line) _t.Cycle.Briefing.Answer(line, 0);
        _t.Cycle.EndBriefing();
        while (_t.Cycle.Phase == DayPhase.Event) _t.Cycle.Choose(_t.Cycle.Current.Options.FindLastIndex(o => o.Enabled));
        s.Rations = s.Water = 60f; s.Pucks = 20f;
        return s;
    }

    public static void Run(Main main)
    {
        var s = Planning(main);
        Check("science scene: planning, eleven aboard, both scientists on Deck 2 with a berth of their own", _t.Planning && s.Living.Count() == 11 && new[] { "ashdown", "rook" }.All(id => _t.Crew.Any(c => c.Id == id && c.Zone == Zone.Habitat)), $"{_t.Cycle.Phase} {s.Living.Count()}");

        Press(Key.J); Sheet._Process(Dt);
        bool up = _t.LabOpen && Sheet.Shown.Contains(LabData.Line("empty"));
        Press(Key.J);
        bool down = !_t.LabOpen;
        Press(Key.H);
        bool drum = !_t.LabOpen;
        if (_t.LogOpen) Press(Key.H);
        Check("science scene: J opens the sheet and shuts it, and H is still the hacked log's alone", up && down && drum);

        Press(Key.J); Sheet._Process(Dt);
        bool moss = Push(LabData.Line("scrape")) && s.Lab.Freezer.Count == 1 && !Push(LabData.Line("scrape"));
        bool on = Push(LabData.Line("fast")) && s.Lab.OnBench != null;
        Press(Key.J);
        s.Vetting.Meet(LabData.Person("bram")).Options[0].Apply();
        s.Vetting.Begin(Probe.Scan);
        bool benched = false, scanned = false;
        _t.EndDay();
        for (int i = 0; i < 60 * 30 && _t.Cycle.Phase != DayPhase.Morning; i++)
        {
            _t._Process(Dt);
            benched |= _t.Crew.Any(c => c.AssignedStation == Lab.Bench && c.Id == "rook");
            scanned |= _t.Crew.Any(c => c.AssignedStation == Vetting.Rig);
            if (_t.Cycle.Phase == DayPhase.Event) _t.Cycle.Choose(_t.Cycle.Current.Options.FindLastIndex(o => o.Enabled));
            if (_t.Cycle.Phase == DayPhase.Action) _t.Cycle.CarryOn();
        }
        Check("science scene: moss from the drain traps goes on the bench, Rook goes to work on it by himself, somebody runs the scan, and both are done by the morning",
            moss && on && benched && scanned && (s.Lab.OnHold != null || s.Story.Has("lab_signed_alone")) && s.Vetting.Read("bram", Probe.Scan) != null, $"moss {moss} on {on} bench {benched} scan {scanned} hold {s.Lab.OnHold?.Pucks} {_t.Cycle.Phase}");

        s = Planning(main);
        s.Vetting.Meet(LabData.Person("wren")).Options[0].Apply();
        s.Vetting.Begin(Probe.Notes);
        s.Lab.Store("slag_crab"); s.Lab.Store("ash_lichen");
        s.Galley.Taste(50f);
        Press(Key.J);
        var tall = new List<string>();
        foreach (var p in new[] { LabPage.Science, LabPage.Vetting, LabPage.Galley })
        {
            Turn(p);
            foreach (var box in Sheet.FindChildren("*", "Container", true, false).OfType<Container>()) box.Notification((int)Container.NotificationSortChildren);
            if (Sheet.Shown.Contains('{') || Sheet.Shown.Contains('%') || Sheet.Shown.Length < 80) tall.Add($"{p}: {Sheet.Shown}");
            // what the last page left behind only goes at the end of the frame
            foreach (var old in Sheet.FindChildren("*", "", true, false).Where(n => n.IsQueuedForDeletion()).ToList()) old.Free();
            var high = Sheet.FindChildren("*", "PanelContainer", true, false).OfType<Control>().Max(c => c.GetCombinedMinimumSize().Y);
            if (high > 640f) tall.Add($"{p} is {high:0} tall");
        }
        Turn(LabPage.Vetting);
        bool secret = Vetting.Truths.All(x => !Sheet.Shown.Contains(x, System.StringComparison.OrdinalIgnoreCase));
        Check("science scene: all three pages fit, are filled in, and never say what somebody is", tall.Count == 0 && secret, string.Join("; ", tall));

        // the person behind the bars, and later on Deck 2, can be pointed at and sat down with
        _t.SetDeck(Rooms.IndexOf(CargoLift.Door));
        bool caged = Newcomers.Under(_t, Iso.ToScreen(new Vector2I(2, 4)) - new Vector2(0, 20f)) == "wren";
        bool let = Push(LabData.Line("doubt"));
        _t.SetDeck(Newcomers.Deck);
        bool here = Newcomers.Under(_t, Iso.ToScreen(LabData.Person("wren").Cell) - new Vector2(0, 20f)) == "wren";
        Check("science scene: a newcomer waits in 3-D, is let in from the sheet, and then stands on Deck 2", caged && let && here && s.Story.Has("doubted_wren"), $"{caged} {let} {here}");
        Press(Key.J);
        SaveGame.Delete();
    }
}
