using Godot;

namespace IronCoffin.Core;

/// <summary>Draws a person from their animation sheets, or from their single approved sprite when a sheet does not exist yet.</summary>
public static class CrewDraw
{
    static readonly Color SelectRing = new(1f, 0.8f, 0.2f);

    /// <summary>One frame of a sleeper in a single bed.</summary>
    const int BunkFrame = 128;

    /// <summary>Has this person got real art for an action, or will the fallback be used?</summary>
    public static bool Animated(CrewMember c, CrewAction a, Facing f = Facing.SE) => CrewSheets.Find(c, a, f) != null;

    /// <summary>`cut` = how many rows above the feet are hidden behind something in front (the edge of the lift shaft).</summary>
    public static void Draw(CanvasItem ci, CrewMember c, bool selected, float anim, Color? tint = null, int cut = 0)
    {
        var a = c.Anim;
        var ground = Iso.ToScreen(a.At).Round();
        if (a.Action != CrewAction.Sleep && cut == 0)
        {
            var floor = ground - new Vector2(0, a.Seated ? 0 : a.Lift);
            if (!a.Seated) IsoDraw.DrawEllipse(ci, floor, 14f, 7f, new Color(0, 0, 0, 0.5f));
            if (selected) IsoDraw.DrawEllipseRing(ci, floor, 19f, 9.5f, SelectRing, 2.5f);
        }
        if (CrewSheets.Find(c, a.Action, a.Facing) is { } sheet) Sheet(ci, sheet, a, ground, c.Id.Length * 7 + c.Id[0], tint, cut);
        else Fallback(ci, c, ground, anim, tint);
        if (CrewSheets.Borrowed(c, a.Action, a.Facing)) Shell(ci, a, ground, tint);
    }

    /// <summary>The shell in the arms of somebody with no clip of their own. Loading, it slides forward into the breech and is gone.</summary>
    static void Shell(CanvasItem ci, CrewAnimator a, Vector2 ground, Color? tint)
    {
        float gone = a.Action == CrewAction.Load ? (a.Clock - 0.7f) / 0.6f : 0f;
        if (gone >= 1f) return;
        var ahead = Iso.ToScreen(a.Facing.Grid()) * (0.12f + 0.5f * Mathf.Max(0f, gone));
        bool left = a.Facing is Facing.SW or Facing.NE; // it lies across the body
        var tex = Art.Tex("items/shell_carried");
        ci.DrawSetTransform((ground + ahead - new Vector2(0, a.Facing.IsBack() ? 33 : 30)).Round(), 0f, new Vector2(left ? -1f : 1f, 1f));
        ci.DrawTexture(tex, -(tex.GetSize() / 2f).Round(), tint ?? Colors.White);
        ci.DrawSetTransform(Vector2.Zero);
    }

    static void Sheet(CanvasItem ci, SheetRef s, CrewAnimator a, Vector2 ground, int seed, Color? tint, int cut = 0)
    {
        int size = s.FrameSize;
        var pivot = s.Clip.Pivot(a.Facing);
        if (a.Action == CrewAction.Sleep) pivot.Y += size - BunkFrame; // somebody on top of a double bunk: the frame grows upwards
        // pivots are measured on the right-hand sheets; a left-hand sheet drawn for real (not flipped) has them on the other side
        if (s.Clip.Faced && !s.Mirrored && (a.Facing is Facing.SW or Facing.NW)) pivot.X = size - pivot.X;
        int rows = cut > 0 ? Mathf.Clamp((int)pivot.Y - cut, 0, size) : size;
        if (rows == 0) return;
        var src = new Rect2(a.Frame(s, seed) * size, 0, size, rows);
        ci.DrawSetTransform(ground - new Vector2(0, s.Clip.Faced ? a.Lift : 0f), 0f, new Vector2(s.Mirrored ? -1f : 1f, 1f));
        ci.DrawTextureRectRegion(s.Tex, new Rect2(-pivot, new Vector2(size, rows)), src, tint ?? Colors.White);
        if (s.Eye != null && a.Eye.A > 0f) ci.DrawTextureRectRegion(s.Eye, new Rect2(-pivot, new Vector2(size, rows)), src, a.Eye);
        ci.DrawSetTransform(Vector2.Zero);
    }

    /// <summary>The one-picture version of every action: a bobbing walk, head and shoulders above the seat, laid flat to sleep.</summary>
    static void Fallback(CanvasItem ci, CrewMember c, Vector2 ground, float anim, Color? tint)
    {
        var a = c.Anim;
        string sprite = Art.SpriteOf(c);
        if (a.Action == CrewAction.Sleep)
        {
            // At is the head cell; the sprite lies centred over both bunk cells
            Art.Lying(ci, a.At + new Vector2(0, 0.5f), sprite, false, a.Lift, new Color(0.8f, 0.8f, 0.85f));
            return;
        }
        float bob = a.Action == CrewAction.Walk ? 2.5f * Mathf.Abs(Mathf.Sin(anim * (c.IsSteward ? 7f : 12f))) : 0f;
        const int Hips = 45; // rows of the 64px sprite above the thighs
        int rows = a.Seated ? Hips : 64;
        float top = a.Seated ? -Hips + 2 : -59;
        ci.DrawSetTransform(ground - new Vector2(0, a.Lift + Mathf.Round(bob)), 0f, new Vector2(a.Facing.IsLeft() ? -1f : 1f, 1f));
        ci.DrawTextureRectRegion(Art.Tex(sprite), new Rect2(-32, top, 64, rows), new Rect2(0, 0, 64, rows), tint ?? Colors.White);
        ci.DrawSetTransform(Vector2.Zero);
    }
}
