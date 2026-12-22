using Godot;
using IronCoffin.Audio;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>The Deck 1 periscope (planning, [V] or click the scope): the eyepiece on the left, and on the right what A.E.G.I.S. says
/// is on that bearing beside what you can actually see. Anything identified goes straight into the dossier.</summary>
public partial class PeriscopePanel : CanvasLayer
{
    public TankScene Tank;
    UiRoot _root;
    TextureRect _glass;
    Label _bearing, _claim, _seen, _status;
    ProgressBar _charge, _focus;
    Record _last;

    Periscope Scope => Tank.Scope;

    public override void _Ready()
    {
        Layer = 15;
        _root = new UiRoot { Visible = false };
        AddChild(_root);
        var panel = UiKit.Panel(UiKit.PhosphorDim, 12);
        panel.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        panel.OffsetLeft = -478; panel.OffsetRight = 478; panel.OffsetTop = 104;
        _root.AddSheet(panel);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 6);
        panel.AddChild(v);
        var head = new HBoxContainer();
        head.AddChild(UiKit.Title("PERISCOPE", 18));
        head.AddChild(UiKit.Spacer());
        var close = UiKit.Button("[V] LOWER THE MAST", 14);
        close.Pressed += () => Tank.ToggleScope();
        head.AddChild(close);
        v.AddChild(head);
        v.AddChild(UiKit.Chevrons(6f));

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 14);
        v.AddChild(row);
        var port = new SubViewport
        {
            Size = new Vector2I(PeriscopeView.Res, PeriscopeView.Res), Disable3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.WhenParentVisible,
        };
        port.AddChild(new PeriscopeView { Scope = Scope });
        _glass = new TextureRect
        {
            CustomMinimumSize = new Vector2(PeriscopeView.Res * 2, PeriscopeView.Res * 2), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest, MouseFilter = Control.MouseFilterEnum.Stop,
        };
        _glass.AddChild(port);
        _glass.Texture = port.GetTexture();
        _glass.GuiInput += e => { if (e is InputEventMouseMotion m && m.ButtonMask.HasFlag(MouseButtonMask.Left)) Scope.Turn(-m.Relative.X * 0.12f); };
        row.AddChild(_glass);

        var side = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        side.AddThemeConstantOverride("separation", 7);
        row.AddChild(side);
        _bearing = UiKit.Title("", 20, UiKit.Phosphor);
        side.AddChild(_bearing);
        side.AddChild(UiKit.Label("MAST BATTERY", 11, UiKit.PhosphorDim));
        side.AddChild(_charge = UiKit.Bar(CrtSkin.Amber2, 340, 10));
        side.AddChild(UiKit.Label("FOCUS", 11, UiKit.PhosphorDim));
        side.AddChild(_focus = UiKit.Bar(CrtSkin.Crt2, 340, 10));
        side.AddChild(new HSeparator());
        side.AddChild(UiKit.Label("A.E.G.I.S. SAYS", 12, UiKit.Amber));
        side.AddChild(_claim = Page(88));
        side.AddChild(UiKit.Label("YOU SEE", 12, UiKit.Amber));
        side.AddChild(_seen = Page(176));
        side.AddChild(UiKit.Spacer(vertical: true));
        side.AddChild(_status = UiKit.Label("", 11, UiKit.PhosphorDim));
    }

    static Label Page(float height)
    {
        var l = UiKit.Label("", 13);
        l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        l.CustomMinimumSize = new Vector2(350, height);
        return l;
    }

    public override void _Process(double delta)
    {
        bool show = Tank.Planning && Tank.ScopeOpen;
        if (_root.Visible && !show) { Sfx.I?.StopLoops("static"); _last = null; }
        _root.Visible = show;
        if (!show) return;
        if (!Scope.Raised) { Tank.CloseScope(); Tank.Hint = "PERISCOPE BATTERY FLAT. The mast drops on its own."; return; }
        float dt = (float)delta;
        float dir = Axis(Key.D, Key.Right) - Axis(Key.A, Key.Left);
        if (dir != 0f) Scope.Turn(dir * (Input.IsPhysicalKeyPressed(Key.Shift) ? 9f : 42f) * dt);
        Sfx.I?.Loop("static", dir != 0f ? 0.10f : 0.04f, 0.6f);
        if (Scope.Tick(dt) is { } page) { _last = page; Sfx.I?.Play("lock", -8f, 0.8f); }

        var fix = Scope.InReticle;
        _bearing.Text = $"BEARING {Scope.Bearing:000}";
        _charge.Value = Scope.Charge;
        _focus.Value = Scope.Focus * 100f;
        bool known = fix != null && Periscope.Seen(Tank.Sim, fix.What.Id) && Scope.Focus >= 1f;
        if (known) _last = Tank.Sim.Story.Dossier.Find(r => r.Kind == "SCOPE" && r.Id == fix.What.Id);
        if (known && _last != null) { _claim.Text = _last.Claim; _seen.Text = $"{_last.Title.ToUpper()}\n{_last.Text}"; }
        else
        {
            _claim.Text = fix != null ? "(hold steady)" : Tank.Sim.Threat.Active ? Tank.Sim.Fill("{radar}, BEARING {bearing}, RANGE {range}.") : "NOTHING TO REPORT ON THIS BEARING.";
            _seen.Text = fix != null ? "Something. Hold it in the ring." : "Ash. Fog. The edge of the lens.";
        }
        _status.Text = $"A D / ARROWS turn, SHIFT slow, or drag the glass\nMast noise today +{Scope.NoiseToday:0}.  {(Scope.Manned ? "Operator at the scope: focus is faster" : "Nobody posted: focus is slow")}\nSightings are filed in the DOSSIER [L]";
    }

    static float Axis(Key a, Key b) => Input.IsPhysicalKeyPressed(a) || Input.IsPhysicalKeyPressed(b) ? 1f : 0f;

    public override void _UnhandledInput(InputEvent e)
    {
        if (!_root.Visible || e is not InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.V }) return;
        Tank.ToggleScope();
        GetViewport().SetInputAsHandled();
    }

    public override void _ExitTree() => Sfx.I?.StopLoops("static");
}
