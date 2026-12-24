using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Audio;
using IronCoffin.Core;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

public enum LabPage { Science, Vetting, Galley }

/// <summary>The science section's sheet ([J], or SCIENCE on the left panel): the bench and its scales, the newcomer behind the bars with the three
/// ways of finding out about them, and what the replicator is asked for. Rules: scripts/Phase2/Lab/. Words: data/lab/.
/// The page is rebuilt only when what it shows has changed.</summary>
public partial class LabPanel : CanvasLayer
{
    const int Wide = 1000, Side = 240;
    public TankScene Tank;
    UiRoot _root;
    VBoxContainer _page;
    TextureRect _plate;
    Label _caption;
    readonly List<(LabPage page, Button key)> _tabs = new();
    string _drawn = "";
    public LabPage Page { get; private set; }

    /// <summary>Everything the open page says, and its keys by their words (for the tests).</summary>
    public string Shown => string.Join("\n", All<Label>(_page).Select(l => l.Text));
    public IEnumerable<Button> Keys => All<Button>(_page);
    static IEnumerable<T> All<T>(Node n) where T : Node => n.GetChildren().Where(c => !c.IsQueuedForDeletion()).SelectMany(c => (c is T t ? new[] { t } : Array.Empty<T>()).Concat(All<T>(c)));

    public override void _Ready()
    {
        Layer = 13;
        _root = new UiRoot { Visible = false };
        AddChild(_root);
        var panel = UiKit.Panel(UiKit.Phosphor, 10);
        panel.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        panel.OffsetLeft = -Wide / 2f; panel.OffsetRight = Wide / 2f; panel.OffsetTop = 90;
        _root.AddSheet(panel);
        var v = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        v.AddThemeConstantOverride("separation", 6);
        panel.AddChild(v);

        var head = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        head.AddThemeConstantOverride("separation", 6);
        head.AddChild(UiKit.Title(LabData.Line("title"), 15));
        head.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore });
        foreach (var p in Enum.GetValues<LabPage>())
        {
            var key = UiKit.Button($"{(int)p + 1}  {p.ToString().ToUpperInvariant()}", 13);
            key.CustomMinimumSize = new Vector2(130, 26);
            key.Pressed += () => Turn(p);
            head.AddChild(key);
            _tabs.Add((p, key));
        }
        v.AddChild(head);
        v.AddChild(UiKit.Chevrons(6f));

        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 12);
        v.AddChild(row);
        var left = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _plate = new TextureRect { CustomMinimumSize = new Vector2(Side, 112), TextureFilter = CanvasItem.TextureFilterEnum.Nearest, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, MouseFilter = Control.MouseFilterEnum.Ignore };
        left.AddChild(_plate);
        _caption = Text("", 12, UiKit.PhosphorDim, Side);
        left.AddChild(_caption);
        row.AddChild(left);
        _page = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(Wide - Side - 50, 340) };
        _page.AddThemeConstantOverride("separation", 5);
        row.AddChild(_page);

        var close = UiKit.Button(LabData.Line("close"), 14, heavy: true);
        close.CustomMinimumSize = new Vector2(0, 32);
        close.Pressed += () => Tank.LabOpen = false;
        v.AddChild(close);
    }

    public void Turn(LabPage p)
    {
        if (Page != p) Sfx.I?.Play("toggle", -10f);
        Page = p;
        _drawn = "";
    }

    public override void _Process(double delta)
    {
        bool show = Tank.LabOpen && Tank.AtInstruments;
        _root.Visible = show;
        if (!show) return;
        foreach (var (p, key) in _tabs) UiKit.Lit(key, p == Page);
        string now = State();
        if (now == _drawn) return;
        _drawn = now;
        foreach (var c in _page.GetChildren()) c.QueueFree();
        _plate.Texture = Page == LabPage.Vetting && Tank.Sim.Vetting.Waiting is { } who ? Art.Tex("recruits/portrait_" + who.Id) : Art.Tex(Page == LabPage.Vetting ? "lab/plate_scan" : "lab/plate_jars");
        _caption.Text = LabData.Line("caption_" + Page);
        switch (Page) { case LabPage.Science: Science(); break; case LabPage.Vetting: Vet(); break; default: Menu(); break; }
    }

    /// <summary>A line that changes when anything on the page does.</summary>
    string State()
    {
        var s = Tank.Sim;
        return $"{Page}/{Tank.Planning}/{s.Day}/{s.Pucks}/{s.Coolant}/{s.Lab.ScrapedDay}/{Json.Stringify(s.Lab.Capture())}/{string.Join(",", s.Living.Select(c => c.Id))}/{s.Story.Flags.Count}";
    }

    static Label Text(string text, int size = 13, Color? colour = null, float width = Wide - Side - 50)
    {
        var l = UiKit.Label(text, size, colour);
        l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        l.CustomMinimumSize = new Vector2(width, 0);
        return l;
    }

    /// <summary>A row of keys. One that cannot be used is dead and says why when pointed at.</summary>
    void Row(params (string label, string why, Action act)[] keys)
    {
        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 6);
        foreach (var (label, why, act) in keys)
        {
            string not = Tank.Planning ? why : LabData.Line("planning_only");
            var b = UiKit.Button(label, 13);
            b.CustomMinimumSize = new Vector2(0, 28);
            b.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            b.Disabled = not != "";
            b.TooltipText = not;
            b.Pressed += () => { act(); _drawn = ""; };
            row.AddChild(b);
        }
        _page.AddChild(row);
    }

    // ---------- the bench ----------
    void Science()
    {
        var lab = Tank.Sim.Lab;
        _page.AddChild(UiKit.Label($"{LabData.Line("freezer")} {lab.Freezer.Count} / {Lab.Shelf}", 13, UiKit.Amber));
        if (lab.Freezer.Count == 0) _page.AddChild(Text(LabData.Line("empty")));
        for (int i = 0; i < lab.Freezer.Count; i++)
        {
            int n = i;
            var (id, kg) = lab.Freezer[i];
            var kind = LabData.Of(id);
            _page.AddChild(Text($"{kind.Name}, {kind.Kind}, {kg:0.0} kg. {kind.Look}"));
            Row(($"{LabData.Line("slow")} ({Lab.SlowWatches} WATCHES)", lab.NoStart, () => lab.Start(n, false)), ($"{LabData.Line("fast")} ({Lab.FastWatches} WATCH)", lab.NoStart, () => lab.Start(n, true)));
        }
        Row((LabData.Line("scrape"), lab.NoScrape, () => lab.Scrape()));
        _page.AddChild(new HSeparator());
        if (lab.OnBench is { } b) _page.AddChild(Text($"{LabData.Line("on_bench")} {b.Kind.Name}, {b.In:0.0} kg. {LabData.Line(b.Fast ? "fast" : "slow")}: WATCH {b.Worked} / {b.Watches}. {LabData.Line("who_works")}", 13, UiKit.Amber));
        if (lab.OnHold is not { } h) { if (lab.OnBench == null) _page.AddChild(Text(LabData.Line("bench_free"), 13, UiKit.PhosphorDim)); return; }
        var (input, output, waste, missing) = lab.Balance(h);
        _page.AddChild(UiKit.Label($"{LabData.Line("on_hold")} {h.Kind.Name}: {h.Pucks:0} PUCKS", 14, UiKit.Amber));
        _page.AddChild(Text($"ON THE SCALE {input:0.0} kg  =  PUCKS {output:0.0} kg  +  WASTE {waste:0.0} kg" + (missing > 0f ? $"  +  NOT ACCOUNTED FOR {missing:0.0} kg" : ""), 13, missing > 0f ? UiKit.Alarm : UiKit.Phosphor));
        _page.AddChild(Text(Tank.Sim.Fill(lab.Finding(h))));
        Row((LabData.Line("release"), "", () => lab.Release()), (LabData.Line("test"), lab.NoTest, () => lab.Test()), (LabData.Line("burn"), "", lab.Burn));
    }

    // ---------- newcomers ----------
    void Vet()
    {
        var s = Tank.Sim;
        var vet = s.Vetting;
        if (vet.Waiting is { } who)
        {
            _page.AddChild(UiKit.Label($"{who.Name.ToUpperInvariant()}, {who.Role.ToUpperInvariant()}", 14, UiKit.Amber));
            _page.AddChild(Text(s.Fill(Sv.S(who.Words, "claims"))));
            Row(Enum.GetValues<Probe>().Select(p => (LabData.Line("run_" + p), vet.NoProbe(p), (Action)(() => vet.Begin(p)))).ToArray());
            foreach (var p in Enum.GetValues<Probe>())
            {
                if (vet.Read(who.Id, p) is { } g) _page.AddChild(Text($"{LabData.Line("probe_" + p)}: {LabData.Line("sign_" + g)}. {vet.Words(who.Id, p)}", 13, g switch { Sign.Green => UiKit.Phosphor, Sign.Amber => UiKit.Amber, _ => UiKit.Alarm }));
                else if (vet.Running == p) _page.AddChild(Text($"{LabData.Line("probe_" + p)}: {LabData.Line("running_" + p)}", 13, UiKit.PhosphorDim));
            }
            _page.AddChild(new HSeparator());
            _page.AddChild(Text(vet.Advice(who.Id)));
            Row((LabData.Line("clear"), "", () => vet.Decide("clear")), (LabData.Line("doubt"), "", () => vet.Decide("doubt")), (LabData.Line("away"), "", () => vet.Decide("away")));
        }
        else _page.AddChild(Text(LabData.Line("nobody_waiting")));
        var here = vet.Aboard.ToList();
        if (here.Count == 0) return;
        _page.AddChild(new HSeparator());
        _page.AddChild(UiKit.Label(LabData.Line("aboard"), 13, UiKit.Amber));
        foreach (var r in here) _page.AddChild(Text($"{r.Name}, {r.Role}{(vet.Doubted(r.Id) ? LabData.Line("under_watch") : "")}. {Sv.S(r.Words, "gift")}"));
    }

    // ---------- the replicator ----------
    void Menu()
    {
        var s = Tank.Sim;
        var g = s.Galley;
        _page.AddChild(Text($"{LabData.Line("hopper")} {s.Pucks:0} PUCKS.  {LabData.Line("drift")} {g.DriftWord}", 13, g.Drift >= Galley.Memory ? UiKit.Alarm : g.Drift >= Galley.Odd ? UiKit.Amber : UiKit.Phosphor));
        foreach (bool drink in new[] { false, true })
        {
            _page.AddChild(UiKit.Label(LabData.Line(drink ? "drinks" : "dishes"), 13, UiKit.Amber));
            var grid = new GridContainer { Columns = 3, MouseFilter = Control.MouseFilterEnum.Ignore };
            grid.AddThemeConstantOverride("h_separation", 6); grid.AddThemeConstantOverride("v_separation", 4);
            foreach (var d in LabData.Dishes.Where(d => d.Drink == drink))
            {
                var b = UiKit.Button($"{d.Name}  {(d.Stress > 0f ? $"-{d.Stress:0.#} STRESS" : "FREE")}", 12);
                b.CustomMinimumSize = new Vector2(230, 26);
                var fans = s.Living.Where(c => d.Favourite.Contains(c.Id)).Select(TankSim.Last).ToList();
                b.TooltipText = (d.Stress > 0f ? $"{d.Pucks:0.#} pucks, {d.Water:0.#} water a night. " : "") + (fans.Count > 0 ? $"{LabData.Line("loved_by")} {string.Join(", ", fans)}" : "");
                UiKit.Lit(b, (drink ? g.Drink : g.Food) == d.Id);
                b.Disabled = !Tank.Planning;
                b.Pressed += () => { g.Order(d.Id); _drawn = ""; };
                grid.AddChild(b);
            }
            _page.AddChild(grid);
        }
        _page.AddChild(Text(LabData.Line("menu_note"), 12, UiKit.PhosphorDim));
        Row((LabData.Line("flush"), g.NoFlush, () => g.Flush()));
    }
}
