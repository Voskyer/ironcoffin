using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Audio;
using IronCoffin.Core;
using IronCoffin.Phase2;
using IronCoffin.UI;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>Radar, scope and radio (v0.19): both instruments show one and the same outside, three steps of aim with the odds worked out by hand,
/// and a receiver that is quiet between stations and sounds different on every kind of them.</summary>
public static class SightTests
{
    public static void Run()
    {
        Bearings();
        Tiers();
        Receiver();
    }

    /// <summary>Read the bearing and the range back off both pictures, the way a player does, and compare them.</summary>
    static void Bearings()
    {
        var r = new StoryRig(4242);
        r.Morning(_ => OrderReply.Defy);
        var s = r.Sim;
        var bad = new List<string>();
        for (int deg = 0; deg < 360; deg += 23)
        {
            float range = 20f + deg % 70;
            s.Threat.Active = true; s.Threat.Kind = "ENEMY WALKER"; s.Threat.Bearing = deg; s.Threat.Distance = range; s.Threat.Scene = "";
            s.Sights.Moved(false);
            var target = s.Sights.Now;
            var spot = RadarDisplay.Spot(target.Bearing, target.Range, 100f);
            float onRadar = Mathf.PosMod(Mathf.RadToDeg(spot.Angle()) + 90f, 360f);
            var seen = r.Scope.Visible().Where(f => f.Target).ToList();
            if (seen.Count != 1 || seen[0].Bearing != target.Bearing || seen[0].Range != target.Range) { bad.Add($"{deg}: the scope shows {seen.Count} targets"); continue; }
            // turn the glass to what the radar says: the target must stand in the middle of it, and a degree to starboard must move it to port
            float middle = PeriscopeView.XOf(0f, 0f);
            if (Mathf.Abs(PeriscopeView.XOf(seen[0].Bearing, onRadar) - middle) > 0.5f || PeriscopeView.XOf(seen[0].Bearing, onRadar + 10f) >= middle) bad.Add($"{deg}: radar says {onRadar:0.0}, the glass disagrees");
            if (Mathf.Abs(spot.Length() - RadarDisplay.Spot(0f, range, 100f).Length()) > 0.01f) bad.Add($"{deg}: range drifts with the bearing");
        }
        Check("sync: a contact stands on the same bearing and range on the radar and in the scope, all the way round", bad.Count == 0, string.Join("; ", bad.Take(4)));

        s.Threat.Active = false;
        var field = r.Scope.Visible().ToList();
        bool same = field.Count > 0 && field.All(f => f.Range == Periscope.RangeAt(f.Bearing) && Mathf.Abs(Mathf.PosMod(Mathf.RadToDeg(RadarDisplay.Spot(f.Bearing, f.Range, 100f).Angle()) + 90f, 360f) - f.Bearing) is < 0.01f or > 359.9f);
        Check("sync: wrecks and shapes that nobody is shooting at agree as well", same);

        bool lay = false, off = false;
        s.Threat.Active = true; s.Threat.Bearing = 211f; s.Sights.Moved(false);
        if (r.Scope.Raise())
        {
            r.Scope.Point(31f); for (int i = 0; i < 90; i++) r.Scope.Tick(1f / 30f);
            off = !r.Scope.MarkReady && !r.Scope.Mark();
            r.Scope.Lower();
            lay = Gunner.Lay(s, r.Scope);
        }
        Check("sync: turning the scope to the radar's bearing finds the target; looking the other way finds nothing to mark", off && lay && s.Sights.Aim == Aim.Marked);
        s.Sights.Moved(false);
        Check("sync: when it moves, both fixes are gone", s.Sights.Aim == Aim.Blind);
    }

    static void Tiers()
    {
        var r = new StoryRig(4343);
        r.Morning(_ => OrderReply.Defy);
        var s = r.Sim;
        var manned = new HashSet<string> { "radar", "cannon", "scope" };
        s.StaffCount = id => manned.Contains(id) ? 1 : 0;
        s.Threat.Active = true; s.Threat.Kind = "ENEMY WALKER"; s.Threat.Distance = 60f; s.Threat.Bearing = 90f; s.Shells = 9f;
        s.Sights.Moved(false);
        float N(string gun, string key) => GunTable.N(gun, key);
        float crew = N("cannon", "bonus_scope_and_breech") + GunTable.ClassHit("ENEMY WALKER"), cap = N("cannon", "chance_cap");
        float blind = s.HitChance;
        s.Sights.Ping(); float plotted = s.HitChance;
        s.Sights.Mark(); float marked = s.HitChance;
        s.Sights.Moved(false); s.Sights.Mark(); float eye = s.HitChance;
        bool sums = Mathf.IsEqualApprox(blind, N("cannon", "aim_blind")) && Mathf.IsEqualApprox(plotted, Mathf.Min(cap, N("cannon", "aim_radar") + crew))
            && Mathf.IsEqualApprox(marked, Mathf.Min(cap, N("cannon", "aim_marked") + crew)) && Mathf.IsEqualApprox(eye, plotted);
        Check("aim: lowest into the dark, better on one instrument, best on radar and scope together, crew bonuses on top of the last two only", sums && blind < plotted && plotted < marked, $"{blind:0.00} {plotted:0.00} {marked:0.00} {eye:0.00}");
        bool stairs = true;
        foreach (string gun in new[] { "cannon", "mortar" }) stairs &= N(gun, "aim_blind") + 0.15f < N(gun, "aim_radar") && N(gun, "aim_radar") + 0.15f < N(gun, "aim_marked");
        manned.UnionWith(new[] { "wartable", "magazine", "cannon2" });
        bool dark = s.HitChanceAt(Aim.Blind) == N("cannon", "aim_blind");
        s.Sights.Moved(false);
        float salvo = s.SalvoChance, p = N("cannon", "aim_blind");
        Check("aim: every step is worth at least 15 points, a full crew is no help in the dark, and two guns are 1-(1-p)^2", stairs && dark && Mathf.IsEqualApprox(salvo, 1f - (1f - p) * (1f - p)), $"{salvo:0.000}");

        // the dice keep to the odds that are shown
        int Hits(System.Action lay)
        {
            int hits = 0;
            for (int i = 0; i < 600; i++)
            {
                s.Threat.Active = true; s.Threat.Kind = "ENEMY WALKER"; s.Threat.Distance = 60f; s.Threat.Bearing = 90f; s.Shells = 9f;
                s.Sights.Moved(false);
                lay();
                s.Trigger("cannon");
                if (s.Gunlog.Shots[^1].Hit) hits++;
            }
            return hits;
        }
        manned.Remove("wartable"); manned.Remove("magazine"); manned.Remove("scope"); manned.Remove("cannon2");
        float klass = GunTable.ClassHit("ENEMY WALKER");
        int a = Hits(() => { }), b = Hits(() => s.Sights.Ping()), c = Hits(() => { s.Sights.Ping(); s.Sights.Mark(); });
        bool Near(int hits, float odds) => Mathf.Abs(hits / 600f - odds) < 0.07f;
        Check("aim: 600 shots at each step land as often as the station says they will", Near(a, N("cannon", "aim_blind")) && Near(b, N("cannon", "aim_radar") + klass) && Near(c, N("cannon", "aim_marked") + klass), $"{a / 6}% {b / 6}% {c / 6}%");
    }

    /// <summary>Loudness and brightness (zero crossings) every 50 ms, and both over all: enough to tell two of them apart.</summary>
    static (float[] shape, float[] tune, float bright, float loud) Listen(AudioStreamWav wav)
    {
        var data = wav.Data;
        int n = data.Length / 2, step = wav.MixRate / 20, slots = Mathf.Min(60, n / step), cross = 0;
        float[] shape = new float[60], tune = new float[60];
        double all = 0; float was = 0f;
        for (int i = 0; i < n; i++)
        {
            float v = (short)(data[i * 2] | data[i * 2 + 1] << 8) / 30000f;
            all += v * v;
            if (i / step < slots) shape[i / step] += v * v / step;
            if (v * was < 0f) { cross++; if (i / step < slots) tune[i / step]++; }
            was = v;
        }
        return (shape.Select(Mathf.Sqrt).ToArray(), tune, cross / (n / (float)wav.MixRate), Mathf.Sqrt((float)(all / n)));
    }

    static void Receiver()
    {
        var sounds = Synth.Build();
        // v0.18: level 0.45 with nothing tuned in, and a hiss of 0.27 loudness under it
        var hiss = Listen(sounds["static"].Stream);
        Check("radio: the static is far quieter than it was, tuned in or not", RadioVoices.Static(0f) <= 0.17f && RadioVoices.Static(1f) <= 0.04f && RadioVoices.Static(0f) * hiss.loud < 0.35f * 0.45f * 0.2f, $"level {RadioVoices.Static(0f):0.00}, hiss {hiss.loud:0.00}");
        Check("radio: a station that is locked stands well clear of the static", RadioVoices.Voice(1f, true) >= 5f * RadioVoices.Static(1f) && RadioVoices.Voice(0f, false) == 0f);

        var bad = new List<string>();
        var heard = RadioVoices.Loops.Where(sounds.ContainsKey).ToDictionary(l => l, l => Listen(sounds[l].Stream));
        foreach (string l in RadioVoices.Loops) if (!heard.TryGetValue(l, out var h) || h.loud < 0.01f && l != "rx_open") bad.Add($"{l} is silent");
        foreach (var (x, a) in heard)
        foreach (var (y, b) in heard.Where(o => string.CompareOrdinal(x, o.Key) < 0))
        {
            float Size(float[] v) => Mathf.Sqrt(v.Sum(k => k * k)) + 1e-6f;
            float alike = a.shape.Zip(b.shape, (p, q) => p * q).Sum() / (Size(a.shape) * Size(b.shape));
            float pitch = Mathf.Max(a.bright, b.bright) / Mathf.Max(1f, Mathf.Min(a.bright, b.bright));
            float drift = a.tune.Zip(b.tune, (p, q) => Mathf.Abs(p - q)).Sum() / Mathf.Max(1f, a.tune.Sum() + b.tune.Sum());
            if (alike > 0.93f && pitch < 1.2f && drift < 0.1f) bad.Add($"{x} and {y} cannot be told apart ({alike:0.00}, {pitch:0.00}, {drift:0.00})");
        }
        Check("radio: twelve different kinds of transmission, each its own sound", bad.Count == 0 && heard.Count >= 12, string.Join("; ", bad));
        var plain = RadioVoices.Kinds.Select(k => "rx_" + k).ToList();
        var used = RadioData.All.Select(t => t.Sound).ToHashSet();
        Check("radio: every kind in the log has a sound, and every sound is on the air somewhere", plain.All(heard.ContainsKey) && RadioVoices.Names.All(used.Contains), string.Join(", ", RadioVoices.Names.Where(n => !used.Contains(n))));
    }
}
