using System.Linq;
using Godot;
using IronCoffin.Audio;
using IronCoffin.Phase2;

namespace IronCoffin.UI;

/// <summary>The Deck 1 comms console (planning, [T] or click the set). TUNER: sweep the band, hold a carrier until it locks.
/// DOSSIER: every transmission intercepted so far, kept across days. CODEX ([K]): the hull, the five Titan tiers and ORTHO. Static, carrier tone and garbled speech follow the dial.</summary>
public partial class RadioPanel : CanvasLayer
{
    public TankScene Tank;
    UiRoot _root;
    RadioDial _dial;
    Label _title, _source, _speech, _status, _entry;
    Button _tunerTab, _dossierTab, _codexTab;
    int _mode = -1; // 0 tuner, 1 dossier, 2 codex
    Control _tuner, _dossier;
    VBoxContainer _list;
    int _listed = -1, _picked = -1;
    float _typed, _blip;
    string _lastLocked = "";

    RadioSet Radio => Tank.Radio;
    public bool ShowingDossier => _mode == 1;
    public bool ShowingCodex => _mode == 2;
    int Wanted => Tank.ShowCodex ? 2 : Tank.ShowDossier ? 1 : 0;
    /// <summary>The page on show in the dossier or the codex (for the tests).</summary>
    public string PageText => _entry.Text;

    public override void _Ready()
    {
        Layer = 14;
        _root = new UiRoot { Visible = false };
        AddChild(_root);
        var panel = UiKit.Panel(UiKit.AmberDim, 12);
        panel.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        panel.OffsetLeft = -478; panel.OffsetRight = 478; panel.OffsetTop = 108;
        _root.AddSheet(panel);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 8);
        panel.AddChild(v);

        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", 8);
        head.AddChild(_title = UiKit.Title("COMMS LOG / DOSSIER", 18));
        head.AddChild(UiKit.Spacer());
        _tunerTab = UiKit.Button("TUNER", 14);
        _dossierTab = UiKit.Button("DOSSIER [L]", 14);
        var close = UiKit.Button("[T] CLOSE", 14);
        _codexTab = UiKit.Button("CODEX [K]", 14);
        _tunerTab.Pressed += () => Tank.ShowDossier = Tank.ShowCodex = false;
        _dossierTab.Pressed += () => { Tank.ShowDossier = true; Tank.ShowCodex = false; };
        _codexTab.Pressed += () => Tank.ShowCodex = true;
        close.Pressed += () => Tank.ToggleRadio();
        foreach (var b in new[] { _tunerTab, _dossierTab, _codexTab, close }) { b.CustomMinimumSize = new Vector2(128, 34); head.AddChild(b); }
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
        var reader = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        reader.AddChild(_entry);
        page.AddChild(reader);
        dossier.AddChild(page);
        v.AddChild(dossier);
        Show(0);
    }

    void Show(int mode)
    {
        _mode = mode;
        _title.Text = mode switch { 1 => "COMMS LOG / DOSSIER", 2 => "CODEX", _ => "RADIO / COMMS" };
        _dossier.Visible = mode > 0;
        _tuner.Visible = mode == 0;
        UiKit.Lit(_tunerTab, mode == 0);
        UiKit.Lit(_dossierTab, mode == 1);
        UiKit.Lit(_codexTab, mode == 2);
        _listed = -1; _picked = -1;
    }

    void TuneTo(float mhz)
    {
        if (!Tank.AtInstruments) return;
        float before = Radio.Frequency;
        if (!Radio.Tune(mhz)) { Tank.Hint = Radio.Refusal; return; }
        _blip -= Mathf.Abs(Radio.Frequency - before);
        if (_blip > 0f) return;
        _blip = 1.5f;
        Sfx.I?.Play("tune", -20f, 0.8f + (Radio.Frequency - RadioSet.Min) / 100f);
    }

    public override void _Process(double delta)
    {
        bool show = Tank.AtInstruments && Tank.RadioOpen;
        if (_root.Visible && !show) Sfx.I?.StopLoops(RadioVoices.Everything);
        _root.Visible = show;
        if (!show) return;
        if (Wanted != _mode) Show(Wanted);
        float dt = (float)delta;
        if (_mode == 0)
        {
            float dir = Axis(Key.D, Key.Right) - Axis(Key.A, Key.Left);
            if (dir != 0f) TuneTo(Radio.Frequency + dir * (Input.IsPhysicalKeyPressed(Key.Shift) ? 0.6f : 5f) * dt);
        }
        if (Radio.Tick(dt) is { } hit)
        {
            Sfx.I?.Play("lock", -6f);
            Tank.Hint = $"INTERCEPT FILED: {Radio.Fill(hit.Tx, hit.Tx.Source)}, {hit.Freq:0.0} MHz.";
        }
        Speak(dt);
        _dossierTab.Text = $"DOSSIER [L] ({Tank.Sim.Story.Dossier.Count})";
        _status.Text = !Radio.Powered ? Radio.Refusal
            : $"EMISSION TODAY: noise +{Radio.NoiseToday:0.#}  heat +{Radio.HeatToday:0.#}  (sweeping and locking are loud; capped at +{RadioSet.NoiseCap:0})     " +
              (Radio.Manned ? "OPERATOR AT THE SET: weak carriers will hold" : "NO OPERATOR: weak carriers will not hold");
        _status.AddThemeColorOverride("font_color", Radio.Powered ? UiKit.PhosphorDim : UiKit.Alarm);
        if (_mode > 0) Dossier();
    }

    static float Axis(Key a, Key b) => Input.IsPhysicalKeyPressed(a) || Input.IsPhysicalKeyPressed(b) ? 1f : 0f;

    /// <summary>Speaker text and the three loops (static, carrier, garbled voice) for the current dial position.</summary>
    void Speak(float dt)
    {
        var (tx, s) = Radio.Best();
        bool locked = Radio.LockProgress >= 1f && tx != null;
        var sfx = Sfx.I;
        if (_mode > 0 || !Radio.Powered) sfx?.StopLoops(RadioVoices.Everything);
        else
        {
            sfx?.Loop("static", RadioVoices.Static(s));
            sfx?.Loop("carrier", RadioVoices.Carrier(s, locked), 0.85f + s * 0.3f);
            foreach (string name in RadioVoices.Names) sfx?.Loop("rx_" + name, tx?.Sound == name ? RadioVoices.Voice(s, locked) : 0f, RadioVoices.Pitch(s, locked));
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
        string text = Radio.Fill(tx, tx.Text);
        if (locked)
        {
            if (_lastLocked != tx.Id) { _lastLocked = tx.Id; _typed = 0f; }
            _typed = Mathf.Min(text.Length, _typed + dt * 55f);
            _source.Text = $"{Radio.Fill(tx, tx.Source)}  //  {tx.Freq:0.0} MHz  //  LOCKED";
            _speech.Text = text[..(int)_typed];
            _speech.AddThemeColorOverride("font_color", UiKit.Phosphor);
            return;
        }
        _lastLocked = "";
        _source.Text = s >= 0.45f ? $"CARRIER: {Radio.Fill(tx, tx.Source)}" : "CARRIER: ?";
        _speech.Text = RadioSet.Garble(text, s * 0.55f, (int)(Time.GetTicksMsec() / 140));
        _speech.AddThemeColorOverride("font_color", UiKit.PhosphorDim);
    }

    /// <summary>Every page filed so far, newest first: orders, intercepts, sightings, the hatch, outcomes.</summary>
    void Dossier()
    {
        bool codex = ShowingCodex; // the codex reads top to bottom; the dossier newest first
        var pages = codex ? Lore.Open(Tank.Sim) : Tank.Sim.Story.Dossier;
        if (_listed != pages.Count)
        {
            if (_listed >= 0 || _picked < 0) _picked = codex ? 0 : pages.Count - 1;
            _listed = pages.Count;
            foreach (var c in _list.GetChildren()) c.QueueFree();
            foreach (int i in codex ? Enumerable.Range(0, pages.Count) : Enumerable.Range(0, pages.Count).Reverse())
            {
                int index = i;
                var b = UiKit.Button(codex ? pages[i].Title : $"D{pages[i].Day} {pages[i].Kind}  {pages[i].Title}", 12);
                b.Alignment = HorizontalAlignment.Left;
                b.ClipText = true;
                b.CustomMinimumSize = new Vector2(310, 0);
                b.SetMeta("index", index);
                b.Pressed += () => _picked = index;
                _list.AddChild(b);
            }
            if (pages.Count == 0) _list.AddChild(UiKit.Label("Nothing filed yet.\nTune the radio, raise the periscope,\nanswer an order.", 12, UiKit.PhosphorDim));
        }
        foreach (var child in _list.GetChildren().OfType<Button>()) UiKit.Lit(child, child.GetMeta("index").AsInt32() == _picked);
        _entry.Text = _picked < 0 || _picked >= pages.Count ? "" : Page(pages[_picked]);
    }

    /// <summary>A.E.G.I.S.'s version first, then what was actually heard or seen.</summary>
    public static string Page(Record r)
    {
        if (r.Kind == "CODEX") return $"{r.Title.ToUpper()}\n{r.Source}\n\n{r.Text}" + (r.Note != "" ? $"\n\nNOTE: {r.Note}" : "");
        string what = r.Kind switch { "SCOPE" or "HATCH" => "WHAT YOU SAW", "RADIO" => "WHAT YOU HEARD", "ORDER" => "THE ORDER", _ => "RECORD" };
        return $"{r.Title.ToUpper()}\n{r.Source}  //  DAY {r.Day}\n\n" + (r.Claim != "" ? $"A.E.G.I.S. SAYS:\n{r.Claim}\n\n" : "") + $"{what}:\n{r.Text}" + (r.Note != "" ? $"\n\nNOTE: {r.Note}" : "");
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (!_root.Visible || e is not InputEventKey { Pressed: true, Echo: false } k) return;
        if (k.PhysicalKeycode == Key.T) Tank.ToggleRadio();
        else if (k.PhysicalKeycode == Key.L) { Tank.ShowDossier = !ShowingDossier; Tank.ShowCodex = false; }
        else if (k.PhysicalKeycode == Key.K) Tank.ShowCodex = !ShowingCodex;
        else return;
        GetViewport().SetInputAsHandled();
    }

    public override void _ExitTree() => Sfx.I?.StopLoops(RadioVoices.Everything);
}
