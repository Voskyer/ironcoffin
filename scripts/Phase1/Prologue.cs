using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase1;

public sealed record PrologueLine(string Who, string Text);
public sealed record PrologueCast(string Who, Vector2I At, Facing Face, CrewAction Act);

/// <summary>One scene of the cold open: where, who is standing there, what is said.</summary>
public sealed class PrologueBeat
{
    public string Id, Header;
    public Vector2 Focus;
    /// <summary>Everybody is where the scramble will find them (pods, benches), not where the cast list puts them.</summary>
    public bool Asleep, Alarm;
    /// <summary>Whoever starts the scramble in a pod is seen asleep in it, though the scene has a cast of its own.</summary>
    public bool Sleepers;
    /// <summary>Whose picture hangs beside the scene: a crew id, "commander", or "".</summary>
    public string Portrait;
    public List<PrologueCast> Cast = new();
    public List<PrologueLine> Lines = new();
}

/// <summary>Reads res://data/prologue/. Every word of the opening is written there.</summary>
public static class PrologueData
{
    public const string Dir = "res://data/prologue/", Commander = "commander";
    public static readonly List<string> Errors = new();
    static List<PrologueBeat> _beats;
    public static List<PrologueBeat> Beats => _beats ??= DataFile.List(Dir, "beats", Errors).Select(b => Read(b.entry)).ToList();

    static PrologueBeat Read(Godot.Collections.Dictionary d) => new()
    {
        Id = Sv.S(d, "id"), Header = Sv.S(d, "header"), Focus = Cell(d, "focus"), Asleep = Sv.B(d, "asleep"), Alarm = Sv.B(d, "alarm"), Sleepers = Sv.B(d, "sleepers"), Portrait = Sv.S(d, "portrait"),
        Lines = DataFile.Objects(d, "lines").Select(l => new PrologueLine(Sv.S(l, "who"), Sv.S(l, "text"))).ToList(),
        Cast = DataFile.Objects(d, "cast").Select(c => new PrologueCast(Sv.S(c, "who"), Cell(c, "at"),
            System.Enum.TryParse<Facing>(Sv.S(c, "face"), true, out var f) ? f : Facing.SE,
            Sv.S(c, "act") switch { "work" => CrewAction.OperateStation, "drink" => CrewAction.EatDrink, "sim" => CrewAction.Simulate, _ => CrewAction.Idle })).ToList(),
    };

    static Vector2I Cell(Godot.Collections.Dictionary d, string key) =>
        d.ContainsKey(key) && d[key].AsGodotArray() is { Count: 2 } a ? new Vector2I(a[0].AsInt32(), a[1].AsInt32()) : Vector2I.Zero;
}

/// <summary>The cold open: ten years of nothing, shown in a handful of scenes on the ship deck before the alarm. While it runs the
/// 90-second clock does not move and nothing can be picked up. A click or a key goes on, one line at a
/// time; Auto-Proceed (Settings, [A]) does it hands-free; [Enter] skips it all. When it ends everybody is
/// exactly where a run without it would have put them.</summary>
public sealed class Prologue
{
    /// <summary>Letters typed a second, and how long each scene takes to come up out of the dark.</summary>
    public const float Typing = 42f, Fade = 0.5f;

    readonly GameState _state;
    readonly Dictionary<string, PrologueCast> _cast = new();
    float _t, _line;

    public int Index { get; private set; }
    public PrologueBeat Beat => PrologueData.Beats[Index];
    public bool Done { get; private set; }
    /// <summary>How many of the scene's lines are on screen, and how far the newest has been typed (0-1).</summary>
    public int Shown { get; private set; } = 1;
    public float Typed => Mathf.Clamp(_line / TypeTime, 0f, 1f);
    float TypeTime => Mathf.Max(0.4f, Beat.Lines[Shown - 1].Text.Length / Typing);
    /// <summary>With Auto-Proceed on: how much of the reading time after the newest line has gone (0-1).</summary>
    public float Waited => Mathf.Clamp((_line - TypeTime) / Settings.ReadDelay, 0f, 1f);
    /// <summary>1 = black, 0 = clear: each scene fades up, which also hides people changing places.</summary>
    public float Veil => Mathf.Clamp(1f - _t / Fade, 0f, 1f);
    /// <summary>People stand where the scene puts them (false while they are shown asleep, as the scramble draws them).</summary>
    public bool Staged => !Beat.Asleep;

    public Prologue(GameState state) { _state = state; Stage(0); }

    /// <summary>Lines type themselves; the next one waits for the player, or for the reading time when Auto-Proceed is on.</summary>
    public void Tick(float dt)
    {
        if (Done) return;
        _t += dt;
        _line += dt;
        if (Settings.AutoProceed && Typed >= 1f && Waited >= 1f) Step();
    }

    /// <summary>A key or a click: finish the line that is being typed, else go on to the next line, else to the next scene.</summary>
    public void Advance()
    {
        if (Done) return;
        if (Typed < 1f) _line = TypeTime; else Step();
    }

    void Step()
    {
        if (Shown >= Beat.Lines.Count) { Next(); return; }
        Shown++;
        _line = 0f;
    }

    public void Skip() { if (!Done) Finish(); }

    void Next() { if (Index + 1 >= PrologueData.Beats.Count) Finish(); else Stage(Index + 1); }

    void Stage(int index)
    {
        Index = index;
        _t = _line = 0f;
        Shown = 1;
        _cast.Clear();
        foreach (var c in Beat.Cast) _cast[c.Who] = c;
        if (Beat.Asleep) { Home(); return; }
        foreach (var c in Everyone())
            if (_cast.TryGetValue(Key(c), out var mark)) { c.PlaceAt(0, mark.At); c.Facing = mark.Face; }
    }

    void Finish() { Home(); Done = true; }

    /// <summary>Everybody back to where the scramble starts.</summary>
    void Home()
    {
        _state.Commander.PlaceAt(0, ShipLayout.CommanderSpawn);
        foreach (var c in _state.Crew) c.PlaceAt(0, ShipLayout.CrewSpawn(c.Id));
    }

    IEnumerable<CrewMember> Everyone() => _state.Crew.Prepend(_state.Commander);
    string Key(CrewMember c) => c == _state.Commander ? PrologueData.Commander : c.Id;

    /// <summary>Not in this scene, so not drawn.</summary>
    public bool Hidden(CrewMember c) => !Done && Staged && !_cast.ContainsKey(Key(c));

    /// <summary>Whose picture hangs beside the scene, or null.</summary>
    public CrewMember Pictured => Everyone().FirstOrDefault(c => Key(c) == Beat.Portrait);

    public CrewPose Pose(CrewMember c) => Staged && _cast.TryGetValue(Key(c), out var mark)
        ? new CrewPose(mark.Act, mark.Face, c.Pos, mark.Act == CrewAction.Simulate ? Phase2.SimBay.SeatHeight : 0f) : new CrewPose(CrewAction.Idle, c.Facing, c.Pos);

    /// <summary>The name shown in front of a line: a crew id, "commander", or anything else as written (ORTHO).</summary>
    public string Speaker(string who) => who == PrologueData.Commander ? _state.Commander.Name.ToUpper()
        : _state.Crew.FirstOrDefault(c => c.Id == who) is { } c ? c.Name.ToUpper() : who;
}
