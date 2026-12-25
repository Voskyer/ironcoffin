using System.Linq;
using Godot;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>Phase 2 hardware HUD: status strip along the top, deck keys and planning switches down the left, radar and log
/// on the right, the crew strip along the bottom. The four panels frame the deck and never sit on it.</summary>
public partial class TankHud : CanvasLayer
{
    public const float RightPanelWidth = 300f, LeftPanelWidth = 286f;
    public TankScene Tank;
    Label _vitals, _stores, _phase, _deckName, _hint, _log, _aegis, _progress, _issue;
    Button[] _tabs;
    PanelContainer _left, _right;
    Button _silent, _endDay, _care, _duty, _radio, _scope, _guns, _map, _pipe;
    CrewBar _bar;
    UiRoot _strip;
    public const int StripLayer = 17;
    Control _silentStripe;
    public SilentBanner Silent { get; private set; }

    public override void _Ready()
    {
        var root = new UiRoot();
        AddChild(root);

        var top = UiKit.Panel(UiKit.PhosphorDim, 4);
        top.SetAnchorsPreset(Control.LayoutPreset.TopWide);
        top.OffsetLeft = 8; top.OffsetRight = -8; top.OffsetTop = 6;
        var tv = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        tv.AddThemeConstantOverride("separation", 1);
        _phase = UiKit.Label("", 15, UiKit.Amber);
        _vitals = UiKit.Label("", 14);
        _stores = UiKit.Label("", 12, UiKit.PhosphorDim);
        tv.AddChild(_phase); tv.AddChild(_vitals); tv.AddChild(_stores);
        top.AddChild(tv);
        root.AddChild(top);

        // left column: deck keys + planning switches
        var left = UiKit.Panel(UiKit.PhosphorDim, 6);
        left.Position = new Vector2(8, 104);
        left.CustomMinimumSize = new Vector2(LeftPanelWidth, 0);
        var lv = new VBoxContainer();
        lv.AddThemeConstantOverride("separation", 2);
        left.AddChild(lv);
        lv.AddChild(UiKit.Label("DECK SELECT  [1] [2] [3]  [TAB]", 11, UiKit.PhosphorDim));
        _tabs = new Button[3];
        string[] names = { "COMMAND", "HABITAT", "ENGINEERING" };
        for (int i = 0; i < 3; i++)
        {
            int deck = i;
            _tabs[i] = UiKit.Button($"{i + 1}  {names[i]}", 14);
            _tabs[i].Alignment = HorizontalAlignment.Left;
            _tabs[i].Pressed += () => Tank.SetDeck(deck);
            lv.AddChild(_tabs[i]);
        }
        _deckName = UiKit.Label("", 11, UiKit.Amber);
        lv.AddChild(_deckName);
        _map = UiKit.Button("MAP [M]", 13);
        _map.TooltipText = "The sector map: set the road, add halts, hear the crew";
        _map.Pressed += () => Tank.ToggleRoute();
        _pipe = UiKit.Button("INTERCOM [I]", 13);
        _pipe.TooltipText = "Call another deck, or go there";
        _pipe.Pressed += () => Tank.ToggleIntercom();
        var pipes = new HBoxContainer();
        pipes.AddThemeConstantOverride("separation", 5);
        foreach (var b in new[] { _map, _pipe }) { b.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; pipes.AddChild(b); }
        lv.AddChild(pipes);
        lv.AddChild(new HSeparator());

        _care = UiKit.Button("CREW CARE & RATIONS [C]", 13);
        _care.Pressed += () => Tank.ToggleCare();
        lv.AddChild(_care);
        _issue = UiKit.Label("", 11, UiKit.PhosphorDim);
        lv.AddChild(_issue);
        _duty = UiKit.Button("DUTY BOARD [Z]", 13);
        _duty.Pressed += () => Tank.ToggleDuty();
        lv.AddChild(_duty);
        _radio = UiKit.Button("RADIO / COMMS [T]", 13);
        _radio.Pressed += () => Tank.ToggleRadio();
        lv.AddChild(_radio);
        _scope = UiKit.Button("GUNNERY [V]", 13);
        _scope.Pressed += () => Tank.ToggleScope();
        _guns = UiKit.Button("GUN LOG [G]", 13);
        _guns.TooltipText = "Every shot fired, what it cost, and the numbers each weapon runs on";
        _guns.Pressed += () => Tank.ToggleGuns();
        var sights = new HBoxContainer();
        sights.AddThemeConstantOverride("separation", 5);
        foreach (var b in new[] { _scope, _guns }) { b.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; sights.AddChild(b); }
        lv.AddChild(sights);
        var science = UiKit.Button("SCIENCE [J]", 13);
        science.TooltipText = "The bench, newcomers, and what the replicator serves";
        science.Pressed += () => Tank.ToggleLab();
        var books = new HBoxContainer();
        books.AddThemeConstantOverride("separation", 5);
        var log = UiKit.Button("DOSSIER [L]", 13);
        log.Pressed += () => Tank.OpenDossier();
        var codex = UiKit.Button("CODEX [K]", 13);
        codex.Pressed += () => Tank.OpenCodex();
        var plan = UiKit.Button("PLAN [B]", 13);
        plan.Pressed += () => Tank.TogglePlan();
        foreach (var b in new[] { log, codex }) { b.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; books.AddChild(b); }
        lv.AddChild(books);
        var sheets = new HBoxContainer();
        sheets.AddThemeConstantOverride("separation", 5);
        foreach (var b in new[] { plan, science }) { b.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; sheets.AddChild(b); }
        lv.AddChild(sheets);
        _silentStripe = UiKit.Chevrons(6f, CrtSkin.Blood2);
        lv.AddChild(_silentStripe);
        _silent = UiKit.Button("SILENT RUNNING [SPACE]", 13, heavy: true);
        _silent.Pressed += () => Tank.ToggleSilent();
        lv.AddChild(_silent);
        _endDay = UiKit.HardKey("END DAY [ENTER]", CrtSkin.Amber3, 17);
        _endDay.CustomMinimumSize = new Vector2(0, 44);
        _endDay.Pressed += () => { if (Tank.Cycle.Phase == DayPhase.Action) Tank.CarryOn(); else Tank.EndDay(); };
        lv.AddChild(_endDay);
        _progress = UiKit.Label("", 12, UiKit.Amber);
        lv.AddChild(_progress);
        lv.AddChild(UiKit.Label("Portrait: their file. Card keys: zone.\nSHIFT+click a station: emergency order.\nWASD pan  WHEEL zoom  ESC pause", 11, UiKit.PhosphorDim));
        root.AddChild(left);
        _left = left;

        // right column: A.E.G.I.S. tally, radar, log (narrow, so the deck's right-hand machinery stays in view)
        var right = UiKit.Panel(UiKit.PhosphorDim, 6);
        right.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        right.OffsetLeft = -RightPanelWidth - 8; right.OffsetRight = -8; right.OffsetTop = 104;
        right.GrowHorizontal = Control.GrowDirection.Begin;
        var rv = new VBoxContainer();
        rv.AddThemeConstantOverride("separation", 6);
        right.AddChild(rv);
        _aegis = UiKit.Label("", 11);
        rv.AddChild(_aegis);
        var radar = new RadarDisplay { Sim = Tank.Sim, Scope = Tank.Scope, MouseFilter = Control.MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(150, 150) };
        radar.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        rv.AddChild(radar);
        rv.AddChild(new HSeparator());
        _log = UiKit.Label("", 11, UiKit.PhosphorDim);
        _log.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _log.CustomMinimumSize = new Vector2(RightPanelWidth - 36, 210);
        _log.VerticalAlignment = VerticalAlignment.Bottom;
        _log.ClipText = true;
        rv.AddChild(_log);
        root.AddChild(right);
        _right = right;

        _hint = UiKit.Label("", 15, UiKit.Amber, outline: 4);
        _hint.SetAnchorsPreset(Control.LayoutPreset.CenterBottom);
        _hint.OffsetLeft = -500; _hint.OffsetRight = 500; _hint.OffsetTop = -192; _hint.OffsetBottom = -166;
        _hint.HorizontalAlignment = HorizontalAlignment.Center;
        root.AddChild(_hint);
        root.AddChild(Silent = new SilentBanner { Tank = Tank });
        // the strip lies over the care sheet, the duty board and the files, so a portrait can always be clicked; the terminal and cards lie over it
        var above = new CanvasLayer { Layer = StripLayer };
        AddChild(above);
        above.AddChild(_strip = new UiRoot());
        AddBar();
    }

    /// <summary>Somebody came aboard or was put out: deal the crew strip again.</summary>
    public void Muster()
    {
        _bar.QueueFree();
        AddBar();
    }

    void AddBar()
    {
        var bar = _bar = new CrewBar { Tank = Tank };
        bar.SetAnchorsPreset(Control.LayoutPreset.BottomWide);
        bar.GrowVertical = Control.GrowDirection.Begin;
        bar.OffsetLeft = 8; bar.OffsetRight = -8; bar.OffsetBottom = -6;
        _strip.AddChild(bar);
    }

    public override void _Process(double delta)
    {
        var s = Tank.Sim;
        var c = Tank.Cycle;
        string phase = c.Phase switch
        {
            DayPhase.Morning => "MORNING TERMINAL",
            DayPhase.Briefing => s.StandingDown ? "STAND-DOWN: FIRST MEAL" : "BREAKFAST BRIEFING",
            DayPhase.Planning => s.AtStations ? "BATTLE STATIONS (PAUSED)" : "PLANNING (PAUSED)",
            DayPhase.Resolving when s.StandingDown => $"STAND-DOWN - {c.WatchLabel}",
            DayPhase.Resolving => $"{(Tank.Motion == HullState.Marching ? "UNDER WAY" : "WATCH RUNNING")} - {c.WatchLabel}",
            DayPhase.Action => $"CLOCK STOPPED - {c.WatchLabel}",
            DayPhase.Event => $"EVENT - {c.WatchLabel}",
            DayPhase.Opening => "BATTLE STATIONS",
            _ => "LOST",
        };
        _phase.Text = $"{Lore.Designation}  |  {s.DayLabel}  |  {phase}  |  {(s.SilentRunning ? HullMotion.HeldSilent(s) ? "SILENT RUNNING, HULL HELD STILL" : "SILENT RUNNING" : s.March.HasMission || s.March.Detour > 0 ? s.March.Status(s, HullMotion.Force(Tank.Motion) > 0f) : "ENGINES ONLINE")}  |  STANDING: {s.Story.TrackLabel}{(s.StewardsKnown ? "  |  STEWARDS: " + s.StewardState : "")}";
        _vitals.Text = $"POWER {s.Power:0}%   NOISE {s.Noise:0}   REACTOR HEAT {s.GaugeHeat:0}  STABILITY {s.ReactorStability:0}%   " +
                       $"HULL {s.Hull:0}%   COLD {s.Cold:0}   MORALE {s.Morale:0}{(s.Dark ? "" : $"   COMPLIANCE {s.Compliance:0}")}   ALIGNMENT {s.Story.Alignment:+0;-0;0}";
        _stores.Text = $"RATIONS {s.Rations:0.#}  WATER {s.Water:0.#}  PUCKS {s.Pucks:0}  COOLANT {s.Coolant:0}  SHELLS {s.Shells:0}  " +
                       $"MEDKITS {s.Medkits:0.#}  {(s.StewardsKnown ? "STEWARD BATT" : "S-CELLS")} {s.Batteries:0}  AMMO {s.Ammo:0}  RIFLES {s.Rifles:0}  TAPES {s.Tapes:0}  SPARES {s.SpareParts:0}  FUEL {s.Fuel:0}{(s.Passengers.Any() ? $"  |  ROLL CALL {s.Living.Count()} + {s.Passengers.Count()} OFF THE SMALL MERCY" : "")}";
        _vitals.AddThemeColorOverride("font_color", s.GaugeHeat >= 85f || s.Hull < 30f ? UiKit.Alarm : UiKit.Phosphor);

        for (int i = 0; i < _tabs.Length; i++) UiKit.Lit(_tabs[i], i == Rooms.Main(Tank.CurrentDeck));
        _deckName.Text = "> " + Tank.Decks[Tank.CurrentDeck].Name;
        bool plan = Tank.Planning, hands = c.HandsFree;
        _left.Visible = _right.Visible = c.Phase is not (DayPhase.Briefing or DayPhase.Opening);
        _care.Disabled = !plan || s.AtStations;
        UiKit.Lit(_care, plan && Tank.CareOpen);
        _issue.Text = s.AtStations ? "Galley shut: battle stations" : $"Food {s.FoodIssue:0.#}/{s.Rations:0.#}   Water {s.WaterIssue:0.#}/{s.Water:0.#}" +
                      (s.QuotaDays > 0 ? $"\nA.E.G.I.S. quota {s.FoodQuota:0.##}{(s.OverQuota ? "  OVER" : "")}" : "");
        _issue.AddThemeColorOverride("font_color", s.OverQuota || s.FoodIssue > s.Rations || s.WaterIssue > s.Water ? UiKit.Alarm : UiKit.PhosphorDim);
        _duty.Disabled = !plan;
        UiKit.Lit(_duty, plan && Tank.DutyOpen);
        _radio.Disabled = !hands;
        UiKit.Lit(_radio, hands && Tank.RadioOpen);
        _scope.Disabled = !hands;
        UiKit.Lit(_scope, hands && Tank.ScopeOpen);
        _guns.Disabled = !hands;
        UiKit.Lit(_guns, Tank.GunsOpen);
        _map.Disabled = !hands || !s.March.HasMission;
        UiKit.Lit(_map, Tank.RouteOpen);
        _pipe.Disabled = !hands;
        UiKit.Lit(_pipe, Tank.IntercomOpen || Tank.Incoming != null);
        _silent.Disabled = !hands;
        _silent.Text = s.SilentRunning ? "RESTORE POWER [SPACE]" : "SILENT RUNNING [SPACE]";
        UiKit.Lit(_silent, s.SilentRunning, UiKit.Alarm);
        _silentStripe.Visible = s.SilentRunning;
        _endDay.Disabled = !c.AtInstruments;
        _endDay.Text = c.Phase == DayPhase.Action ? s.OnRange ? "WAIT A WATCH [ENTER]" : "CARRY ON [ENTER]" : s.MustPlot ? "PLOT THE COURSE [M]" : HullMotion.HeldSilent(s) ? "WAIT IN SILENCE [ENTER]" : s.AtStations ? "WALK ON [ENTER]" : "END DAY [ENTER]";
        _progress.Text = c.Phase is DayPhase.Resolving or DayPhase.Event or DayPhase.Action
            ? $"WATCH {Mathf.Min(s.Watch + 1, s.WatchesPerDay)}/{s.WatchesPerDay}  " + new string('#', Mathf.Min(s.WatchesPerDay * 4, s.Watch * 4 + Mathf.FloorToInt(c.IntoWatch * 4f))).PadRight(s.WatchesPerDay * 4, '.') + (c.WatchLeft >= 0f && Tank.Paced ? $"  {Mathf.CeilToInt(c.WatchLeft) / 60}:{Mathf.CeilToInt(c.WatchLeft) % 60:00}" : "")
            : "";

        var p = Tank.Aegis.Pending;
        if (s.Dark) _aegis.Text = $"{Lore.Tier}\n{Shutdown.Line("hud_link")}\n{s.March.Depth}\n{Shutdown.Line(s.LogKept ? "hud_hand" : "hud_drift")}";
        else _aegis.Text = $"{Lore.Tier}\nROUTED BY {Lore.Authority}: REPLY {s.March.Reply} MIN\n{s.March.Depth}\n{AegisTerminal.Name}  OBEYED {Tank.Aegis.Obeyed}  DEFIED {Tank.Aegis.Defied}  DEFERRED {Tank.Aegis.Deferred}" +
                      (p != null ? $"\nOPEN ORDER: {p.Code}" : "");
        _log.Text = string.Join("\n", s.Log.Skip(Mathf.Max(0, s.Log.Count - 7)).Select(l => "> " + l));
        Silent.Refresh();
        _hint.Text = Silent.Visible ? "" : Tank.Hint; // the sign has the last word on why she stands
    }
}
