using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Audio;
using IronCoffin.Core;
using IronCoffin.Phase2;
using IronCoffin.UI;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>v0.26: the radar's note. `sonar` = the rules and the sound itself, without a scene. `sonarrun` = the real scene with an ear on the
/// sound player: nothing from the decks, the HUD radar, another menu, an empty glass, a dead set, Esc or a shut station; a note for every pass
/// of the beam over a contact at the gunnery station, and only there.</summary>
public static partial class SonarTests
{
    static float[] Samples(AudioStreamWav w) => Enumerable.Range(0, w.Data.Length / 2).Select(i => (short)(w.Data[i * 2] | w.Data[i * 2 + 1] << 8) / 30000f).ToArray();
    static float Rms(float[] d, float from, float to) { int a = (int)(from * Synth.Rate), b = Mathf.Min(d.Length, (int)(to * Synth.Rate)); double sum = 0; for (int i = a; i < b; i++) sum += d[i] * d[i]; return Mathf.Sqrt((float)(sum / Mathf.Max(1, b - a))); }
    /// <summary>How much of one pitch there is in a stretch of the sound.</summary>
    static float Tone(float[] d, float hz, float from, float to)
    {
        int a = (int)(from * Synth.Rate), b = Mathf.Min(d.Length, (int)(to * Synth.Rate));
        double re = 0, im = 0;
        for (int i = a; i < b; i++) { double ph = Mathf.Tau * hz * i / Synth.Rate; re += d[i] * System.Math.Cos(ph); im += d[i] * System.Math.Sin(ph); }
        return (float)(System.Math.Sqrt(re * re + im * im) / Mathf.Max(1, b - a));
    }

    public static void Pure()
    {
        var r = new StoryRig(5151);
        r.Morning(_ => OrderReply.Defy);
        var s = r.Sim;
        var manned = new HashSet<string> { "radar" };
        s.StaffCount = id => manned.Contains(id) ? 1 : 0;
        s.Threat.Active = false;
        bool empty = Sonar.Echoes(s).Count == 0;
        s.Sights.Ping(); // ground clutter and wreckage on the glass: still nothing that answers
        empty &= s.Sights.Swept && Sonar.Echoes(s).Count == 0;
        s.Threat.Active = true; s.Threat.Kind = "ENEMY WALKER"; s.Threat.Bearing = 140f; s.Threat.Distance = 70f; s.Threat.Scene = "";
        s.Sights.Moved(false);
        var smear = Sonar.Echoes(s);
        s.Sights.Ping();
        var fix = Sonar.Echoes(s);
        bool one = smear.Count == 1 && !smear[0].Fixed && Mathf.Abs(Periscope.Off(smear[0].Bearing, 140f)) <= 12f && fix.Count == 1 && fix[0] == new Echo(140f, 70f, true);
        manned.Clear();
        bool unmanned = Sonar.Echoes(s).Count == 0;
        manned.Add("radar"); s.SetSilentRunning(true);
        bool silent = Sonar.Echoes(s).Count == 0;
        s.SetSilentRunning(false);
        s.Story.GhostDay = s.Day; s.Story.GhostBearing = 300f;
        var two = Sonar.Echoes(s);
        s.Story.GhostDay = 0;
        Check("sonar: an empty glass answers nothing, ground clutter included; a contact is one echo, smeared until it is pinged; an unmanned or silent set is dead", empty && one && unmanned && silent, $"{empty} {one} {unmanned} {silent}");
        Check("sonar: a false return answers the beam as well, on its own bearing", two.Count == 2 && two[1] == new Echo(300f, Sonar.GhostRange, false));

        Echo near = new(0f, 12f, true), mid = new(0f, 60f, true), far = new(0f, 110f, true);
        bool gentle = Sonar.Db(near) > Sonar.Db(mid) && Sonar.Db(mid) > Sonar.Db(far) && Sonar.Pitch(near) > Sonar.Pitch(mid) && Sonar.Pitch(mid) > Sonar.Pitch(far)
            && Sonar.Pitch(near) / Sonar.Pitch(far) < 1.15f && Sonar.Db(near) - Sonar.Db(far) is > 3f and < 10f && Sonar.Db(near) <= -9f && Sonar.Db(mid with { Fixed = false }) < Sonar.Db(mid);
        Check("sonar: nearer is a little louder and a little higher, never by much, and a smear is fainter than a fix", gentle, $"{Sonar.Db(far):0.0} to {Sonar.Db(near):0.0} dB, pitch {Sonar.Pitch(far):0.00} to {Sonar.Pitch(near):0.00}");

        // one turn of the beam in small steps: exactly one crossing for each bearing, wherever the turn begins
        var bad = new List<string>();
        foreach (float bearing in new[] { 0f, 37f, 90f, 181f, 269.5f, 359f })
            foreach (float start in new[] { 0f, 1.3f, 4.4f, 6.2f })
            {
                int hits = 0;
                float at = start;
                for (int i = 0; i < 400; i++) { float next = Mathf.PosMod(at + Mathf.Tau / 400f, Mathf.Tau); if (Sonar.Crossed(at, next, bearing)) hits++; at = next; }
                if (hits != 1) bad.Add($"{bearing} from {start}: {hits}");
            }
        Check("sonar: the beam strikes a bearing exactly once a turn, and a beam that stands still strikes nothing", bad.Count == 0 && !Sonar.Crossed(1f, 1f, 147.3f), string.Join("; ", bad.Take(4)));

        var sounds = Synth.Build();
        sounds.TryGetValue(Sonar.Return, out var ret); sounds.TryGetValue(Sonar.Out, out var send);
        bool have = ret != null && send != null && ret.Bus == AudioBuses.Sfx && send.Bus == AudioBuses.Sfx && !sounds.ContainsKey("ping");
        Check("sonar: the echo and the pulse are synthesised, on the SFX slider, and the old thin ping is gone", have);
        if (!have) return;
        var d = Samples(ret.Stream);
        float low = Tone(d, 742f, 0f, 0.3f), under = Tone(d, 371f, 0f, 0.3f), ring = Tone(d, 742f * 2.76f, 0f, 0.08f), off = Tone(d, 1500f, 0f, 0.3f), thin = Tone(d, 1150f, 0f, 0.3f);
        Check("sonar: a heavy note (about 740 Hz with its low octave under it), not the thin 1150 Hz one, with a short metal ring on the strike", low > 6f * off && low > 6f * thin && under > 0.2f * low && ring > 4f * Tone(d, 742f * 2.76f, 0.6f, 0.68f) && ring > 0.05f * low, $"{low:0.000} {under:0.000} ring {ring:0.000} off {off:0.0000}");
        float before = Rms(d, 0.29f, 0.335f), echo = Rms(d, 0.345f, 0.39f), tail = Rms(d, 1.4f, 1.6f), peak = d.Max(System.Math.Abs), end = Rms(d, d.Length / (float)Synth.Rate - 0.03f, 99f);
        Check("sonar: it comes back as an echo a third of a second on, rings for more than a second, ends in silence and never clips", echo > before * 1.08f && tail > 0.02f * Rms(d, 0f, 0.1f) && d.Length > 2 * Synth.Rate && end < 0.004f && peak < 0.98f, $"echo {before:0.000} -> {echo:0.000}, tail {tail:0.0000}, peak {peak:0.00}, end {end:0.0000}");
        var o = Samples(send.Stream);
        Check("sonar: the pulse going out is the deeper of the two", Tone(o, 524f, 0f, 0.3f) > 4f * Tone(o, 742f, 0f, 0.3f) && o.Max(System.Math.Abs) < 0.98f);
    }

    // ---------- through the real scene ----------
    const double Dt = 1.0 / 30.0;
    static TankScene _t;
    static readonly List<(string name, float db, float pitch)> Heard = new();
    static void Ear(string name) { if (name is Sonar.Return or Sonar.Out or "ping") Heard.Add((name, 0f, 0f)); }

    /// <summary>Run everything that could make the sound for a while, and count what was heard.</summary>
    static int Listen(float seconds)
    {
        Heard.Clear();
        var hud = _t.GetChildren().OfType<TankHud>().First();
        var small = hud.FindChildren("*", nameof(RadarDisplay), true, false).OfType<RadarDisplay>().ToList();
        for (float at = 0; at < seconds; at += (float)Dt)
        {
            if (_t.CanProcess()) { _t._Process(Dt); hud._Process(Dt); _t.Station._Process(Dt); _t.Station.Radar._Process(Dt); foreach (var r in small) r._Process(Dt); }
            _t.Station.Ear._Process(Dt);
            Sfx.I._Process(Dt);
        }
        return Heard.Count(h => h.name == Sonar.Return);
    }

    public static void Run(Main main)
    {
        _t = MissionTests.Board(main);
        var (s, c) = (_t.Sim, _t.Cycle);
        c.StoryChance = 0f; c.BroadcastChance = 0f; s.ContactChance = 0f;
        _t.Opening.Next(); _t.Opening.Next(); _t.Opening.Skip();
        _t.TakeRoad(true);
        _t.CommitRoad();
        var staff = s.StaffCount;
        Sfx.I.Played += Ear;
        try { Rounds(main, s); }
        finally { Sfx.I.Played -= Ear; s.StaffCount = staff; if (main.Pause.IsOpen) main.Pause.Toggle(); if (_t.ScopeOpen) _t.CloseScope(); }
        SaveGame.Delete();
    }

    static void Contact(TankSim s, float bearing, float range)
    {
        s.Threat.Active = true; s.Threat.Kind = "ENEMY WALKER"; s.Threat.Bearing = bearing; s.Threat.Distance = range; s.Threat.Scene = "";
        s.Sights.Moved(false);
    }

    static void Rounds(Main main, TankSim s)
    {
        s.StaffCount = id => 1;
        float turn = Mathf.Tau / 2.1f; // seconds for the beam to go round once
        bool hands = _t.AtInstruments;
        s.Threat.Active = false;
        _t.ToggleScope();
        bool open = _t.ScopeOpen;
        int empty = Listen(turn * 2f);
        _t.PingRadar();
        int clutter = Listen(turn * 2f);
        bool pulse = Heard.Count == 0; // the pulse itself went out before we began to listen
        Check("sonar: at the station with nothing on the glass there is not one echo, pinged or not", hands && open && empty == 0 && clutter == 0 && pulse, $"{hands} {open} {empty} {clutter}");

        _t.CloseScope();
        Contact(s, 200f, 50f);
        int decks = 0;
        foreach (int deck in new[] { 0, 1, 2 }) { _t.SetDeck(deck); decks += Listen(turn * 1.5f); }
        _t.SetDeck(0);
        Check("sonar: a contact on the HUD radar is not heard from any deck while the station is shut", decks == 0 && Sonar.Echoes(s).Count == 1 && !Sfx.I.Sounding(Sonar.Return), $"{decks}");
        var others = new (string name, System.Action open, System.Action shut)[] { ("radio", _t.ToggleRadio, _t.ToggleRadio), ("map", _t.ToggleRoute, _t.ToggleRoute), ("intercom", _t.ToggleIntercom, _t.ToggleIntercom), ("gun log", _t.ToggleGuns, _t.ToggleGuns) };
        var loud = new List<string>();
        foreach (var (name, on, off) in others) { on(); if (Listen(turn * 1.2f) > 0) loud.Add(name); off(); }
        Check("sonar: nor while the radio, the map, the intercom or the gun log is being read", loud.Count == 0, string.Join(", ", loud));

        _t.ToggleScope();
        int smear = Listen(turn * 3f + 0.2f);
        Heard.Clear();
        _t.PingRadar();
        bool sent = Heard.Count(h => h.name == Sonar.Out) == 1;
        int fix = Listen(turn * 3f + 0.2f);
        Check("sonar: with the station open the contact answers once for every turn of the beam, smeared or fixed, and a ping sends one pulse out", smear == 3 && fix == 3 && sent && Sfx.I.Sounding(Sonar.Return), $"{smear} {fix} {sent}");

        Contact(s, 200f, 50f); s.Story.GhostDay = s.Day; s.Story.GhostBearing = 20f;
        int both = Listen(turn * 2f + 0.2f);
        s.Story.GhostDay = 0;
        Check("sonar: two things on the glass are two notes a turn", both == 4, $"{both}");

        Listen(turn * 0.6f);
        s.Threat.Active = false; s.Sights.Moved(false);
        int gone = Listen(turn * 2f);
        Check("sonar: the contact gone, the ring is cut off and nothing follows", gone == 0 && !Sfx.I.Sounding(Sonar.Return));

        Contact(s, 200f, 50f);
        bool ringing = Listen(turn * 1.2f) >= 1 && Sfx.I.Sounding(Sonar.Return);
        main.Pause.Toggle();
        int paused = Listen(turn * 2f);
        bool hushed = !Sfx.I.Sounding(Sonar.Return);
        main.Pause.Toggle();
        Check("sonar: Esc cuts it off in mid ring and nothing sounds while the game is paused", ringing && paused == 0 && hushed, $"{ringing} {paused} {hushed}");

        s.StaffCount = id => id == "radar" ? 0 : 1;
        int blind = Listen(turn * 2f);
        s.StaffCount = id => 1;
        s.SetSilentRunning(true);
        int silent = Listen(turn * 2f);
        s.SetSilentRunning(false);
        Check("sonar: nobody at the radar, or Silent Running: the set is dead and so is the note", blind == 0 && silent == 0, $"{blind} {silent}");

        if (!_t.ScopeOpen) _t.ToggleScope();
        bool again = Listen(turn * 1.2f) >= 1 && Sfx.I.Sounding(Sonar.Return);
        _t.ToggleScope();
        int shut = Listen(turn * 2f);
        Check("sonar: leaving the station cuts it off, and the contact that is still out there stays unheard", again && shut == 0 && !_t.ScopeOpen && !Sfx.I.Sounding(Sonar.Return) && Sonar.Echoes(s).Count == 1, $"{again} {shut}");
        s.Threat.Active = false; s.Sights.Moved(false);
    }
}
