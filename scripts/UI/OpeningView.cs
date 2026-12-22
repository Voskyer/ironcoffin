using Godot;
using IronCoffin.Audio;
using IronCoffin.Core;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>The first minutes aboard, on screen: the dispatch on a red-lit terminal, then black bars and a speaking face while the crew
/// run to battle stations. The map (RoutePanel) takes over from there and this removes itself.</summary>
public partial class OpeningView : CanvasLayer
{
    public TankScene Tank;
    Control _sheet, _bars;
    TextureRect _glow;
    Label _print, _keys, _name, _words, _go;
    HBoxContainer _said;
    MoodPortrait _face;
    string _who = "-";

    public override void _Ready()
    {
        Layer = 22;
        var root = new UiRoot();
        AddChild(root);

        // the dispatch
        _sheet = UiKit.FullRect(new Control());
        root.AddChild(_sheet);
        _sheet.AddChild(UiKit.FullRect(new ColorRect { Color = new Color(0.02f, 0.006f, 0.006f, 0.97f) }));
        var bezel = new CrtBezel { Nameplate = "COMMAND DISPATCH  //  FLASH", GlassColour = new Color(0.05f, 0.016f, 0.012f), Glow = new Color(1f, 0.35f, 0.2f, 0.10f) };
        bezel.Leds.Add(("FLASH", CrtSkin.BloodLit, () => 2));
        bezel.Leds.Add(("LINK", CrtSkin.Amber3, () => 1));
        bezel.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        bezel.OffsetLeft = 240; bezel.OffsetRight = -240; bezel.OffsetTop = 90; bezel.OffsetBottom = -90;
        bezel.GuiInput += Clicked;
        _sheet.AddChild(bezel);
        var v = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        v.AddThemeConstantOverride("separation", 12);
        bezel.Body.AddChild(v);
        v.AddChild(UiKit.Chevrons(10f, CrtSkin.Blood2));
        v.AddChild(UiKit.Title("URGENT COMMAND DISPATCH", 26, UiKit.Alarm));
        v.AddChild(UiKit.Label(Lore.Hull("terminal"), 12, UiKit.AmberDim));
        _print = UiKit.Label("", 19, UiKit.Amber);
        _print.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _print.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        v.AddChild(_print);
        _go = UiKit.Label("", 15, UiKit.Phosphor);
        v.AddChild(_go);

        // battle stations
        _bars = UiKit.FullRect(new Control());
        _bars.MouseFilter = Control.MouseFilterEnum.Stop;
        _bars.GuiInput += Clicked;
        root.AddChild(_bars);
        _bars.AddChild(_glow = UiKit.FullRect(AlertGlow.Vignette()));
        ColorRect Bar(Control.LayoutPreset at) { var b = new ColorRect { Color = CrtSkin.Ink, MouseFilter = Control.MouseFilterEnum.Ignore }; b.SetAnchorsPreset(at); _bars.AddChild(b); return b; }
        Bar(Control.LayoutPreset.TopWide).OffsetBottom = 92;
        Bar(Control.LayoutPreset.BottomWide).OffsetTop = -200;
        var head = UiKit.Title("BATTLE STATIONS", 24, UiKit.Alarm);
        head.Position = new Vector2(48, 30);
        _bars.AddChild(head);
        var strip = UiKit.Chevrons(6f, CrtSkin.Blood2);
        strip.SetAnchorsPreset(Control.LayoutPreset.TopWide);
        strip.OffsetTop = 86; strip.OffsetBottom = 92;
        _bars.AddChild(strip);
        _said = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _said.SetAnchorsPreset(Control.LayoutPreset.BottomWide);
        _said.OffsetLeft = 48; _said.OffsetRight = -48; _said.OffsetTop = -186; _said.OffsetBottom = -46;
        _said.AddThemeConstantOverride("separation", 22);
        _bars.AddChild(_said);
        var text = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _name = UiKit.Label("", 15, UiKit.AmberDim);
        _words = UiKit.Label("", 20);
        _words.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        text.AddChild(_name); text.AddChild(_words);
        _said.AddChild(text);
        _keys = UiKit.Label("", 12, UiKit.PhosphorDim);
        _keys.SetAnchorsPreset(Control.LayoutPreset.BottomRight);
        _keys.GrowHorizontal = Control.GrowDirection.Begin;
        _keys.OffsetRight = -48; _keys.OffsetTop = -34; _keys.OffsetBottom = -14;
        _bars.AddChild(_keys);
    }

    void Clicked(InputEvent e) { if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) Tank.Opening?.Next(); }

    public override void _Process(double delta)
    {
        var o = Tank.Opening;
        if (o == null) { Visible = false; QueueFree(); return; }
        Visible = o.Step < OpeningStep.Route;
        _sheet.Visible = o.Step == OpeningStep.Dispatch;
        _bars.Visible = o.Step == OpeningStep.Stations;
        bool printing = o.Step == OpeningStep.Dispatch && !o.Finished;
        Sfx.I?.Loop("printloop", printing ? 0.4f : 0f);
        bool blink = Time.GetTicksMsec() % 1000 < 640;
        if (o.Step == OpeningStep.Dispatch)
        {
            _print.Text = o.Printout;
            _print.VisibleCharacters = o.Finished ? -1 : (int)o.Letters;
            _go.Text = o.Finished && blink ? "[E] / [SPACE] / CLICK   CALL THE CREW TO BATTLE STATIONS >" : " ";
            return;
        }
        _glow.Modulate = AlertGlow.Edge(Tank.Alert);
        if (o.Now is not { } line) return;
        if (line.Who != _who) Face(line.Who);
        _name.Text = _face == null ? "" : NameOf(line.Who);
        _words.Text = line.Who == "" ? line.Text : $"\"{line.Text}\"";
        _words.AddThemeColorOverride("font_color", line.Who == "" ? UiKit.PhosphorDim : UiKit.Phosphor);
        _words.VisibleCharacters = o.Finished ? -1 : (int)o.Letters + 1;
        string next = !o.Finished ? "" : Settings.AutoProceed ? $"NEXT IN {Mathf.Max(0f, Settings.ReadDelay - o.Waited):0.0}" : blink ? "[E] / [SPACE] / CLICK  NEXT >" : "";
        _keys.Text = $"{next,-32}[ENTER] STRAIGHT TO THE MAP     [ESC] PAUSE";
    }

    CrewMember Crew(string id) => Tank.Crew.Find(c => c.Id == id);
    string NameOf(string id) => Crew(id)?.Name.ToUpper() ?? "";

    void Face(string id)
    {
        _who = id;
        if (_face != null) { _said.RemoveChild(_face); _face.QueueFree(); _face = null; }
        if (Crew(id) is not { } c) return;
        _face = new MoodPortrait(Tank.Sim, c, 128) { Voice = () => Tank.VoiceOf(c) };
        _said.AddChild(_face);
        _said.MoveChild(_face, 0);
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (!Visible || Tank.Opening is not { Step: < OpeningStep.Route } o || e is not InputEventKey { Pressed: true, Echo: false } k) return;
        if (k.PhysicalKeycode is Key.E or Key.Space or Key.Right) o.Next();
        else if (k.PhysicalKeycode is Key.Enter or Key.KpEnter) { if (o.Step == OpeningStep.Dispatch) o.Next(); else o.Skip(); }
        else return;
        GetViewport().SetInputAsHandled();
    }

    public override void _ExitTree() => Sfx.I?.Loop("printloop", 0f);
}
