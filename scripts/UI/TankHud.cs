using System.Linq;
using Godot;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>Phase 2 CRT HUD: day/phase strip, vitals, deck tabs, planning controls (crew care, Silent Running, END DAY),
/// radar + log on the right, crew bar along the bottom.</summary>
public partial class TankHud : CanvasLayer
{
    public const float RightPanelWidth = 300f;
    public TankScene Tank;
    Label _vitals, _stores, _phase, _deckName, _hint, _log, _aegis, _progress, _issue;
    Button[] _tabs;
    PanelContainer _left, _right;
    Button _silent, _endDay, _care;

    public override void _Ready()
    {
        var root = UiKit.FullRect(new Control());
        AddChild(root);

        var top = UiKit.Panel(UiKit.PhosphorDim, 6);
        top.SetAnchorsPreset(Control.LayoutPreset.TopWide);
        top.OffsetLeft = 8; top.OffsetRight = -8; top.OffsetTop = 6;
        var tv = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _phase = UiKit.Label("", 15, UiKit.Amber);
        _vitals = UiKit.Label("", 14);
        _stores = UiKit.Label("", 13, UiKit.PhosphorDim);
        tv.AddChild(_phase); tv.AddChild(_vitals); tv.AddChild(_stores);
        top.AddChild(tv);
        root.AddChild(top);

        // left column: floors + planning controls
        var left = UiKit.Panel(UiKit.PhosphorDim, 8);
        left.Position = new Vector2(8, 104);
        var lv = new VBoxContainer();
        lv.AddThemeConstantOverride("separation", 6);
        left.AddChild(lv);
        lv.AddChild(UiKit.Label("FLOOR SELECT  [1][2][3] / Up-Down", 11, UiKit.PhosphorDim));
        _tabs = new Button[3];
        string[] names = { "COMMAND", "HABITAT", "ENGINEERING" };
        for (int i = 0; i < 3; i++)
        {
            int deck = i;
            _tabs[i] = UiKit.Button($"DECK {i + 1}: {names[i]}", 13);
            _tabs[i].Pressed += () => Tank.SetDeck(deck);
            lv.AddChild(_tabs[i]);
        }
        _deckName = UiKit.Label("", 12, UiKit.Amber);
        lv.AddChild(_deckName);

        _care = UiKit.Button("CREW CARE & RATIONS [C]", 13);
        _care.Pressed += () => { if (Tank.Planning) Tank.CareOpen = !Tank.CareOpen; };
        lv.AddChild(_care);
        _issue = UiKit.Label("", 11, UiKit.PhosphorDim);
        lv.AddChild(_issue);
        _silent = UiKit.Button("SILENT RUNNING [Space]", 13);
        _silent.Pressed += () => { if (Tank.Planning) Tank.Sim.ToggleSilentRunning(); };
        lv.AddChild(_silent);
        _endDay = UiKit.Button("END DAY / EXECUTE SHIFT [Enter]", 15);
        _endDay.CustomMinimumSize = new Vector2(0, 48);
        _endDay.Pressed += () => Tank.EndDay();
        lv.AddChild(_endDay);
        _progress = UiKit.Label("", 12, UiKit.Amber);
        lv.AddChild(_progress);
        lv.AddChild(UiKit.Label("Click crew (or card) -> click station.\nWASD pan, wheel zoom, RMB/Esc deselect.", 11, UiKit.PhosphorDim));
        root.AddChild(left);
        _left = left;

        // right column: radar + log (kept narrow so the deck's right-hand machinery stays visible)
        var right = UiKit.Panel(UiKit.Phosphor, 8);
        right.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        right.OffsetLeft = -RightPanelWidth - 8; right.OffsetRight = -8; right.OffsetTop = 104;
        right.GrowHorizontal = Control.GrowDirection.Begin;
        var rv = new VBoxContainer();
        rv.AddThemeConstantOverride("separation", 6);
        right.AddChild(rv);
        _aegis = UiKit.Label("", 12);
        rv.AddChild(_aegis);
        var radar = new RadarDisplay { Sim = Tank.Sim, MouseFilter = Control.MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(150, 150) };
        radar.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        rv.AddChild(radar);
        _log = UiKit.Label("", 10, UiKit.PhosphorDim);
        _log.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _log.CustomMinimumSize = new Vector2(RightPanelWidth - 20, 200);
        rv.AddChild(_log);
        root.AddChild(right);
        _right = right;

        _hint = UiKit.Label("", 15, UiKit.Amber);
        _hint.SetAnchorsPreset(Control.LayoutPreset.CenterBottom);
        _hint.OffsetLeft = -400; _hint.OffsetRight = 400; _hint.OffsetTop = -156; _hint.OffsetBottom = -132;
        _hint.HorizontalAlignment = HorizontalAlignment.Center;
        root.AddChild(_hint);
        var bar = new CrewBar { Tank = Tank };
        bar.SetAnchorsPreset(Control.LayoutPreset.BottomWide);
        bar.GrowVertical = Control.GrowDirection.Begin;
        bar.OffsetLeft = 8; bar.OffsetRight = -8; bar.OffsetBottom = -6;
        root.AddChild(bar);
    }

    public override void _Process(double delta)
    {
        var s = Tank.Sim;
        var c = Tank.Cycle;
        string phase = c.Phase switch
        {
            DayPhase.Morning => "MORNING TERMINAL",
            DayPhase.Briefing => "BREAKFAST BRIEFING",
            DayPhase.Planning => "PLANNING (PAUSED)",
            DayPhase.Resolving => $"RESOLVING - {c.WatchLabel}",
            DayPhase.Event => $"EVENT - {c.WatchLabel}",
            _ => "LOST",
        };
        _phase.Text = $"IRON COFFIN  |  {s.DayLabel}  |  {phase}  |  {(s.SilentRunning ? "SILENT RUNNING" : "ENGINES ONLINE")}  |  STEWARDS: {s.StewardState}";
        _vitals.Text = $"POWER {s.Power:0}%   NOISE {s.Noise:0}   REACTOR HEAT {s.Heat:0}  STABILITY {s.ReactorStability:0}%   " +
                       $"HULL {s.Hull:0}%   COLD {s.Cold:0}   MORALE {s.Morale:0}   COMPLIANCE {s.Compliance:0}";
        _stores.Text = $"RATIONS {s.Rations:0.#}  WATER {s.Water:0.#}  PUCKS {s.Pucks:0}  COOLANT {s.Coolant:0}  SHELLS {s.Shells:0}  " +
                       $"MEDKITS {s.Medkits:0.#}  STEWARD BATT {s.Batteries:0}  AMMO {s.Ammo:0}  RIFLES {s.Rifles:0}  TAPES {s.Tapes:0}  SPARES {s.SpareParts:0}";
        _vitals.AddThemeColorOverride("font_color", s.Heat >= 85f || s.Hull < 30f ? UiKit.Alarm : UiKit.Phosphor);

        for (int i = 0; i < _tabs.Length; i++)
            _tabs[i].AddThemeColorOverride("font_color", i == Tank.CurrentDeck ? UiKit.Amber : UiKit.Phosphor);
        _deckName.Text = "> " + TankLayout.DeckNames[Tank.CurrentDeck];
        bool plan = Tank.Planning;
        _left.Visible = _right.Visible = c.Phase != DayPhase.Briefing;
        _care.Disabled = !plan;
        _issue.Text = $"Food {s.FoodIssue:0.#}/{s.Rations:0.#}   Water {s.WaterIssue:0.#}/{s.Water:0.#}" +
                      (s.QuotaDays > 0 ? $"\nA.E.G.I.S. quota {s.FoodQuota:0.##}{(s.OverQuota ? "  OVER" : "")}" : "");
        _issue.AddThemeColorOverride("font_color", s.OverQuota || s.FoodIssue > s.Rations || s.WaterIssue > s.Water ? UiKit.Alarm : UiKit.PhosphorDim);
        _silent.Disabled = !plan;
        _silent.Text = s.SilentRunning ? "RESTORE POWER [Space]" : "SILENT RUNNING [Space]";
        _endDay.Disabled = !plan;
        _progress.Text = c.Phase is DayPhase.Resolving or DayPhase.Event
            ? $"WATCH {Mathf.Min(s.Watch + 1, s.WatchesPerDay)}/{s.WatchesPerDay}  " + new string('#', s.Watch * 4).PadRight(s.WatchesPerDay * 4, '.')
            : "";

        var p = Tank.Aegis.Pending;
        _aegis.Text = $"{AegisTerminal.Name}  OBEYED {Tank.Aegis.Obeyed}  DEFIED {Tank.Aegis.Defied}  DEFERRED {Tank.Aegis.Deferred}" +
                      (p != null ? $"\nOPEN ORDER: {p.Code}" : "");
        _log.Text = string.Join("\n", s.Log.Skip(Mathf.Max(0, s.Log.Count - 9)).Select(l => "> " + l));
        _hint.Text = Tank.Hint;
    }
}
