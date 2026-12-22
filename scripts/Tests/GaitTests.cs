using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Audio;
using IronCoffin.Core;
using IronCoffin.Phase2;
using IronCoffin.UI;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>v0.18: nothing walks, sways or thumps unless a watch of road is running (or a fight on it), checked through the real scene with an
/// ear on the sound player; and the footfall itself is bass, not click.</summary>
public static class GaitTests
{
    const double Dt = 1.0 / 30.0;

    // ---------- the sound of a foot ----------
    /// <summary>Share of a sound's energy above a frequency (24 dB an octave).</summary>
    static float Above(float[] data, float hz)
    {
        var high = (float[])data.Clone();
        float a = 1f - Mathf.Exp(-Mathf.Tau * hz / Synth.Rate);
        for (int pass = 0; pass < 4; pass++)
        {
            float low = 0f;
            for (int i = 0; i < high.Length; i++) { low += a * (high[i] - low); high[i] -= low; }
        }
        return Power(high, 0f, 9f) / Power(data, 0f, 9f);
    }

    static float Power(float[] d, float from, float to)
    {
        float sum = 0f;
        for (int i = (int)(from * Synth.Rate); i < Mathf.Min(d.Length, (int)(to * Synth.Rate)); i++) sum += d[i] * d[i];
        return sum;
    }

    public static void Pure()
    {
        var feet = Footfall.Decks.Select(Footfall.Step).ToArray();
        var sub = Footfall.Step(Footfall.Sub);
        var all = feet.Append(sub).ToArray();
        Check("footfall: bass and nothing else: next to no energy above 400 Hz on any deck", all.All(f => Above(f, 400f) < 0.005f), string.Join(" / ", all.Select(f => $"{Above(f, 400f) * 100f:0.000}%")));
        float peak = feet.Zip(DeckMix.StepLevel, (f, level) => f.Max(Mathf.Abs) * level).Max() + sub.Max(Mathf.Abs);
        Check("footfall: with the sub-bass at full rumble it still stays under full scale, and it starts and ends at nothing", peak <= 1.001f && all.All(f => Mathf.Abs(f[0]) < 0.01f && Mathf.Abs(f[^1]) < 0.001f), $"peak {peak:0.00}");
        var ring = feet.Select(f => Power(f, 0.9f, 9f)).ToArray();
        Check("footfall: the deck rings on longer the nearer it is to the legs", ring[0] < ring[1] && ring[1] < ring[2], string.Join(" / ", ring.Select(r => $"{r:0.0}")));
        var mix = Enumerable.Range(0, 3).Select(d => DeckMix.For(d, 1f, true)).ToArray();
        Check("footfall: the sub-bass follows the rumble slider down to nothing at OFF, and is heaviest on Deck 3", mix[0].Sub < mix[1].Sub && mix[1].Sub < mix[2].Sub
            && Enumerable.Range(0, 3).All(d => DeckMix.For(d, 1f, true, rumble: 0f) is { Sub: 0f, StepLevel: > 0f } && Mathf.IsEqualApprox(DeckMix.For(d, 1f, true, rumble: 0.5f).Sub, mix[d].Sub / 2f)));
    }

    // ---------- the real scene ----------
    static TankScene _t;
    static RoutePanel _map;
    static TankHud _hud;
    static readonly List<string> Heard = new();
    static void Ear(string name) { if (TankScene.MarchSounds.Contains(name)) Heard.Add(name); }

    /// <summary>Run the scene as the game does, and report anything that moved: footfalls, the cycle, the camera, the loops, the hologram.</summary>
    static string Moves(float seconds, System.Func<bool> until = null)
    {
        Heard.Clear();
        var (steps, phase) = (_t.Walk.Steps, _t.Walk.Phase);
        bool cycle = false, sway = false, loops = false, holo = false;
        for (float s = 0; s < seconds && until?.Invoke() != true; s += (float)Dt)
        {
            _t._Process(Dt);
            _map._Process(Dt); _map.View._Process(Dt); _hud._Process(Dt);
            cycle |= _t.Walk.Phase != phase || _t.Walk.Force > 0f;
            sway |= _t.View.Node.Offset != Vector2.Zero;
            loops |= Sfx.I.LoopPlaying("march") || Sfx.I.LoopPlaying("pistons");
            holo |= _map.View.IsVisibleInTree() && (_map.View.Track.Gait > 0f || _map.View.Track.State == HoloState.Walking);
        }
        return string.Join(" ", new[] { _t.Walk.Steps != steps ? "steps" : "", cycle ? "cycle" : "", sway ? "sway" : "", loops ? "loops" : "", holo ? "hologram" : "", Heard.Count > 0 ? "sound" : "" }.Where(x => x != ""));
    }

    /// <summary>Give the last echo its moment, then nothing may move.</summary>
    static string Still(float seconds)
    {
        int steps = _t.Walk.Steps;
        Moves(WalkCycle.Settle + 0.2f);
        Sfx.I._Process(1.0);
        return (_t.Walk.Steps != steps || Heard.Count > 0 ? "late step " : "") + Moves(seconds);
    }

    public static void Run(Main main)
    {
        _t = MissionTests.Board(main);
        _map = _t.GetChildren().OfType<RoutePanel>().First();
        _hud = _t.GetChildren().OfType<TankHud>().First();
        var (s, c, rumble) = (_t.Sim, _t.Cycle, Settings.Rumble);
        c.StoryChance = 0f; c.BroadcastChance = 0f; s.ContactChance = 0f;
        Settings.Rumble = 1f;
        Sfx.I.Played += Ear;
        try { Quiet(s, c); Road(main, s, c); }
        finally { Sfx.I.Played -= Ear; Settings.Rumble = rumble; if (main.Pause.IsOpen) main.Pause.Toggle(); }
        SaveGame.Delete();
    }

    static void Quiet(TankSim s, DayCycle c)
    {
        string found = Moves(4f);
        _t.Opening.Next(); _t.Opening.Next();
        found += Moves(4f);
        _t.Opening.Skip();
        found += Moves(3f);
        _t.TakeRoad(true);
        found += Moves(3f);
        Check("gating: nothing walks through the dispatch, battle stations and the map", found == "", found);
        _t.CommitRoad();
        for (int d = 0; d < 3; d++) { _t.SetDeck(d); found += Moves(6f); }
        _t.ToggleRoute();
        found += Moves(6f);
        Check("gating: with the road set and the clock stopped there is no footfall, no walk cycle, no sway, no engine and no walking hologram, on any deck", found == "" && _t.Planning && s.March.Underway && _t.Motion == HullState.Ready
            && _map.View.Track.State == HoloState.StandingBy && s.March.Status(s).StartsWith("WAITING"), found);
        _t.ToggleRoute();

        _t.ToggleSilent();
        _hud._Process(Dt);
        bool sign = _hud.Silent.Visible && _hud.Silent.Text.Contains("[SPACE]") && _t.Motion == HullState.Silent;
        _t.EndDay();
        found = Moves(30f, () => c.Phase != DayPhase.Resolving || !_hud.Silent.Visible && s.Watch < s.WatchesPerDay);
        Check("silent running: a whole day held still, and the sign on the HUD says so from planning to the last watch", sign && found == "" && _t.Planning && s.Day == 2 && s.March.Walked == 0 && _hud.Silent.Visible, found);
        _t.ToggleSilent();
        _hud._Process(Dt);
        Check("silent running: the sign goes with it, and stays down when there is no road for the hull to walk", !_hud.Silent.Visible && _t.Motion == HullState.Ready && SilentBanner.Reason(new StoryRig(3).Sim, true) == "");
    }

    static void Road(Main main, TankSim s, DayCycle c)
    {
        // WALK ON: everything starts together
        c.WatchDelay = 60f;
        _t.SetDeck(2);
        _t.EndDay();
        _t.ToggleRoute();
        Moves(0.5f);
        float was = _map.View.Track.Shown;
        string found = Moves(12f);
        Check("gating: WALK ON starts the footfalls, the sway, the engines and the hologram together", found == "steps cycle sway loops hologram sound" && _t.Motion == HullState.Marching && Heard.Contains("step_deep") && Heard.Contains("step_sub")
            && _map.View.Track.Shown > was && _map.View.Track.Step == _t.Walk.Stride, found);
        Settings.Rumble = 0f;
        Moves(6f);
        bool off = !Heard.Contains("step_sub") && Heard.Contains("step_deep") && _t.View.Node.Offset == Vector2.Zero;
        Settings.Rumble = 1f;
        Check("rumble at OFF: no shake and no sub-bass, only the softer footfall", off);
        _t.ToggleRoute();

        // Esc stops the clock and the sound with it
        Moves(3f);
        var held = (_t.Walk.Steps, _t.Walk.Phase);
        main.Pause.Toggle();
        bool hushed = TankScene.MarchSounds.All(n => !Sfx.I.Sounding(n)) && !_t.CanProcess();
        Sfx.I._Process(1.0);
        hushed &= !Sfx.I.LoopPlaying("march") && !Sfx.I.LoopPlaying("pistons") && held == (_t.Walk.Steps, _t.Walk.Phase);
        main.Pause.Toggle();
        found = Moves(4f);
        Check("pause: [Esc] silences the march and freezes the stride; resuming picks it up again", hushed && found.Contains("steps") && found.Contains("loops"), found);

        // cards: a fight keeps her moving, anything else stops her
        void Open(GameEvent card) { s.Events.Clear(); s.Events.Enqueue(card); Moves(1f, () => c.Phase == DayPhase.Event); }
        void Shut() { while (c.Phase == DayPhase.Event) { c.Choose(c.Current.Options.FindLastIndex(o => o.Enabled)); } }
        Open(s.HaltCard(s.March.Map.Nodes.First(n => n.Halt != ""), new()));
        found = Still(6f);
        Check("gating: at a halt she stands on both feet while the card is read", found == "" && c.Phase == DayPhase.Event, found);
        Shut();
        s.March.Underway = true; s.March.Delay = 1;
        found = Still(6f);
        s.March.Delay = 0;
        Check("gating: work on the hull keeps her standing through the watch", found == "" && c.Phase == DayPhase.Resolving, found);
        Open(s.EncounterCard(RouteData.Encounters.First(e => e.Kind == "enemy")));
        found = Moves(8f);
        Check("gating: in an ambush on the road she keeps moving, at half the weight", found.Contains("steps") && _t.Motion == HullState.Fighting && Mathf.IsEqualApprox(_t.Walk.Force, 0.55f), found);
        s.SetSilentRunning(true); // what GO SILENT on a card does
        found = Still(6f);
        Shut();
        found += Moves(6f);
        Check("silent running: ordered in the middle of a fight it stops her, and the sign says why", found == "" && _t.Motion == HullState.Silent && _hud.Silent.Visible, found);
        s.SetSilentRunning(false);
        s.March.Underway = false;
        s.Threat.Active = true; s.Threat.Kind = "ENEMY WALKER"; s.Threat.Distance = 60f; s.Sights.Moved();
        c.WatchDelay = 0f;
        for (int i = 0; i < 200 && c.Phase != DayPhase.Action; i++) { c.Tick(1.0); if (c.Phase == DayPhase.Event) Shut(); }
        found = c.Phase == DayPhase.Action ? Still(4f) : "clock never stopped ";
        Check("gating: a fight while the hull stands still does not make it walk", found == "" && _t.Motion == HullState.Halted, found);
    }
}
