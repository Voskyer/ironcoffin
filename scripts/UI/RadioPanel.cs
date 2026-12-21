using System.Linq;
using Godot;
using IronCoffin.Audio;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>The Deck 1 comms console (planning, [T] or click the set). TUNER: sweep the band, hold a carrier until it locks.
/// DOSSIER: every transmission intercepted so far, kept across days. Static, carrier tone and garbled speech follow the dial.</summary>
public partial class RadioPanel : CanvasLayer
{
    public TankScene Tank;
    UiRoot _root;
    RadioDial _dial;
    Label _source, _speech, _status, _entry;
    Button _tunerTab, _dossierTab;
    Control _tuner, _dossier;
    VBoxContainer _list;
    int _listed = -1, _picked = -1;
    float _typed, _blip;
    string _lastLocked = "";

    RadioSet Radio => Tank.Radio;
    public bool ShowingDossier => _dossier.Visible;

    public override void _Ready()
    {
        Layer = 14;
        _root = new UiRoot { Visible = false };
        AddChild(_root);
        var panel = UiKit.Panel(UiKit.AmberDim, 12);
        panel.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        panel.OffsetLeft = -478; panel.OffsetRight = 478; panel.OffsetTop = 108;
        _root.AddChild(panel);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 8);
        panel.AddChild(v);

        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", 8);
        head.AddChild(UiKit.Title("RADIO / COMMS CONSOLE", 18));
        head.AddChild(UiKit.Spacer());
        _tunerTab = UiKit.Button("TUNER", 14);
        _dossierTab = UiKit.Button("DOSSIER", 14);
        var close = UiKit.Button("[T] CLOSE", 14);
        _tunerTab.Pressed += () => ShowDossier(false);
        _dossierTab.Pressed += () => ShowDossier(true);
        close.Pressed += () => Tank.ToggleRadio();
        foreach (var b in new[] { _tunerTab, _dossierTab, close }) { b.CustomMinimumSize = new Vector2(130, 34); head.AddChild(b); }
        v.AddChild(head);
        v.AddChild(UiKit.Chevrons(6f));

        // ---- tuner ----
        var tuner = new VBoxContainer();
        tuner.AddThemeConstantOverride("separation", 8);
        _tuner = tuner;
        _dial = new RadioDial { Radio = Radio };
        _dial.Tuned += TuneTo;
        tuner.AddChild(_dial);
        var speaker = UiKit.Card(UiKit.PhosphorDim, 10);
        speaker.CustomMinimumSize = new Vector2(0, 136);
        var sv = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _source = UiKit.Label("", 13, UiKit.Amber);
        _speech = UiKit.Label("", 15);
        _speech.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _speech.CustomMinimumSize = new Vector2(880, 0);
        sv.AddChild(_source); sv.AddChild(_speech);
        speaker.AddChild(sv);
        tuner.AddChild(speaker);
        _status = UiKit.Label("", 12, UiKit.PhosphorDim);
        tuner.AddChild(_status);
        v.AddChild(tuner);

        // ---- dossier ----
        var dossier = new HBoxContainer { Visible = false, CustomMinimumSize = new Vector2(0, 420) };
        dossier.AddThemeConstantOverride("separation", 10);
        _dossier = dossier;
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(330, 0), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _list = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _list.AddThemeConstantOverride("separation", 4);
        scroll.AddChild(_list);
        dossier.AddChild(scroll);
        var page = UiKit.Card(UiKit.PhosphorDim, 12);
        page.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _entry = UiKit.Label("", 14);
        _entry.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _entry.VerticalAlignment = VerticalAlignment.Top;
        _entry.CustomMinimumSize = new Vector2(540, 0);
        page.AddChild(_entry);
        dossier.AddChild(page);
        v.AddChild(dossier);
        ShowDossier(false);
    }

    public void ShowDossier(bool on)
    {
        _dossier.Visible = on;
        _tuner.Visible = !on;
        UiKit.Lit(_tunerTab, !on);
        UiKit.Lit(_dossierTab, on);
        if (on) { _listed = -1; if (_picked < 0) _picked = Radio.Log.Count - 1; }
    }

    void TuneTo(float mhz)
    {
        if (!Tank.Planning) return;
        float before = Radio.Frequency;
        if (!Radio.Tune(mhz)) { Tank.Hint = Radio.Refusal; return; }
        _blip -= Mathf.Abs(Radio.Frequency - before);
        if (_blip > 0f) return;
        _blip = 1.5f;
        Sfx.I?.Play("tune", -20f, 0.8f + (Radio.Frequency - RadioSet.Min) / 100f);
    }

    public override void _Process(double delta)
    {
        bool show = Tank.Planning && Tank.RadioOpen;
        if (_root.Visible && !show) Sfx.I?.StopLoops("static", "carrier", "garble");
        _root.Visible = show;
        if (!show) return;
        float dt = (float)delta;
        if (!ShowingDossier)
        {
            float dir = Axis(Key.D, Key.Right) - Axis(Key.A, Key.Left);
            if (dir != 0f) TuneTo(Radio.Frequency + dir * (Input.IsPhysicalKeyPressed(Key.Shift) ? 0.6f : 5f) * dt);
        }
        if (Radio.Tick(dt) is { } hit)
        {
            Sfx.I?.Play("lock", -6f);
            _picked = Radio.Log.Count - 1;
            Tank.Hint = $"INTERCEPT FILED: {hit.Tx.Source}, {hit.Freq:0.0} MHz.";
        }
        Speak(dt);
        _dossierTab.Text = $"DOSSIER ({Radio.Log.Count})";
        _status.Text = !Radio.Powered ? Radio.Refusal
            : $"EMISSION TODAY: noise +{Radio.NoiseToday:0.#}  heat +{Radio.HeatToday:0.#}  (sweeping and locking are loud; capped at +{RadioSet.NoiseCap:0})     " +
              (Radio.Manned ? "OPERATOR AT THE SET: weak carriers will hold" : "NO OPERATOR: weak carriers will not hold");
        _status.AddThemeColorOverride("font_color", Radio.Powered ? UiKit.PhosphorDim : UiKit.Alarm);
        if (ShowingDossier) Dossier();
    }

    static float Axis(Key a, Key b) => Input.IsPhysicalKeyPressed(a) || Input.IsPhysicalKeyPressed(b) ? 1f : 0f;

    /// <summary>Speaker text and the three loops (static, carrier, garbled voice) for the current dial position.</summary>
    void Speak(float dt)
    {
        var (tx, s) = Radio.Best();
        bool locked = Radio.LockProgress >= 1f && tx != null;
        var sfx = Sfx.I;
        if (ShowingDossier || !Radio.Powered) sfx?.StopLoops("static", "carrier", "garble");
        else
        {
            sfx?.Loop("static", 0.05f + 0.4f * (1f - s));
            sfx?.Loop("carrier", s * (locked ? 0.07f : 0.22f), 0.85f + s * 0.3f);
            sfx?.Loop("garble", locked && tx.Kind is "voice" or "distress" or "numbers" or "command" ? 0.3f : 0f, tx?.Kind == "numbers" ? 0.8f : 1f);
        }
        if (!Radio.Powered) { _source.Text = "SET DARK"; _speech.Text = "No power to the receiver."; return; }
        if (tx == null || s < 0.08f)
        {
            _source.Text = "STATIC";
            _speech.Text = RadioSet.Garble(new string('-', 96), 0.35f, (int)(Time.GetTicksMsec() / 110));
            _speech.AddThemeColorOverride("font_color", UiKit.PhosphorDim);
            _lastLocked = "";
            return;
        }
        string text = Radio.Fill(tx.Text);
        if (locked)
        {
            if (_lastLocked != tx.Id) { _lastLocked = tx.Id; _typed = 0f; }
            _typed = Mathf.Min(text.Length, _typed + dt * 55f);
            _source.Text = $"{tx.Source}  //  {tx.Freq:0.0} MHz  //  LOCKED";
            _speech.Text = text[..(int)_typed];
            _speech.AddThemeColorOverride("font_color", UiKit.Phosphor);
            return;
        }
        _lastLocked = "";
        _source.Text = s >= 0.45f ? $"CARRIER: {tx.Source}" : "CARRIER: ?";
        _speech.Text = RadioSet.Garble(text, s * 0.55f, (int)(Time.GetTicksMsec() / 140));
        _speech.AddThemeColorOverride("font_color", UiKit.PhosphorDim);
    }

    void Dossier()
    {
        if (_listed != Radio.Log.Count)
        {
            _listed = Radio.Log.Count;
            foreach (var c in _list.GetChildren()) c.QueueFree();
            for (int i = Radio.Log.Count - 1; i >= 0; i--)
            {
                var hit = Radio.Log[i];
                int index = i;
                var b = UiKit.Button($"DAY {hit.Day}  {hit.Freq:000.0}  {hit.Tx.Source}", 12);
                b.Alignment = HorizontalAlignment.Left;
                b.ClipText = true;
                b.SetMeta("index", index);
                b.Pressed += () => _picked = index;
                _list.AddChild(b);
            }
            if (Radio.Log.Count == 0) _list.AddChild(UiKit.Label("Nothing intercepted yet.\nSweep the band on the TUNER.", 12, UiKit.PhosphorDim));
        }
        foreach (var child in _list.GetChildren().OfType<Button>()) UiKit.Lit(child, child.GetMeta("index").AsInt32() == _picked);
        if (_picked < 0 || _picked >= Radio.Log.Count) { _entry.Text = ""; return; }
        var e = Radio.Log[_picked];
        _entry.Text = $"{Radio.Fill(e.Tx.Title).ToUpper()}\n{e.Tx.Source}  //  {e.Freq:0.0} MHz  //  FIRST HEARD DAY {e.Day}\n\n" +
                      $"\"{Radio.Fill(e.Tx.Text)}\"\n\nNOTE: {Radio.Fill(e.Tx.Clue)}";
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (!_root.Visible || e is not InputEventKey { Pressed: true, Echo: false } k) return;
        if (k.PhysicalKeycode == Key.T) Tank.ToggleRadio();
        else if (k.PhysicalKeycode == Key.Tab) ShowDossier(!ShowingDossier);
        else return;
        GetViewport().SetInputAsHandled();
    }

    public override void _ExitTree() => Sfx.I?.StopLoops("static", "carrier", "garble");
}
