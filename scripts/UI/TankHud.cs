using System.Linq;
using Godot;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>Phase 2 diegetic CRT HUD: vitals strip, deck tabs, Silent Running, fire control, M.O.T.H.E.R., radar, log, crew bar.</summary>
public partial class TankHud : CanvasLayer
{
    public TankScene Tank;
    Label _vitals, _stores, _shift, _deckName, _hint, _log, _motherText, _motherHead;
    Button[] _tabs;
    Button _silent, _fire, _obey, _defy;

    public override void _Ready()
    {
        var root = UiKit.FullRect(new Control());
        AddChild(root);

        // top strip
        var top = UiKit.Panel(UiKit.PhosphorDim, 6);
        top.SetAnchorsPreset(Control.LayoutPreset.TopWide);
        top.OffsetLeft = 8; top.OffsetRight = -8; top.OffsetTop = 6;
        var tv = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _shift = UiKit.Label("", 15, UiKit.Amber);
        _vitals = UiKit.Label("", 14);
        _stores = UiKit.Label("", 13, UiKit.PhosphorDim);
        tv.AddChild(_shift); tv.AddChild(_vitals); tv.AddChild(_stores);
        top.AddChild(tv);
        root.AddChild(top);

        // left column: deck tabs + toggles
        var left = UiKit.Panel(UiKit.PhosphorDim, 8);
        left.Position = new Vector2(8, 104);
        var lv = new VBoxContainer();
        lv.AddThemeConstantOverride("separation", 6);
        left.AddChild(lv);
        _deckName = UiKit.Label("", 13, UiKit.Amber);
        lv.AddChild(UiKit.Label("FLOOR SELECT  [1][2][3] / Up-Down", 11, UiKit.PhosphorDim));
        _tabs = new Button[3];
        for (int i = 0; i < 3; i++)
        {
            int deck = i;
            _tabs[i] = UiKit.Button($"DECK {i + 1}: {new[] { "COMMAND", "HABITAT", "ENGINEERING" }[i]}", 13);
            _tabs[i].Pressed += () => Tank.SetDeck(deck);
            lv.AddChild(_tabs[i]);
        }
        lv.AddChild(_deckName);
        _silent = UiKit.Button("SILENT RUNNING [Space]", 13);
        _silent.Pressed += () => Tank.Sim.ToggleSilentRunning();
        lv.AddChild(_silent);
        _fire = UiKit.Button("FIRE MAIN GUN [F]", 13);
        _fire.Pressed += () => Tank.Fire();
        lv.AddChild(_fire);
        lv.AddChild(UiKit.Label("Click crew (or card) -> click station.\nWASD pan, wheel zoom, RMB/Esc deselect.", 11, UiKit.PhosphorDim));
        root.AddChild(left);

        // right column: M.O.T.H.E.R. + radar + log
        var right = UiKit.Panel(UiKit.Phosphor, 8);
        right.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        right.OffsetLeft = -388; right.OffsetRight = -8; right.OffsetTop = 104;
        right.GrowHorizontal = Control.GrowDirection.Begin;
        var rv = new VBoxContainer();
        rv.AddThemeConstantOverride("separation", 6);
        right.AddChild(rv);
        _motherHead = UiKit.Label("M.O.T.H.E.R. // COMMAND TERMINAL", 14);
        rv.AddChild(_motherHead);
        _motherText = UiKit.Label("", 12);
        _motherText.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _motherText.CustomMinimumSize = new Vector2(360, 64);
        rv.AddChild(_motherText);
        var ob = new HBoxContainer();
        _obey = UiKit.Button("OBEY", 13);
        _defy = UiKit.Button("DEFY", 13);
        _obey.Pressed += () => Tank.Mother.Answer(true);
        _defy.Pressed += () => Tank.Mother.Answer(false);
        ob.AddChild(_obey); ob.AddChild(_defy);
        rv.AddChild(ob);
        var radarRow = new HBoxContainer();
        radarRow.AddChild(new RadarDisplay { Sim = Tank.Sim, MouseFilter = Control.MouseFilterEnum.Ignore });
        _log = UiKit.Label("", 10, UiKit.PhosphorDim);
        _log.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _log.CustomMinimumSize = new Vector2(180, 180);
        _log.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        radarRow.AddChild(_log);
        rv.AddChild(radarRow);
        root.AddChild(right);

        // hint + crew bar along the bottom
        _hint = UiKit.Label("", 15, UiKit.Amber);
        _hint.SetAnchorsPreset(Control.LayoutPreset.CenterBottom);
        _hint.OffsetLeft = -400; _hint.OffsetRight = 400; _hint.OffsetTop = -140; _hint.OffsetBottom = -116;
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
        _shift.Text = $"IRON COFFIN  |  {s.ShiftLabel}  ({TankSim.ShiftLength - s.ShiftClock:0}s to rations)  |  " +
                      $"{(s.SilentRunning ? "SILENT RUNNING" : "ENGINES ONLINE")}  |  STEWARDS: {s.StewardState}";
        _vitals.Text = $"POWER {s.Power:0}%   NOISE {s.Noise:0}   REACTOR HEAT {s.Heat:0}  STABILITY {s.ReactorStability:0}%   " +
                       $"HULL {s.Hull:0}%   COLD {s.Cold:0}   MORALE {s.Morale:0}   COMPLIANCE {s.Compliance:0}";
        _stores.Text = $"RATIONS {s.Rations:0}  WATER {s.Water:0}  PUCKS {s.Pucks:0}  COOLANT {s.Coolant:0}  SHELLS {s.Shells:0}  " +
                       $"MEDKITS {s.Medkits:0.#}  STEWARD BATT {s.Batteries:0}  AMMO {s.Ammo:0}  RIFLES {s.Rifles:0}  TAPES {s.Tapes:0}  SPARES {s.SpareParts:0}";
        _vitals.AddThemeColorOverride("font_color", s.Heat >= 85f || s.Hull < 30f ? UiKit.Alarm : UiKit.Phosphor);

        for (int i = 0; i < _tabs.Length; i++)
            _tabs[i].AddThemeColorOverride("font_color", i == Tank.CurrentDeck ? UiKit.Amber : UiKit.Phosphor);
        _deckName.Text = "> " + Phase2.TankLayout.DeckNames[Tank.CurrentDeck];
        _silent.Text = s.SilentRunning ? "RESTORE POWER [Space]" : "SILENT RUNNING [Space]";
        _fire.Disabled = !s.CanFire;
        _fire.Text = s.CanFire ? $"FIRE MAIN GUN [F] ({s.Shells:0})" : !s.Staffed("scope") ? "FIRE: SCOPE UNMANNED" : s.SilentRunning ? "FIRE: NO POWER" : "FIRE: NO SHELLS";

        var p = Tank.Mother.Pending;
        _motherText.Text = p == null
            ? $"> AWAITING DIRECTIVES...  next transmission in {Tank.Mother.NextOrderIn:0}s\n> OBEYED {Tank.Mother.Obeyed}  DEFIED {Tank.Mother.Defied}"
            : $"> ORDER {p.Code}\n> {p.Body}\n> reply window {MotherTerminal.ReplyWindow - Tank.Mother.PendingTime:0}s";
        bool blink = p != null && Mathf.PosMod(Tank.Anim, 1f) < 0.5f;
        _motherHead.AddThemeColorOverride("font_color", blink ? UiKit.Amber : UiKit.Phosphor);
        _obey.Disabled = _defy.Disabled = p == null;

        _log.Text = string.Join("\n", s.Log.Skip(Mathf.Max(0, s.Log.Count - 7)).Select(l => "> " + l));
        _hint.Text = Tank.Hint;
    }
}
