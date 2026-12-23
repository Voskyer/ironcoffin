using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>A trip outside, as it is seen in the cargo lock, room 3-D (v0.24, moved v0.25): the party walk to the cargo lift, stand on the plate, sink into the shaft, are gone
/// for a moment, and come up again. For show only: the clock stands, no dice, no stats, nothing saved. The rescue uses the two halves by themselves.</summary>
public sealed class Outing
{
    public enum Way { There, Back, Both }
    const float Walk = 1.5f, Climb = 0.5f, Stagger = 0.3f, Sink = 2.6f, Gone = 1.9f, Deep = 74f, Kerb = 25f;
    const float Boarded = Walk + Climb + 0.8f;
    /// <summary>Outline of the hole in the frame, in pixels of the picture (tools/make_lift.py cuts it).</summary>
    static readonly Vector2[] Hole = { new(15, 42), new(62, 17), new(100, 37), new(100, 48), new(64, 68) };
    public static readonly int Deck = Rooms.IndexOf(CargoLift.Door);
    /// <summary>The front cell of the lift, and from it: the middle of the plate, where people step up, and the door of the room they come in by.</summary>
    static readonly Vector2I Cell = RoomPlans.All[Deck - Rooms.First].Props.First(p => p.Value == "props/cargo_lift").Key;
    static readonly Vector2 Aboard = Cell + new Vector2(-0.5f, -0.55f), Foot = Cell + new Vector2(1.2f, 0.1f), Door = RoomPlans.All[Deck - Rooms.First].Exit;
    /// <summary>What the camera looks at, and where the caption goes.</summary>
    public static readonly Vector2 Middle = Cell - new Vector2(0.5f, 0.5f);
    static readonly Vector2[] Stand = { new(0.3f, 0.2f), new(-0.35f, 0.3f), new(-0.05f, -0.45f) };

    public readonly List<CrewMember> Party;
    readonly List<CrewMember> _shown;
    readonly Way _way;
    readonly System.Action _done;
    float _t;
    int _heard;

    public Outing(IEnumerable<CrewMember> party, Way way, System.Action done = null)
    {
        Party = party.ToList();
        // the real people keep their posts; these are the same bodies, walking for the picture
        _shown = Party.Select(c => new CrewMember { Id = c.Id, Name = c.Name, Body = c.Body, Uniform = c.Uniform, Color = c.Color, Deck = Deck }).ToList();
        _way = way; _done = done;
        _t = way == Way.Back ? Boarded + Sink + Gone * 0.5f : 0f;
        Pose(0f);
    }

    static float There => Boarded + Sink;
    float End => _way == Way.There ? There + 0.4f : There + Gone + Sink + Boarded;
    public bool Over => _t >= End;
    /// <summary>How far down the plate is: 0 = level with its frame, 1 = out of sight.</summary>
    public float Depth => _t < Boarded ? 0f : Mathf.SmoothStep(0f, 1f, _t < There + Gone ? (_t - Boarded) / Sink : 1f - (_t - There - Gone) / Sink);
    public string Caption => Depth >= 0.99f ? "OUTSIDE" : _t < There ? "GOING DOWN" : "COMING BACK UP";

    public void Tick(float dt, Audio.Sfx sfx)
    {
        _t += dt;
        Pose(dt);
        // the lever, the bump at the bottom, the winch again, the bump at the top
        float[] at = { Boarded, There, There + Gone, There + Gone + Sink };
        while (_heard < at.Length && _t >= at[_heard])
        {
            if (_heard % 2 == 0) sfx?.Play("servo", -4f, 0.5f); else sfx?.Play("thud", -10f, 1.3f);
            _heard++;
        }
    }

    public void Finish() { _t = End; _done?.Invoke(); }

    void Pose(float dt)
    {
        for (int i = 0; i < _shown.Count; i++)
        {
            bool back = _t > There + Gone + Sink;
            // walking off is walking on, played from the far end
            float t = (back ? There + Gone + Sink + Boarded - _t : _t) - i * Stagger;
            var spot = Aboard + Stand[i % Stand.Length];
            var at = t < Walk ? Door.Lerp(Foot, Mathf.Clamp(t / Walk, 0f, 1f)) : Foot.Lerp(spot, Mathf.Clamp((t - Walk) / Climb, 0f, 1f));
            float lift = Kerb * Mathf.Clamp((t - Walk) / Climb * 1.6f, 0f, 1f);
            bool moving = t > 0f && t < Walk + Climb;
            var c = _shown[i];
            var facing = moving ? Facings.FromGrid((back ? -1f : 1f) * (t < Walk ? Foot - Door : spot - Foot), c.Anim.Facing) : t <= 0f ? Facing.NW : i % 2 == 0 ? Facing.SE : Facing.SW;
            c.Pos = at;
            c.Anim.Tick(new CrewPose(moving ? CrewAction.Walk : CrewAction.Idle, facing, at, lift - Deep * Depth), Deck, dt);
        }
    }

    /// <summary>The lift with nobody on it: broken, or level and lit.</summary>
    public static string Picture(TankSim s) => s.Lift.Fixed ? "props/cargo_lift" : "props/cargo_lift_broken";

    /// <summary>The frame, the shaft and the plate at the depth it has reached. The plate only shows inside the hole.</summary>
    public void DrawLift(CanvasItem ci)
    {
        if (Depth <= 0f) { Art.Block(ci, Cell, "props/cargo_lift"); return; }
        Art.Block(ci, Cell, "props/cargo_lift_hole");
        var tex = Art.Tex("props/cargo_lift_plate");
        var corner = Iso.ToScreen(Cell) - new Vector2(tex.GetWidth() / 2f, tex.GetHeight() - 16);
        var down = new Vector2(0, Mathf.Round(Deep * Depth));
        var tint = Colors.White.Lerp(Colors.Black, Mathf.Min(1f, Depth * 1.35f));
        foreach (var piece in Geometry2D.IntersectPolygons(Hole, Hole.Select(p => p + down).ToArray()))
            if (piece.Length > 2) ci.DrawPolygon(piece.Select(p => p + corner).ToArray(), new[] { tint }, piece.Select(p => (p - down) / tex.GetSize()).ToArray(), tex);
    }

    /// <summary>The party, back to front, each cut off where the near edge of the frame hides them.</summary>
    public void DrawPeople(CanvasItem ci, List<(float, System.Action)> list)
    {
        float left = Iso.ToScreen(Cell).X - 64f, top = Iso.ToScreen(Cell).Y - 84f;
        foreach (var c in _shown)
        {
            if (Depth >= 0.99f) continue;
            var at = Iso.ToScreen(c.Anim.At);
            float x = at.X - left, rim = top + (x < 64f ? Mathf.Lerp(42f, 68f, (x - 15f) / 49f) : Mathf.Lerp(68f, 48f, (x - 64f) / 36f));
            int cut = Depth > 0f ? Mathf.Max(0, Mathf.RoundToInt(at.Y - c.Anim.Lift - rim)) : 0;
            float sum = c.Anim.At.X + c.Anim.At.Y;
            list.Add((c.Anim.Lift != 0f ? Cell.X + Cell.Y - 0.4f + sum * 0.001f : sum + 0.05f, () => CrewDraw.Draw(ci, c, false, 0f, Colors.White.Lerp(Colors.Black, Mathf.Max(0f, Depth * 1.3f - 0.3f)), cut)));
        }
    }
}

public partial class TankScene
{
    /// <summary>The party on the lift at this moment, else null. Cards wait for it.</summary>
    public Outing Outing { get; private set; }
    /// <summary>Trips are shown in the real game. The checks turn this on when that is what they check.</summary>
    public bool ShowTrips;
    bool _tripAsked;
    int _deckBefore;
    /// <summary>A card must not come up over people who are still on their way.</summary>
    public bool TripRunning => Outing != null || _tripAsked;

    void AskTrip() { if (ShowTrips || Paced) _tripAsked = true; }

    /// <summary>Two of the crew go when nobody in particular was asked for.</summary>
    IEnumerable<CrewMember> TripParty() => Mercy.MercyBook.Party(Sim).Select(id => Crew.First(c => c.Id == id));

    void StartTrip(IEnumerable<CrewMember> party, Outing.Way way, System.Action done = null)
    {
        if (!ShowTrips && !Paced) { done?.Invoke(); return; }
        _deckBefore = CurrentDeck;
        CloseSheets();
        if (CurrentDeck != Outing.Deck) SetDeck(Outing.Deck);
        View.LookAt(Iso.ToScreen(Outing.Middle + new Vector2(1f, 0f)));
        Outing = new Outing(party, way, done);
    }

    /// <summary>True while somebody is on the lift: the rest of the hull waits.</summary>
    bool TickTrip(float dt)
    {
        if (_tripAsked)
        {
            _tripAsked = false;
            if (!_boarding) StartTrip(TripParty(), Outing.Way.Both); // the rescue takes the lift when its card has been read
        }
        if (Outing == null) return false;
        Outing.Tick(dt, Sfx);
        if (Outing.Over) EndTrip();
        return true;
    }

    /// <summary>They are back, or the player has seen enough.</summary>
    public void EndTrip()
    {
        if (Outing is not { } trip) return;
        Outing = null;
        View.LookAt(null);
        SetDeck(_deckBefore);
        trip.Finish();
    }

    bool TripKey(InputEvent e)
    {
        if (!TripRunning) return false;
        if (e is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Enter or Key.KpEnter or Key.Space or Key.E } or InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) { EndTrip(); GetViewport()?.SetInputAsHandled(); }
        return true;
    }
}
