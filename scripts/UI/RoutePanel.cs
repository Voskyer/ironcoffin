using System.Linq;
using Godot;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>The sector map sheet ([M], or click the war table): the map on the left; on the right the road leg by leg, what it adds up to and
/// what the crew think of it; underneath the keys that set the hull walking.</summary>
public partial class RoutePanel : CanvasLayer
{
    const int Side = 420;
    public TankScene Tank;
    UiRoot _root;
    public RouteView View { get; private set; }
    public PanelContainer Sheet { get; private set; }
    Label _title, _under, _status, _legs, _sum, _tip, _crewHead;
    VBoxContainer _crew;
    Button _safe, _short, _commit, _close;
    string _heard = "";

    /// <summary>What the panel says (for the tests).</summary>
    public string Legs => _legs.Text;
    public string Total => _sum.Text;
    public int VoicesShown => _crew.GetChildCount();
    public Button Commit => _commit;

    public override void _Ready()
    {
        Layer = 13;
        _root = new UiRoot { Visible = false };
        AddChild(_root);
        var panel = Sheet = UiKit.Panel(UiKit.Phosphor, 10);
        panel.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        panel.OffsetLeft = -650; panel.OffsetRight = 650; panel.OffsetTop = 100;
        _root.AddSheet(panel);
        var v = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        v.AddThemeConstantOverride("separation", 6);
        panel.AddChild(v);
        var head = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        head.AddThemeConstantOverride("separation", 16);
        _title = UiKit.Title("", 17);
        _status = UiKit.Label("", 14, UiKit.Phosphor);
        _status.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        head.AddChild(_title); head.AddChild(UiKit.Spacer()); head.AddChild(_status);
        v.AddChild(head);
        v.AddChild(_under = UiKit.Label("", 12, UiKit.AmberDim));
        v.AddChild(UiKit.Chevrons(6f));

        var body = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        body.AddThemeConstantOverride("separation", 12);
        v.AddChild(body);
        View = new RouteView { CustomMinimumSize = new Vector2(830, 426), Picked = n => Tank.PickPlace(n) };
        body.AddChild(View);
        var side = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(Side, 0) };
        side.AddThemeConstantOverride("separation", 5);
        body.AddChild(side);
        Label Block(int size, Color? c = null)
        {
            var l = UiKit.Label("", size, c);
            l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            l.CustomMinimumSize = new Vector2(Side, 0);
            side.AddChild(l);
            return l;
        }
        side.AddChild(UiKit.Label("THE ROAD", 12, UiKit.AmberDim));
        _legs = Block(12);
        _sum = Block(12, UiKit.Amber);
        side.AddChild(new HSeparator());
        _crewHead = Block(12, UiKit.AmberDim);
        _crew = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _crew.AddThemeConstantOverride("separation", 5);
        side.AddChild(_crew);
        _tip = UiKit.Label("", 12, UiKit.PhosphorDim);
        _tip.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _tip.CustomMinimumSize = new Vector2(1260, 32);
        v.AddChild(_tip);

        var keys = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        keys.AddThemeConstantOverride("separation", 8);
        Button Key(Button b, float width, System.Action press) { b.CustomMinimumSize = new Vector2(width, 38); b.Pressed += press; keys.AddChild(b); return b; }
        _safe = Key(UiKit.Button("SAFEST ROAD", 14), 170, () => Tank.TakeRoad(true));
        _short = Key(UiKit.Button("SHORTEST ROAD", 14), 170, () => Tank.TakeRoad(false));
        keys.AddChild(UiKit.Spacer());
        _commit = Key(UiKit.HardKey("SET THE ROAD AND WALK", CrtSkin.Amber3, 16), 330, () => { if (Tank.Sim.March.Underway) Tank.HoldRoad(); else Tank.CommitRoad(); });
        _close = Key(UiKit.Button("", 14, heavy: true), 260, () => Tank.CloseRoute());
        v.AddChild(keys);
    }

    public override void _Process(double delta)
    {
        bool opening = Tank.Opening is { Step: OpeningStep.Route };
        bool live = Tank.Cycle.Phase is DayPhase.Resolving or DayPhase.Action; // the watches are running: look, do not touch
        bool show = Tank.RouteOpen && (Tank.Planning || opening || live) && Tank.Sim.March.HasMission;
        _root.Visible = show;
        if (!show) return;
        Refresh(opening, live);
    }

    public void Refresh(bool opening = false, bool live = false)
    {
        var s = Tank.Sim;
        var m = s.March;
        if (m.Map is not { } map) return;
        View.March = m;
        View.Beside ??= () => Rig;
        (View.Motion, View.Into, View.Walk) = (Tank.Motion, Tank.Cycle.RoadPart, Tank.Walk);
        _title.Text = $"{m.Mission.Code}: {m.Mission.Title}";
        // the depth and the reply have a line of their own: beside a long title they pushed FOLD THE MAP off the screen
        _under.Text = $"{(m.Mission.Layer > 0 ? $"{m.Depth}  //  {(s.Dark ? Shutdown.Line("hud_link") : $"ORTHO REPLY {m.Reply} MIN")}  //  " : "")}{RouteData.Line("map")}";
        bool held = HullMotion.HeldSilent(s);
        _status.Text = held ? $"SILENT RUNNING: HULL HELD STILL{(Tank.Planning ? "  [SPACE] RESTORES POWER" : "")}" : $"{m.Status(s, HullMotion.Force(Tank.Motion) > 0f)}   {m.Km} KM WALKED";
        _status.AddThemeColorOverride("font_color", held ? UiKit.Alarm : UiKit.Phosphor);
        var legs = map.LegsOf(m.Plan);
        var halts = m.Halts;
        _legs.Text = legs.Count == 0
            ? m.OnTarget ? $"{m.Mission.Target}. You are there.\n{m.Mission.S("target_text")}" : $"To {m.Mission.Target}.\n{m.Mission.S("target_text")}\n\nClick a place with a green ring to start the road."
            : string.Join("\n", legs.Select((l, i) => $"{i + 1}. {map.Node(l.To).Name}{(halts.Contains(l.To) ? "  [HALT]" : "")}\n   {l.Terrain.Name}: {l.Km} km, {l.Watches - (i == 0 ? m.Walked : 0)} w, diff {l.Terrain.Difficulty}, {l.Terrain.RiskWord.ToLower()} risk"));
        var sum = map.Sum(m.Plan, m.Since - m.Walked);
        _sum.Text = legs.Count == 0 ? "" : $"{(m.Complete ? "TOTAL" : "SO FAR")} {sum.Km} km, {m.WatchesLeft} watches (4 a day). DIFFICULTY {sum.Difficulty} of 5.\nRISK OVER THE WHOLE ROAD {sum.Risk * 100f:0}%.\nWEAR -{sum.Wear:0.#} hull, heat {sum.Heat:+0;-0;0}{(sum.Rad ? ", RADIATION" : "")}. Halts: {halts.Count} ({m.Must.Count} required).";
        Voices(s, m);
        _safe.Disabled = _short.Disabled = m.OnTarget || live;
        _commit.Disabled = !m.Complete || m.OnTarget || live;
        _commit.Text = m.Underway ? "HALT THE HULL" : m.Committed ? "WALK ON" : "SET THE ROAD AND WALK";
        _close.Text = opening ? "DECIDE LATER [ENTER]" : "[ENTER] FOLD THE MAP";
        _tip.Text = live ? RouteData.Line("live") : Tip(m, map);
    }

    /// <summary>The old science rig, still crawling along beside the first road of the Salt Cistern once she has been seen (v0.32).</summary>
    (float, string, string)? Rig => Tank.Sim.Story.Has("rig_seen") && Tank.Sim.March.MissionId == "salt_cistern" ? (0.62f, "map/rig", "SD-4") : null;

    /// <summary>What is known about the place under the pointer, or how to use the map.</summary>
    string Tip(March m, RouteMap map)
    {
        if (View.Over < 0 || View.Over >= map.Nodes.Count) return $"Click a place to carry the road there. Click a place on the road to add or drop a halt. The hull has to be looked over at least every {RouteMap.Stretch} watches. Pointing at a place shows the roads around it.";
        var n = map.Node(View.Over);
        if (n.Id == map.Target.Id) return $"{n.Name}: {m.Mission.S("target_text")}";
        if (!n.CanHalt) return $"{n.Name}: where the hull set out from.";
        var place = RouteData.Place(n.Halt);
        string into = m.Plan.IndexOf(n.Id) is var i and > 0 ? "  Ground on the way in: " + map.Leg(m.Plan[i - 1], n.Id).Terrain.Hazard : "";
        return $"{n.Name} ({place.Name.ToLower()}). A halt here can: {string.Join(", ", place.Services.Select(id => RouteData.Services.First(x => x.Id == id).Option.Label.ToLower()))}.{into}";
    }

    void Voices(TankSim s, March m)
    {
        var said = Council.Hear(s, m);
        string key = string.Join("|", said.Select(v => v.Who.Id + v.Text));
        _crewHead.Text = m.Complete ? RouteData.Line("hear") : "THE CREW\nWaiting until there is a whole road to argue about.";
        if (key == _heard) return;
        _heard = key;
        foreach (var c in _crew.GetChildren()) { _crew.RemoveChild(c); c.QueueFree(); }
        foreach (var v in said)
            _crew.AddChild(EventModal.VoiceRow(s, v, Side, v.Side > 0 ? "FOR" : v.Side < 0 ? "AGAINST" : "WILL NOT SAY", v.Side > 0 ? UiKit.Phosphor : v.Side < 0 ? UiKit.Alarm : UiKit.AmberDim));
    }
}
