using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>The tank camera: close by default, never far enough out to make the tank an island in the dark, and the same zoom on every deck.
/// Only the wheel changes the zoom; switching decks, breakfast and the terminal never touch it.</summary>
public sealed class DeckCamera
{
    /// <summary>2:1 art shown at one and a half. MinZoom is the hard zoom-out cap: the deck always fills the space between the panels.</summary>
    public const float DefaultZoom = 1.5f, MinZoom = 1.25f, MaxZoom = 3f;
    /// <summary>Half the width of the breakfast conversation panel, in screen pixels: the table is framed to the left of it.</summary>
    const float TalkShift = 285f;

    public readonly Camera2D Node = new() { Zoom = Vector2.One * DefaultZoom };
    public float Zoom { get => Node.Zoom.X; set => Node.Zoom = Vector2.One * Mathf.Clamp(value, MinZoom, MaxZoom); }

    /// <summary>How far the player has panned from the middle of the deck. Kept when the deck changes, so you stay over the same spot.</summary>
    Vector2 _pan, _middle, _half;
    bool _talk;

    /// <summary>Look at a deck. The zoom stays exactly as it was; `recentre` drops the player's pan.</summary>
    public void Frame(DeckGrid g, bool talk, bool recentre = false)
    {
        _middle = Iso.ToScreen(new Vector2((g.Width - 1) / 2f, (g.Height - 1) / 2f)) + new Vector2(0, 10);
        _half = new Vector2(g.Width + g.Height, (g.Width + g.Height) / 2f) * 16f;
        if (recentre || talk != _talk) _pan = Vector2.Zero;
        _talk = talk;
        Place();
    }

    public void Pan(Vector2 direction, float dt)
    {
        if (direction == Vector2.Zero) return;
        _pan += direction * 420f * Settings.PanSpeed * dt / Zoom;
        Place();
    }

    /// <summary>One notch of the wheel: +1 in, -1 out.</summary>
    public void Step(int notch)
    {
        float k = 1f + 0.1f * Settings.ZoomSpeed;
        Zoom = notch > 0 ? Zoom * k : Zoom / k;
        Place();
    }

    /// <summary>The view centre may roam the deck but never leave it.</summary>
    void Place()
    {
        _pan = _pan.Clamp(-_half * 0.85f, _half * 0.85f);
        // 1/zoom: a fixed distance on screen, however close the camera is
        Node.Position = _middle + _pan + new Vector2(_talk ? TalkShift : 0f, 24f) / Zoom;
    }
}
