using System.Collections.Generic;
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
    const float TallWall = 56f;

    public readonly Camera2D Node = new() { Zoom = Vector2.One * DefaultZoom };
    public float Zoom { get => Node.Zoom.X; set => Node.Zoom = Vector2.One * Mathf.Clamp(value, MinZoom, MaxZoom); }

    /// <summary>Deck 1 is framed on its bow, so that the forward screen and both main cannons stand clear of the panels.</summary>
    static readonly Dictionary<string, Vector2> Lean = new() { [TankLayout.DeckNames[0]] = new(40f, -34f) };

    /// <summary>How far the player has panned from the middle of the deck. Kept when the deck changes, so you stay over the same spot.</summary>
    Vector2 _pan, _middle, _half;
    bool _talk;

    /// <summary>Look at a deck. The zoom stays exactly as it was; `recentre` drops the player's pan.</summary>
    public void Frame(DeckGrid g, bool talk, bool recentre = false)
    {
        // the decks are not rectangles: measure what is really built, walls included
        var seen = new Rect2(Iso.ToScreen(new Vector2(g.Width / 2f, g.Height / 2f)), Vector2.Zero);
        for (int y = 0; y < g.Height; y++)
        for (int x = 0; x < g.Width; x++)
            if (g.At(x, y) != ' ') seen = seen.Expand(Iso.ToScreen(new Vector2(x, y)) + new Vector2(0, TankLayout.TallWall(g, new Vector2I(x, y)) ? -TallWall : 0f));
        _middle = seen.GetCenter() + Lean.GetValueOrDefault(g.Name) + new Vector2(0, 14); // the near side matters more than the tops of the far walls
        _half = seen.Size / 2f;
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

    /// <summary>The part of the deck the player can really see, in deck coordinates: the space the HUD panels leave free.</summary>
    public Rect2 Open(Vector2 viewport)
    {
        float ui = Settings.UiScale;
        Vector2 low = new Vector2(300f, 92f) * ui, high = viewport - new Vector2(316f, 172f) * ui;
        return new Rect2(Node.Position + (low - viewport / 2f) / Zoom, (high - low) / Zoom);
    }

    Vector2? _watch;
    /// <summary>Keep one spot of the deck in the middle until told otherwise (null = back to where the player was looking).</summary>
    public void LookAt(Vector2? spot) { _watch = spot; Place(); }

    /// <summary>The view centre may roam the deck but never leave it.</summary>
    void Place()
    {
        _pan = _pan.Clamp(-_half * 0.85f, _half * 0.85f);
        // 1/zoom: a fixed distance on screen, however close the camera is
        Node.Position = (_watch ?? _middle + _pan) + new Vector2(_talk ? TalkShift : 0f, 24f) / Zoom;
    }
}
