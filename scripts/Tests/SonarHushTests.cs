using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Audio;
using IronCoffin.Core;
using IronCoffin.Phase2;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>Smoke part `hush` (lock 38), through the real scene: with a contact out there and the gunnery station open the note is heard;
/// then each thing that must silence it is done by itself, the note must stop and the ring be cut off, and undoing that one thing must
/// bring it back. That last step is what shows the silence came from the thing tested and not from something left over.</summary>
public static partial class SonarTests
{
    public static void Hush(Main main)
    {
        _t = MissionTests.Board(main);
        var (s, c) = (_t.Sim, _t.Cycle);
        c.StoryChance = 0f; c.BroadcastChance = 0f; s.ContactChance = 0f;
        _t.Opening.Next(); _t.Opening.Next(); _t.Opening.Skip();
        _t.TakeRoad(true);
        _t.CommitRoad();
        var staff = s.StaffCount;
        Sfx.I.Played += Ear;
        try { Silences(main, s); }
        finally
        {
            Sfx.I.Played -= Ear; s.StaffCount = staff;
            if (main.Pause.IsOpen) main.Pause.Toggle();
            if (s.SilentRunning) s.SetSilentRunning(false);
            if (_t.ScopeOpen) _t.CloseScope();
        }
        SaveGame.Delete();
    }

    static readonly float Turn = Mathf.Tau / 2.1f;

    /// <summary>Station open, contact on the glass, everything manned: the note is there.</summary>
    static bool Sounds(TankSim s)
    {
        if (!s.Threat.Active) Contact(s, 200f, 50f);
        if (!_t.ScopeOpen) _t.ToggleScope();
        return _t.ScopeOpen && Listen(Turn * 1.3f) >= 1 && Sfx.I.Sounding(Sonar.Return);
    }

    static void Silences(Main main, TankSim s)
    {
        s.StaffCount = id => 1;
        Check("hush: station open, radar manned, a contact on the glass: the note is heard", Sounds(s));

        void Kills(string what, Action make, Action undo)
        {
            bool before = Sounds(s);
            make();
            Listen(0.5f); // long enough for the ring to be faded out
            int notes = Listen(Turn * 2f);
            bool cut = !Sfx.I.Sounding(Sonar.Return) && !Sfx.I.Sounding(Sonar.Out);
            undo();
            bool back = Sounds(s);
            Check($"hush: {what}: no note, the ring cut off, and it comes back afterwards", before && notes == 0 && cut && back, $"before {before} notes {notes} cut {cut} back {back}");
        }

        Kills("an empty glass", () => { s.Threat.Active = false; s.Sights.Moved(false); }, () => Contact(s, 200f, 50f));
        Kills("nobody at the radar", () => s.StaffCount = id => id == "radar" ? 0 : 1, () => s.StaffCount = id => 1);
        Kills("Silent Running", () => s.SetSilentRunning(true), () => s.SetSilentRunning(false));
        Kills("Esc", () => main.Pause.Toggle(), () => main.Pause.Toggle());
        Kills("the station shut", () => _t.CloseScope(), () => { });
        foreach (int deck in new[] { 0, 1, 2 })
            Kills($"looking at Deck {deck + 1} with the station shut", () => { _t.CloseScope(); _t.SetDeck(deck); }, () => _t.SetDeck(0));
        var menus = new (string name, Action open, Action shut)[]
        {
            ("the radio", _t.ToggleRadio, _t.ToggleRadio), ("the comms log", _t.OpenDossier, _t.ToggleRadio), ("the codex", _t.OpenCodex, _t.ToggleRadio),
            ("the sector map", _t.ToggleRoute, _t.CloseRoute), ("the intercom", _t.ToggleIntercom, _t.ToggleIntercom), ("the gunnery log", _t.ToggleGuns, _t.ToggleGuns),
            ("the science sheet", () => { s.March.Stations = false; _t.ToggleLab(); }, () => { _t.ToggleLab(); s.March.Stations = true; }), ("the Duty Board", _t.ToggleDuty, _t.ToggleDuty), ("the care sheet", _t.ToggleCare, _t.ToggleCare),
            ("a personnel file", () => _t.OpenFile(_t.Crew.First(p => p.Id == "okafor")), _t.CloseFile),
        };
        foreach (var (name, open, shut) in menus)
            Kills(name, () => { open(); if (_t.ScopeOpen) _t.CloseScope(); }, shut);
        // the care sheet is not to be had while everybody is held at stations (lock 27), so it changes nothing here
        var stays = menus.Where(m => m.name != "the care sheet").Where(m => { if (!_t.ScopeOpen) _t.ToggleScope(); m.open(); bool still = _t.ScopeOpen; m.shut(); return still; }).Select(m => m.name).ToList();
        Check("hush: opening any other panel shuts the station by itself", stays.Count == 0, string.Join(", ", stays));

        // a jammed set: the Blind Zone's own rule decides when, so look for a watch in which it is
        var blind = RouteData.Missions.FirstOrDefault(m => m.Blind > 0);
        var (day, watch) = (s.Day, s.Watch);
        (int d, int w)? jam = null, clear = null;
        if (blind != null)
        {
            s.GiveMission(blind.Id);
            s.March.Used.Add(blind.Lure); // under the tar (v0.30)
            for (int d = 2; d < 60 && (jam == null || clear == null); d++)
                for (int w = 0; w < 4; w++)
                {
                    (s.Day, s.Watch) = (d, w);
                    if (s.RadarJammed) jam ??= (d, w); else clear ??= (d, w);
                }
        }
        Check("hush: the Blind Zone has watches with the radar jammed and watches with it clear", jam != null && clear != null);
        if (jam != null && clear != null)
        {
            (s.Day, s.Watch) = clear.Value;
            Kills("a jammed radar, manned and powered", () => (s.Day, s.Watch) = jam.Value, () => (s.Day, s.Watch) = clear.Value);
        }
        (s.Day, s.Watch) = (day, watch);

        // nothing but the two radar sounds was ever played by the ear, and the old ping is gone for good
        Heard.Clear();
        Sounds(s);
        Check("hush: the old 'ping' sound is never played", Heard.All(h => h.name != "ping"));
        s.Threat.Active = false; s.Sights.Moved(false);
    }
}
