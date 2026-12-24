using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;
using IronCoffin.UI;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>v0.26 (smoke part `dread`): what bad air and a hurt hull do to the scope. Nothing of it on Mission 1, nothing of it changes a number
/// or a die, the shapes stand on the ground of countries they belong in, and on the march to the Small Mercy there is only a stretch of
/// horizon that is not there.</summary>
public static class DreadTests
{
    public static void Run()
    {
        var r = new StoryRig(6161);
        var s = r.Sim;
        r.Morning(_ => OrderReply.Defy);
        s.March.Vista = ScopeMood.Fog[0];
        bool was = s.March.Stations;
        s.March.Stations = true;
        bool alone = s.Alone && ScopeMood.Interference(s) == 0f;
        s.March.Stations = was;
        var levels = new List<float>();
        foreach (string v in Outside.All.Where(v => v != "graveyard")) { s.March.Vista = v; levels.Add(ScopeMood.Interference(s)); }
        s.March.Vista = "";
        bool fog = !s.Alone && levels.Count(l => l > 0f) == ScopeMood.Fog.Length && ScopeMood.Fog.Length is >= 2 and <= 9 && levels.All(l => l < 0.5f);
        Check("dread: no interference on Mission 1 or in open country; fog country has a little by nature", alone && fog, $"{alone} {string.Join(" ", levels)}");

        var blind = RouteData.Missions.FirstOrDefault(m => m.Blind > 0);
        bool zone = false, jam = false, clear = false;
        if (blind != null)
        {
            var z = new StoryRig(6262);
            z.Morning(_ => OrderReply.Defy);
            z.Sim.March.Vista = "salt_flats";
            z.Sim.GiveMission(blind.Id);
            z.Sim.March.Used.Add(blind.Lure); // under the tar (v0.30): until then she is still on the shelf
            for (int day = 2; day < 40 && !(jam && clear); day++)
                for (int w = 0; w < 4; w++)
                {
                    (z.Sim.Day, z.Sim.Watch) = (day, w);
                    float air = ScopeMood.Interference(z.Sim);
                    if (z.Sim.RadarJammed) jam |= air == 1f; else clear |= air is > 0.4f and < 1f;
                }
            zone = true;
        }
        Check("dread: the Blind Zone is bad air all the time and the worst while the radar is jammed", zone && jam && clear, $"{zone} {jam} {clear}");

        var bad = new List<string>();
        foreach (string v in Outside.All.Where(v => v != "graveyard"))
        {
            var seen = Enumerable.Range(0, 60).Select(n => ScopeMood.Pick(v, n)).ToList();
            if (seen.Any(d => d == null || !d.Belongs(v))) bad.Add($"{v}: something stands here that does not belong");
            if (seen.Select(d => d?.Id).Distinct().Count() < 3) bad.Add($"{v}: only {seen.Select(d => d?.Id).Distinct().Count()} shapes");
            for (int i = 1; i < seen.Count; i++) if (seen[i] == seen[i - 1]) { bad.Add($"{v}: {seen[i]?.Id} twice running"); break; }
        }
        foreach (var d in ScopeMood.Shapes)
        {
            foreach (int n in new[] { 0, 1, 2 })
            {
                float foot = ScopeArt.FootFar + n * 3;
                var box = ScopeArt.Box(d.File, new Vector2(115, foot), d.Scale, d.Sunk);
                if (box.End.Y < foot + 1f || box.Position.Y >= foot) bad.Add($"{d.Id}: {box}, feet at {foot}");
                if (box.Size.Y > 150f || box.Size.Y < 30f || box.Size.X > 190f) bad.Add($"{d.Id}: {box.Size} at the far edge");
            }
            if (ScopeArt.Shapes.Values.Any(k => k.File == d.File) || Periscope.All.Concat(Periscope.Targets).Any(k => k.Shape == d.Id)) bad.Add($"{d.Id} is something the radar or the dossier knows");
        }
        Check("dread: eleven shapes, three or more for every country, each only where it belongs, feet in the ground, never one the radar or the dossier knows", ScopeMood.Shapes.Count == 11 && bad.Count == 0, string.Join("; ", bad.Take(5)));
        Check("dread: seldom in fog, often in a jam, and never a blink (each one is there for seconds)", ScopeDread.Every(0.35f) > 30f && ScopeDread.Every(1f) is >= 15f and < 20f && ScopeDread.Every(0.35f) > ScopeDread.Every(0.55f));

        // the glass
        var g = new StoryRig(6363).Sim;
        var marks = new List<string>();
        foreach (float hull in new[] { 100f, 61f, 59f, 36f, 34f, 5f }) { g.Hull = hull; marks.Add($"{ScopeMood.Cracks(g)}"); }
        g.Hull = 100f;
        var ice = new List<float>();
        foreach (float cold in new[] { 0f, 35f, 60f, 100f }) { g.Cold = cold; ice.Add(ScopeMood.Frost(g)); }
        g.Cold = 0f;
        Check("glass: whole above 60 hull, one crack under it, starred under 35; frost only once the hull is cold", string.Join("", marks) == "001122" && ice[0] == 0f && ice[1] == 0f && ice[2] is > 0.3f and < 0.8f && ice[3] == 1f, string.Join("", marks));
        var files = new[] { "crack1", "crack2", "arc", "embers", "frost", "ash" };
        var holes = new List<string>();
        foreach (string f in files)
        {
            if (!Art.Exists("scope/fx_" + f)) { holes.Add(f + " is missing"); continue; }
            var im = Art.Tex("scope/fx_" + f).GetImage();
            if (im.IsCompressed()) im.Decompress();
            int w = im.GetWidth(), h = im.GetHeight(), solid = 0, outside = 0;
            for (int y = 0; y < h; y += 2) for (int x = 0; x < w; x += 2)
            {
                if (im.GetPixel(x, y).A < 0.3f) continue;
                solid++;
                if (f is "crack1" or "crack2" or "frost" && new Vector2(x - w / 2f, y - h / 2f).Length() > 106f) outside++;
            }
            float cover = solid / (w * h / 4f);
            if (cover is < 0.01f or > 0.55f) holes.Add($"{f} covers {cover:0.00} of the glass");
            if (outside > 0) holes.Add($"{f}: {outside} pixels outside the lens");
            if (f != "ash" && (w != PeriscopeView.Res || h != PeriscopeView.Res)) holes.Add($"{f} is {w}x{h}");
        }
        Check("glass: six overlays, each mostly clear glass, and cracks and frost stay inside the round of the lens (they lie on the radar glass too)", holes.Count == 0, string.Join("; ", holes));

        // nothing here touches the game
        var a = new StoryRig(6464); var b = new StoryRig(6464);
        a.Morning(_ => OrderReply.Defy); b.Morning(_ => OrderReply.Defy);
        for (int i = 0; i < 50; i++) { ScopeMood.Interference(a.Sim); ScopeMood.Cracks(a.Sim); ScopeMood.Frost(a.Sim); ScopeMood.Blocked(a.Sim); ScopeMood.Pick("canyon", i); Sonar.Echoes(a.Sim); }
        Check("dread: reading the air, the glass and the echoes rolls no dice and changes nothing", a.Sim.Roll() == b.Sim.Roll() && a.Sim.Hull == b.Sim.Hull && a.Sim.Noise == b.Sim.Noise);

        // the march to the Small Mercy (lock 31)
        var m = new StoryRig(6565);
        m.Morning(_ => OrderReply.Defy);
        bool none = ScopeMood.Blocked(m.Sim) == null;
        m.Sim.March.Vista = "dead_ground";
        m.Sim.March.Detour = 2; m.Sim.March.DetourThen = "mercy_arrival";
        var far = ScopeMood.Blocked(m.Sim);
        bool quiet = ScopeMood.Interference(m.Sim) == 0f;
        m.Sim.March.Detour = 1;
        var near = ScopeMood.Blocked(m.Sim);
        m.Sim.March.DetourThen = "somewhere_else";
        bool other = ScopeMood.Blocked(m.Sim) == null;
        bool grows = far is { } f1 && near is { } n1 && f1.Bearing == n1.Bearing && n1.Width > f1.Width && n1.Width > Periscope.FieldOfView * 2f && f1.Width >= 50f;
        bool unseen = ScopeMood.Shapes.All(d => !d.Id.Contains("mercy")) && !ScopeArt.Shapes.Keys.Any(k => k.Contains("mercy") || k.Contains("thing")) && Sonar.Echoes(m.Sim).Count == 0;
        Check("dread: on the march to the Small Mercy a stretch of horizon is not there, wider each watch, on one bearing for the run; no shape, no echo, and nothing else comes near", none && grows && quiet && other && unseen, $"{none} {grows} {quiet} {other} {unseen} {far} {near}");
    }
}
