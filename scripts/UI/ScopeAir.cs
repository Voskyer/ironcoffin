using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>The air of the descent (v0.29): what drifts between the lens and each of the countries under the hull. Steam off the cistern,
/// sparks off the pouring floors, dust standing in the lamps of the nave, water coming off the roof, black flakes going UP at the bottom.
/// Which country has which is data (`air` in data/scope/dread.json). For show: no dice, no stats, nothing saved (lock 39).</summary>
public static class ScopeAir
{
    public static readonly string[] Kinds = { "steam", "sparks", "motes", "drip", "soot" };
    static Dictionary<string, string> _air;
    public static Dictionary<string, string> Air => _air ??= DataFile.Files(Periscope.Dir, new List<string>()).Select(f => f.root).Where(r => r.ContainsKey("air"))
        .SelectMany(r => Sv.D(r, "air")).ToDictionary(p => p.Key.AsString(), p => p.Value.AsString());

    public static string Of(string vista) => Air.GetValueOrDefault(vista ?? "", "");

    /// <summary>Paint the air of this country. False = it has none of its own, and the ash of the surface falls instead.</summary>
    public static bool Draw(CanvasItem c, string vista, float t, float bearing)
    {
        string kind = Of(vista);
        if (kind == "") return false;
        const float res = PeriscopeView.Res;
        float turn = bearing * PeriscopeView.PerDegree;
        var glass = new Rect2(0, 0, res, res);
        void Layer(string file, float dx, float dy, float a, float turnBy = 0.7f)
        {
            var tex = Art.Tex("scope/fx_" + file);
            c.DrawTextureRectRegion(tex, glass, new Rect2(Mathf.PosMod(turn * turnBy + t * dx, tex.GetWidth()), Mathf.PosMod(t * dy, tex.GetHeight()), res, res), new Color(1f, 1f, 1f, a));
        }
        switch (kind)
        {
            case "steam": // it climbs, slowly, in two sheets that do not keep step
                Layer("steam", 3f, 9f, 0.42f);
                Layer("steam", -5f, 15f, 0.24f, 1.1f);
                break;
            case "sparks": // quick and going up, with the heat making them come in gusts
                Layer("sparks", 6f, 34f, 0.55f + 0.25f * Mathf.Sin(t * 0.7f));
                Layer("sparks", -9f, 52f, 0.30f, 1.2f);
                break;
            case "motes": // dust that hangs, and turns very slowly in what light there is
                Layer("motes", 2f, -1.5f, 0.50f);
                Layer("motes", -1.2f, 1f, 0.28f, 1.15f);
                break;
            case "drip": // water off a roof nobody can see: thin lines, and a ring where each one lands
                for (int i = 0; i < 26; i++)
                {
                    float x = Mathf.PosMod(i * 47.3f - turn * (0.5f + i % 3 * 0.25f), res), fall = Mathf.PosMod(t * (0.55f + i % 5 * 0.09f) + i * 0.37f, 1f), floor = PeriscopeView.Horizon + 18 + i * 13 % 70;
                    float y = fall * 1.25f * floor;
                    if (y < floor) c.DrawRect(new Rect2(Mathf.Floor(x), Mathf.Floor(y), 1, 5 + i % 4), new Color(0.72f, 0.78f, 0.74f, 0.30f));
                    else c.DrawArc(new Vector2(x, floor), (y - floor) * 0.16f + 1f, 0f, Mathf.Tau, 10, new Color(0.72f, 0.78f, 0.74f, 0.26f * (1f - (fall - 0.8f) * 5f)), 1f);
                }
                Layer("steam", 2f, 3f, 0.16f);
                break;
            case "soot": // at the bottom of everything the flakes go up
                for (int i = 0; i < 80; i++)
                {
                    float near = 1f + i % 3;
                    float x = Mathf.PosMod(i * 53.7f - turn * (0.4f + near * 0.3f) + Mathf.Sin(t * 0.4f + i) * 6f, res), y = res - Mathf.PosMod(i * 31.3f + t * (4 + i % 6) * near, res);
                    c.DrawRect(new Rect2(Mathf.Floor(x), Mathf.Floor(y), i % 7 == 0 ? 2 : 1, 1 + i % 2), new Color(0.03f, 0.03f, 0.03f, 0.35f + near * 0.12f));
                }
                Layer("motes", 1f, -4f, 0.22f);
                break;
        }
        return true;
    }
}
