using Godot;
using IronCoffin.Audio;
using IronCoffin.Core;

namespace IronCoffin.UI;

/// <summary>In-game pause, on [Esc] in either phase. Stops the whole tree (the 90-second clock included) and offers
/// Resume, Save, Options, back to the main menu, and quit.</summary>
public partial class PauseMenu : CanvasLayer
{
    public Main Main;
    public OptionsPanel Options { get; private set; }
    public bool IsOpen => _root.Visible;
    public string Status => _status.Text;
    UiRoot _root;
    Control _card;
    Label _status;
    Button _save;

    public override void _Ready()
    {
        Layer = 60;
        ProcessMode = ProcessModeEnum.Always;
        _root = new UiRoot { Visible = false };
        AddChild(_root);
        var dim = UiKit.FullRect(new ColorRect { Color = new Color(0, 0, 0, 0.72f) });
        dim.MouseFilter = Control.MouseFilterEnum.Stop;
        _root.AddChild(dim);
        var centre = UiKit.FullRect(new CenterContainer());
        _root.AddChild(centre);
        var stack = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        centre.AddChild(stack);

        var card = UiKit.Panel(UiKit.AmberDim, 16);
        card.CustomMinimumSize = new Vector2(420, 0);
        _card = card;
        stack.AddChild(card);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 10);
        card.AddChild(v);
        var title = UiKit.Title("PAUSED", 24);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        v.AddChild(title);
        v.AddChild(UiKit.Chevrons(8f));
        v.AddChild(Key("[ESC] RESUME", Toggle));
        _save = Key("SAVE GAME", () => SaveNow());
        v.AddChild(_save);
        v.AddChild(Key("OPTIONS", () => ShowOptions(true)));
        v.AddChild(Key("MAIN MENU", () => App.I.GoTo(App.MenuScene)));
        v.AddChild(Key("QUIT TO DESKTOP", () => App.I.Quit()));
        _status = UiKit.Label("", 12, UiKit.PhosphorDim);
        _status.HorizontalAlignment = HorizontalAlignment.Center;
        _status.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _status.CustomMinimumSize = new Vector2(380, 34);
        v.AddChild(_status);

        Options = new OptionsPanel { Visible = false };
        Options.Closed += () => ShowOptions(false);
        stack.AddChild(Options);
    }

    static Button Key(string text, System.Action act)
    {
        var b = UiKit.Button(text, 16, heavy: true);
        b.CustomMinimumSize = new Vector2(0, 46);
        b.Pressed += act;
        return b;
    }

    void ShowOptions(bool on)
    {
        Options.Visible = on;
        _card.Visible = !on;
        if (on) Options.Refresh();
    }

    public void Toggle()
    {
        bool open = !IsOpen;
        _root.Visible = open;
        GetTree().Paused = open;
        ShowOptions(false);
        if (!open) return;
        Sfx.I?.StopLoops("printloop"); Sfx.I?.StopLoops(RadioVoices.Everything);
        bool tank = Main?.Tank != null && Main.State?.Phase == GamePhase.Tank;
        _save.Disabled = !tank || !Main.Tank.Cycle.CanSave;
        _status.Text = !tank ? "Nothing to save during the scramble. The run is saved at the start of each day aboard the hull."
            : _save.Disabled ? "Saving waits until the watch has resolved."
            : "The run is also saved automatically at the start of every day.";
    }

    public bool SaveNow()
    {
        if (Main?.Tank == null) return false;
        bool ok = SaveGame.Write(Main.Tank);
        _status.Text = ok ? $"SAVED TO TAPE: {Main.Tank.Sim.DayLabel}, {Main.Tank.Cycle.Phase.ToString().ToUpper()}." : SaveGame.LastError;
        Sfx.I?.Play(ok ? "print" : "denied", -8f);
        return ok;
    }

    public override void _Input(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Godot.Key.Escape }) return;
        if (IsOpen && Options.Visible) ShowOptions(false);
        else Toggle();
        GetViewport().SetInputAsHandled();
    }
}
