using System;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.UI;

/// <summary>The step between NEW RUN and the ship: which Hale is it? Two portraits, one lit, BEGIN. The last choice is lit when it opens;
/// the first time that is MALE, so Enter alone is enough.</summary>
public partial class CommanderPanel : PanelContainer
{
    public event Action<bool> Chosen;
    public event Action Closed;
    public bool Female { get; private set; }
    public Button MaleKey { get; private set; }
    public Button FemaleKey { get; private set; }
    public Button BeginKey { get; private set; }

    readonly TextureRect[] _faces = new TextureRect[2];

    public override void _Ready()
    {
        AddThemeStyleboxOverride("panel", CrtSkin.Frame(UiKit.PhosphorDim, 22));
        MouseFilter = MouseFilterEnum.Stop;
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 14);
        AddChild(v);
        v.AddChild(UiKit.Title("WHO IS COMMANDER HALE?", 24, UiKit.Amber));
        v.AddChild(UiKit.Label("Only the look changes. The story, the crew and the choices are the same.", 14, UiKit.PhosphorDim));
        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        row.AddThemeConstantOverride("separation", 28);
        v.AddChild(row);
        MaleKey = Card(row, 0, "[1]  MALE");
        FemaleKey = Card(row, 1, "[2]  FEMALE");
        v.AddChild(UiKit.Chevrons(8f));
        var keys = new HBoxContainer();
        keys.AddThemeConstantOverride("separation", 14);
        v.AddChild(keys);
        var back = UiKit.Button("[ESC]  BACK", 16);
        back.CustomMinimumSize = new Vector2(180, 50);
        back.Pressed += () => Closed?.Invoke();
        keys.AddChild(back);
        BeginKey = UiKit.HardKey("[ENTER]  BEGIN", CrtSkin.Crt3, 20);
        BeginKey.CustomMinimumSize = new Vector2(0, 50);
        BeginKey.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        BeginKey.Pressed += Begin;
        keys.AddChild(BeginKey);
        Pick(Settings.FemaleHale);
    }

    Button Card(Container into, int i, string text)
    {
        bool female = i == 1;
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 8);
        into.AddChild(col);
        var frame = UiKit.Card(CrtSkin.Steel4, 6);
        col.AddChild(frame);
        _faces[i] = new TextureRect
        {
            Texture = Art.Tex(Art.PortraitOf(CrewRoster.Commander(female))), CustomMinimumSize = new Vector2(256, 256), StretchMode = TextureRect.StretchModeEnum.Scale,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, TextureFilter = TextureFilterEnum.Nearest, MouseFilter = MouseFilterEnum.Stop, MouseDefaultCursorShape = CursorShape.PointingHand,
        };
        _faces[i].GuiInput += e => { if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } m) { Pick(female); if (m.DoubleClick) Begin(); } };
        frame.AddChild(_faces[i]);
        var key = UiKit.Button(text, 18, heavy: true);
        key.CustomMinimumSize = new Vector2(0, 46);
        key.Pressed += () => Pick(female);
        col.AddChild(key);
        return key;
    }

    /// <summary>Light one of the two. Nothing is decided until BEGIN.</summary>
    public void Pick(bool female)
    {
        Female = female;
        UiKit.Lit(MaleKey, !female, UiKit.Phosphor);
        UiKit.Lit(FemaleKey, female, UiKit.Phosphor);
        for (int i = 0; i < 2; i++) _faces[i].Modulate = i == 1 == female ? Colors.White : new Color(0.42f, 0.46f, 0.46f);
    }

    public void Begin()
    {
        Settings.FemaleHale = Female;
        Settings.Save();
        Chosen?.Invoke(Female);
    }

    /// <summary>The keys, while the panel is up. True if this was one of them.</summary>
    public bool Key(Key k)
    {
        switch (k)
        {
            case Godot.Key.Key1 or Godot.Key.Left or Godot.Key.A: Pick(false); return true;
            case Godot.Key.Key2 or Godot.Key.Right or Godot.Key.D: Pick(true); return true;
            case Godot.Key.Enter or Godot.Key.KpEnter: Begin(); return true;
            case Godot.Key.Escape: Closed?.Invoke(); return true;
        }
        return false;
    }
}
