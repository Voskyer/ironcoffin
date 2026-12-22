using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>What the player can see of the Stewards, from sealed bay to hostile machine, checked through the real tank scene.</summary>
public static class StewardAnimTests
{
    const float Dt = 1f / 30f;
    static readonly string[] Two = { "steward1", "steward2" };
    static readonly CrewAction[] States = { CrewAction.Dormant, CrewAction.Boot, CrewAction.Idle, CrewAction.Walk, CrewAction.OperateStation, CrewAction.Menace };

    /// <summary>No scene needed.</summary>
    public static void Pure()
    {
        var gaps = string.Join(" ", from id in Two from x in States from f in Facings.All
            where CrewSheets.Find(id, x, f) is not { Mirrored: false } s || s.FrameSize != 96 || s.Clip.Loop.Concat(s.Clip.Intro).Any(n => n >= s.Frames) select $"{id}:{x}/{f}");
        Check("stewards: both have their own drawn sheet (never a mirror) for every state in every facing", gaps == "", gaps);
        bool Eyed(string id, CrewAction x, Facing f) => CrewSheets.Find(id, x, f)?.Eye is { } e && e.GetSize() == CrewSheets.Find(id, x, f)?.Tex.GetSize();
        Check("stewards: every front view has an eye the game can tint, no back view does", Two.All(id => States.All(x => Facings.All.All(f =>
            Eyed(id, x, f) == (!f.IsBack() || x is CrewAction.Dormant or CrewAction.Boot)))));
        Check("stewards: CANTOR and WARDEN are two different machines", Art.SpriteOf(CrewRoster.Stewards()[0]) != Art.SpriteOf(CrewRoster.Stewards()[1])
            && CrewRoster.Stewards().All(s => Art.Exists(Art.SpriteOf(s)) && Art.Exists(Art.PortraitOf(s)) && Art.Exists($"people/{s.Id}/dust")));

        var a = new CrewAnimator();
        void Tick(CrewAction x, int deck = 2) => a.Tick(new CrewPose(x, Facing.SW, Vector2.One), deck, Dt);
        Tick(CrewAction.Dormant);
        var sheet = CrewSheets.Find(Two[0], CrewAction.Dormant, Facing.SW).Value;
        Check("stewards: first seen already folded up, not folding", a.Action == CrewAction.Dormant && a.Frame(sheet) == 7);
        Tick(CrewAction.Idle);
        int first = a.Frame(CrewSheets.Find(Two[0], CrewAction.Boot, Facing.SW).Value);
        int ticks = 1;
        while (a.Action == CrewAction.Boot && ticks < 300) { Tick(CrewAction.Idle); ticks++; }
        Check("stewards: DORMANT -> BOOT -> IDLE, standing up over a couple of seconds", first == 7 && a.Action == CrewAction.Idle && ticks * Dt is > 2f and < 4f, $"{ticks * Dt:0.0}s");
        Tick(CrewAction.Dormant);
        Check("stewards: a flat battery folds it back down from standing", a.Action == CrewAction.Dormant && a.Clock == 0f && a.Frame(sheet) == 0);
        Tick(CrewAction.Walk);
        Check("stewards: an order to walk is not held up by the boot", a.Action != CrewAction.Boot);

        var loot = Items.All.Values.Where(i => !Art.Exists(i.Sprite)).Select(i => i.Id).ToList();
        Check("phase 1: every pickup has its own art", loot.Count == 0, string.Join(",", loot));
        Check("phase 1: bigger loot is drawn bigger", Items.All.Values.GroupBy(i => i.Size).OrderBy(g => g.Key)
            .Select(g => g.Average(i => Art.Tex(i.Sprite).GetSize().X * Art.Tex(i.Sprite).GetSize().Y)).Aggregate((-1.0, true), (p, n) => (n, p.Item2 && n > p.Item1)).Item2);
    }

    static void Pass(TankScene t, float seconds) { for (int i = 0; i < seconds * 30; i++) t.Tick(Dt); }
    static CrewMember[] Pair(TankScene t) => t.Crew.Where(c => c.IsSteward).ToArray();
    static string BayTile(TankScene t, int x) => TankArt.PropTile(2, new Vector2I(x, x == 10 ? 1 : 4), t.Sim.StewardsKnown);

    /// <summary>Before anyone has opened a bay.</summary>
    public static void Sealed(TankScene t) => Check("stewards: until found, the bay doors are drawn shut and nobody is drawn",
        new[] { 10, 12 }.All(x => BayTile(t, x).EndsWith("_sealed") && Art.Exists(BayTile(t, x))) && !Pair(t).Any(t.Shown));

    /// <summary>Found, left switched off.</summary>
    public static void Dormant(TankScene t)
    {
        Pass(t, 0.2f);
        Check("stewards: opening the bays opens the doors", new[] { 10, 12 }.All(x => !BayTile(t, x).EndsWith("_sealed") && Art.Exists(BayTile(t, x))) && BayTile(t, 10) != BayTile(t, 12));
        Check("stewards: DORMANT is slumped inside the bay, facing out, eye dark", Pair(t).All(s => s.Anim.Action == CrewAction.Dormant && s.Anim.Eye.A == 0f
            && s.Anim.Facing == Facing.SW && s.Anim.At.Y < s.Cell.Y - 0.3f && StewardLook.Tint(s) != Colors.White));
    }

    /// <summary>Just switched on.</summary>
    public static void Woken(TankScene t)
    {
        var two = Pair(t);
        Pass(t, 0.1f);
        bool boots = two.All(s => s.Anim.Action == CrewAction.Boot);
        bool amber = false;
        for (int i = 0; i < 120; i++) { t.Tick(Dt); amber |= two[0].Anim.Action == CrewAction.Boot && two[0].Anim.Eye is { A: > 0.5f, B: < 0.3f }; }
        Check("stewards: waking plays BOOT_UP with an amber stutter, then IDLE with a green eye", boots && amber && two.All(s => s.Anim.Action == CrewAction.Idle && Hue(s) == "green"));
    }

    static string Hue(CrewMember s) => s.Anim.Eye is { A: 0f } ? "off" : s.Anim.Eye is { G: > 0.9f } ? "green" : s.Anim.Eye is { G: > 0.5f } ? "amber" : "red";

    /// <summary>Called during planning with the Stewards awake: real orders, then each stage of escalation.</summary>
    public static void InTank(TankScene t)
    {
        var two = Pair(t);
        var story = t.Sim.Story;
        var was = (story.Stage, two.Select(s => (s, s.AssignedStation, s.Post, s.OnStation, s.Pos, s.Deck, s.Battery, s.Dormant, s.Deactivated)).ToList());
        story.Stage = StewardStage.Docile;
        foreach (var s in two) { s.Deactivated = s.Dormant = false; s.Battery = 100f; }
        foreach (var c in t.Crew) if (!c.IsSteward) { c.AssignedStation = null; c.Post = null; c.OnStation = false; }
        Pass(t, 4f);

        string wrong = "";
        bool walked = false, backwards = false;
        foreach (var id in new[] { "reactor", "coolant", "hullhatch", "radar", "bay1" })
        {
            var s = t.StationById(id);
            if (!t.Assign(two[0], s)) wrong += $"{id} refused: {t.Hint} ";
            for (int i = 0; i < 1500 && (two[0].IsMoving || i < 20); i++)
            {
                var (from, deck) = (two[0].Anim.At, two[0].Deck);
                t.Tick(Dt);
                var step = two[0].Anim.At - from;
                if (two[0].Anim.Action != CrewAction.Walk || deck != two[0].Deck || step.Length() is < 0.02f or > 0.2f) continue;
                walked = true;
                backwards |= step.Dot(two[0].Anim.Facing.Grid()) < -0.01f;
            }
            Pass(t, 1f);
            var a = two[0].Anim;
            bool right = s.StewardDock ? a.Action == CrewAction.Idle && a.Facing == Facing.SW
                : a.Action == CrewAction.OperateStation && t.Decks[s.Deck].At(two[0].Cell + (Vector2I)a.Facing.Grid()) == s.Prop;
            if (!right) wrong += $"{id}:{a.Action}/{a.Facing} ";
        }
        Check("stewards: work consoles, valves and the hull hatch facing into them, and dock facing out", wrong == "", wrong);
        Check("stewards: stomp between posts and never moonwalk", walked && !backwards);

        string seen = "";
        foreach (var stage in new[] { StewardStage.Docile, StewardStage.Logging, StewardStage.Interfering, StewardStage.Lockdown })
        {
            story.Stage = stage;
            Pass(t, 0.5f);
            seen += $"{Hue(two[0])}/{two[0].Anim.Action} ";
        }
        Check("stewards: eye and posture follow the stage", seen == "green/Idle amber/Idle red/Menace red/Menace ", seen);
        two[0].Dormant = true;
        Pass(t, 2f);
        bool flat = two[0].Anim.Action == CrewAction.Dormant && Hue(two[0]) == "off";
        two[0].Dormant = false;
        Pass(t, 0.1f);
        Check("stewards: battery flat goes dark and slumps, a fresh one boots it again", flat && two[0].Anim.Action == CrewAction.Boot);

        story.Stage = was.Stage;
        foreach (var (s, st, post, on, pos, deck, batt, dorm, off) in was.Item2)
        {
            s.PlaceAt(deck, Iso.Round(pos));
            s.AssignedStation = st; s.Post = post; s.OnStation = on; s.Battery = batt; s.Dormant = dorm; s.Deactivated = off;
        }
    }
}
