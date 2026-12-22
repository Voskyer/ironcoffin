using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.UI;

namespace IronCoffin.Mercy;

/// <summary>The clock, the roll of who is still inside, what [E] does here, and the card the run opens on.</summary>
public partial class MercyHud : CanvasLayer
{
    public MercyScene Scene;
    TextureRect _glow;
    Label _timer, _prompt, _flash, _roll;
    Control _brief;

    public override void _Ready()
    {
        Layer = 24;
        var root = new UiRoot();
        AddChild(root);
        root.AddChild(_glow = UiKit.FullRect(AlertGlow.Vignette()));

        _timer = UiKit.Title("01:30", 48, UiKit.Alarm);
        _timer.AddThemeColorOverride("font_outline_color", CrtSkin.Ink);
        _timer.AddThemeConstantOverride("outline_size", 8);
        _timer.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        _timer.HorizontalAlignment = HorizontalAlignment.Center;
        _timer.OffsetLeft = -130; _timer.OffsetRight = 130; _timer.OffsetTop = 8; _timer.OffsetBottom = 78;
        root.AddChild(_timer);

        var orders = UiKit.Panel(UiKit.Amber);
        orders.Position = new Vector2(12, 12);
        orders.AddChild(UiKit.Label("INSIDE THE SMALL MERCY. HER CORE GOES AT 00:00.\nWASD/Arrows run  |  HOLD [E] to lift, cut, free, pick up\n[Enter] in OUR HATCH shuts it early  |  [Esc] pause", 13, UiKit.Amber));
        root.AddChild(orders);

        var roll = UiKit.Panel();
        roll.Position = new Vector2(12, 96);
        roll.AddChild(_roll = UiKit.Label("", 13));
        root.AddChild(roll);

        var bottom = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.End };
        bottom.SetAnchorsPreset(Control.LayoutPreset.CenterBottom);
        bottom.GrowHorizontal = Control.GrowDirection.Both;
        bottom.GrowVertical = Control.GrowDirection.Begin;
        bottom.OffsetLeft = -460; bottom.OffsetRight = 460; bottom.OffsetTop = -120; bottom.OffsetBottom = -16;
        root.AddChild(bottom);
        _flash = UiKit.Label("", 16, UiKit.Amber, outline: 4);
        _flash.HorizontalAlignment = HorizontalAlignment.Center;
        _flash.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        bottom.AddChild(_flash);
        _prompt = UiKit.Label("", 18, Colors.White, outline: 4);
        _prompt.HorizontalAlignment = HorizontalAlignment.Center;
        bottom.AddChild(_prompt);

        // the card it opens on: what this is and what to do, before the clock starts
        _brief = UiKit.FullRect(new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore });
        root.AddChild(_brief);
        var card = UiKit.Panel(UiKit.Alarm, 20);
        card.MouseFilter = Control.MouseFilterEnum.Ignore;
        _brief.AddChild(card);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 10);
        card.AddChild(v);
        v.AddChild(UiKit.Chevrons(8f, CrtSkin.Blood2));
        v.AddChild(UiKit.Title("STRIDER-VII // SMALL MERCY", 24, UiKit.Alarm));
        var text = UiKit.Label("She is lying on her side, and both her decks are one deck now. You are in through the stern hatch with two of your own.\n\n" +
                               "TOBIN HASK is trapped on this side. The other three, and the goat, are behind the LIFT DOOR in the middle. " +
                               "Your two start cutting it at once. It goes faster if you hold [E] beside it, and faster still if Hask is free to help.\n\n" +
                               "Then get them out through OUR HATCH. The captain has to be carried. You have 90 seconds. Nobody comes out by themselves: it depends on where you choose to stand.", 15, UiKit.Amber);
        text.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        text.CustomMinimumSize = new Vector2(660, 0);
        v.AddChild(text);
        v.AddChild(UiKit.Label("[E] / [ENTER] / CLICK   GO IN", 16, UiKit.Phosphor));
    }

    public override void _Process(double delta)
    {
        if (Scene?.Run is not { } r) return;
        _brief.Visible = !r.Started;
        int secs = Mathf.CeilToInt(r.TimeLeft);
        _timer.Text = $"{secs / 60:00}:{secs % 60:00}";
        _timer.AddThemeColorOverride("font_color", UiKit.Alarm.Lerp(new Color("cdbf9c"), Mathf.Clamp((10f - r.TimeLeft) / 3f, 0f, 1f))); // pale at the end, and it stays pale
        _glow.Modulate = AlertGlow.Edge(Scene.Glow);
        _prompt.Text = r.Started ? Scene.Prompt : "";
        _flash.Text = Scene.FlashFor > 0f ? Scene.Flash : "";
        _roll.Text = "SMALL MERCY, ROLL CALL\n" + string.Join("\n", r.Souls.Select(s => $"{s.Name,-18} {Word(r, s)}"))
                     + $"\n{"LIFT DOOR",-18} {(r.DoorOpen ? "THROUGH" : $"{r.Door / MercyRun.DoorWork * 100f:0}%")}";
    }

    static string Word(MercyRun r, Soul s) => s.State switch
    {
        SoulState.Out => "OUT", SoulState.Coming => "RUNNING", SoulState.Carried => "ON YOUR BACK", SoulState.AtDoor => "CUTTING",
        _ => r.Job(s.Id).Beyond && !r.DoorOpen ? "BEHIND THE DOOR" : "TRAPPED",
    };
}
