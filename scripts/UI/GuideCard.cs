using Godot;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>A page of the field manual, dropped at the top of the deck where the intercom's call card also hangs (never both). It takes no keys
/// and stops nothing: read it, close it, or simply do what it says.</summary>
public partial class GuideCard : CanvasLayer
{
    public TankScene Tank;
    PanelContainer _card;
    Label _title, _text;
    GuidePage _shown;

    public bool Up => _card.Visible;
    public string Text => _text.Text;

    public override void _Ready()
    {
        Layer = 11;
        var root = new UiRoot();
        AddChild(root);
        _card = UiKit.Panel(UiKit.PhosphorDim, 8);
        _card.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        _card.OffsetLeft = -320; _card.OffsetRight = 320; _card.OffsetTop = 104;
        _card.Visible = false;
        root.AddChild(_card);
        var v = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        v.AddThemeConstantOverride("separation", 4);
        _card.AddChild(v);
        var head = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        head.AddThemeConstantOverride("separation", 8);
        _title = UiKit.Label("", 12, UiKit.Amber);
        _title.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        var ok = UiKit.Button("GOT IT", 12);
        ok.Pressed += () => Tank.Guide.Close(Tank.Sim);
        var no = UiKit.Button("NO MORE OF THESE", 12);
        no.Pressed += () => Tank.Guide.Shut(Tank.Sim);
        head.AddChild(_title); head.AddChild(UiKit.Spacer()); head.AddChild(ok); head.AddChild(no);
        v.AddChild(head);
        _text = UiKit.Label("", 14);
        _text.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _text.CustomMinimumSize = new Vector2(610, 0);
        v.AddChild(_text);
    }

    public override void _Process(double delta)
    {
        var page = Tank.Guide.Now;
        bool sheet = Tank.CareOpen || Tank.RadioOpen || Tank.DutyOpen || Tank.GunsOpen || Tank.LogOpen || Tank.PlanOpen || Tank.LabOpen || Tank.RouteOpen || Tank.IntercomOpen || Tank.ScopeOpen || Tank.FileOn != null;
        _card.Visible = page != null && !sheet && Tank.Incoming == null && Tank.Cycle.Phase != DayPhase.Event;
        float aside = Tank.Cycle.Phase == DayPhase.Briefing ? -150f : 0f; // the table's panel takes the right-hand side
        _card.OffsetLeft = aside - 320f; _card.OffsetRight = aside + 320f;
        if (page == null || page == _shown) return;
        _shown = page;
        _title.Text = "FIELD MANUAL  //  " + page.Title;
        _text.Text = page.Text;
        _card.ResetSize();
    }
}
