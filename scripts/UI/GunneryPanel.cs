using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>The gunnery log (planning, [G]): for every weapon whether it would fire now, what it has done all run (shots, hits, luck against the
/// odds, what a kill has cost) and the numbers it runs on; then the last shots one by one. The numbers are data/balance/gunnery.json.</summary>
public partial class GunneryPanel : CanvasLayer
{
    const int Inner = 1146, Shown = 9;
    public TankScene Tank;
    UiRoot _root;
    Label _stores, _shots, _note;
    readonly Dictionary<string, (Label row, Label numbers)> _rows = new();

    /// <summary>The text of one weapon's row, and of the shot list (for the tests).</summary>
    public string Row(string weapon) => _rows[weapon].row.Text;
    public string ShotList => _shots.Text;

    public override void _Ready()
    {
        Layer = 13;
        _root = new UiRoot { Visible = false };
        AddChild(_root);
        var panel = UiKit.Panel(UiKit.Phosphor, 10);
        panel.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        panel.OffsetLeft = -590; panel.OffsetRight = 590; panel.OffsetTop = 100;
        _root.AddSheet(panel);
        var v = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        v.AddThemeConstantOverride("separation", 4);
        panel.AddChild(v);
        var head = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        head.AddThemeConstantOverride("separation", 16);
        head.AddChild(UiKit.Title("GUNNERY LOG", 17));
        _stores = UiKit.Label("", 14, UiKit.Amber);
        _stores.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        head.AddChild(_stores);
        v.AddChild(head);
        v.AddChild(UiKit.Chevrons(6f));
        v.AddChild(UiKit.Label(Columns("WEAPON", "RIGHT NOW", "SHOTS", "HITS", "ACTUAL", "ODDS SAID", "SPENT", "PER KILL"), 12, UiKit.AmberDim));
        foreach (var (id, _) in GunTable.Weapons)
        {
            var row = UiKit.Label("", 13);
            var numbers = UiKit.Label("", 11, UiKit.PhosphorDim);
            numbers.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            numbers.CustomMinimumSize = new Vector2(Inner, 0);
            v.AddChild(row); v.AddChild(numbers);
            _rows[id] = (row, numbers);
        }
        v.AddChild(new HSeparator());
        v.AddChild(UiKit.Label("LAST SHOTS (newest first)", 12, UiKit.AmberDim));
        _shots = UiKit.Label("", 12);
        _shots.CustomMinimumSize = new Vector2(Inner, 15 * Shown);
        v.AddChild(_shots);
        _note = UiKit.Label("", 11, UiKit.PhosphorDim);
        _note.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _note.CustomMinimumSize = new Vector2(Inner, 0);
        v.AddChild(_note);
        var keys = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        keys.AddThemeConstantOverride("separation", 6);
        var reload = UiKit.Button("RELOAD NUMBERS FROM FILE", 13);
        reload.TooltipText = "Read data/balance/gunnery.json again, after you have changed it.";
        reload.Pressed += () => Tank.Hint = GunTable.Reload() is { Length: > 0 } bad ? "GUN NUMBERS REFUSED, OLD ONES KEPT: " + bad : "GUN NUMBERS READ AGAIN FROM data/balance/gunnery.json.";
        var close = UiKit.Button("[ENTER] DONE, BACK TO THE DECK", 15, heavy: true);
        close.CustomMinimumSize = new Vector2(0, 34);
        close.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        close.Pressed += () => Tank.GunsOpen = false;
        keys.AddChild(reload); keys.AddChild(close);
        v.AddChild(keys);
    }

    static string Columns(params string[] c) => $"{c[0],-16}{c[1],-26}{c[2],6}{c[3],6}{c[4],9}{c[5],11}   {c[6],-22}{c[7]}";

    /// <summary>The numbers a weapon runs on, in words: chances as percentages, everything else as written.</summary>
    static string Numbers(string id)
    {
        var need = GunTable.Weapons.First(w => w.id == id).need;
        if (need.Contains("same_as")) return "   the same numbers as MAIN CANNON I";
        return "   " + string.Join("   ", need.Select(k =>
        {
            float n = GunTable.N(id, k);
            return $"{k.Replace('_', ' ')} {(k.StartsWith("chance") || k.StartsWith("bonus") || k.StartsWith("aim_") ? $"{n * 100f:0}%" : $"{n:0.##}")}";
        }));
    }

    public override void _Process(double delta)
    {
        bool show = Tank.GunsOpen && Tank.Cycle.Phase is DayPhase.Planning or DayPhase.Resolving;
        _root.Visible = show;
        if (!show) return;
        var s = Tank.Sim;
        var log = s.Gunlog;
        _stores.Text = $"SHELLS {s.Shells:0}   AMMO {s.Ammo:0}   " + (s.Threat.Active ? s.RadarOnline ? $"CONTACT: {s.Threat.Kind}, RANGE {s.Threat.Distance:0}, BEARING {s.Threat.Bearing:000}" : "SOMETHING IS OUT THERE. RADAR DARK." : "NO CONTACT");
        foreach (var (id, (row, numbers)) in _rows)
        {
            var t = log.Of(id);
            var (ready, say) = s.Ready(id);
            string spent = t.Shots == 0 ? "-" : string.Join(" ", new[] { t.Shells > 0f ? $"{t.Shells:0} SHELLS" : "", t.Ammo > 0f ? $"{t.Ammo:0} AMMO" : "" }.Where(x => x != ""));
            row.Text = Columns(GunTable.Name(id), say.ToUpper(), t.Shots.ToString(), t.Hits.ToString(), t.Actual, t.Expected, spent, t.PerKill);
            row.AddThemeColorOverride("font_color", ready ? UiKit.Phosphor : UiKit.PhosphorDim);
            numbers.Text = Numbers(id);
        }
        var last = log.Shots.AsEnumerable().Reverse().Take(Shown).ToList();
        _shots.Text = last.Count == 0 ? "Nothing has been fired yet." : string.Join("\n", last.Select(x =>
            $"DAY {x.Day,-3}{TankSim.WatchNames[Mathf.Clamp(x.Watch, 0, 3)][..4]}  {GunTable.Name(x.Weapon),-16}{x.Result,-16}{x.Odds,-9}{x.Cost,-26}{x.Range}"));
        _note.Text = "ACTUAL against ODDS SAID shows luck: over many shots the two should meet. To tune a weapon, change its line in data/balance/gunnery.json, then press RELOAD NUMBERS.";
    }
}
