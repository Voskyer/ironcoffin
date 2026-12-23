using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>Crew animation checks: facing maths, the state machine, sheets and their fallback, and poses through the real tank routine.</summary>
public static class CrewAnimTests
{
    const float Dt = 1f / 30f;

    /// <summary>No scene needed.</summary>
    public static void Pure()
    {
        Check("anim: each grid direction has its own facing", Facings.All.All(f => Facings.All.All(from => Facings.FromGrid(f.Grid(), from) == f)));
        Check("anim: +x is lower right, +y lower left, -x upper left, -y upper right", Facings.All.All(f =>
            Iso.ToScreen(f.Grid()) is var s && s.X < 0 == f.IsLeft() && s.Y < 0 == f.IsBack()));
        Check("anim: on a diagonal the current view is kept if it fits", Facings.FromGrid(new Vector2(1, 1), Facing.SW) == Facing.SW
            && Facings.FromGrid(new Vector2(1, 1), Facing.SE) == Facing.SE && Facings.FromGrid(new Vector2(-1, -1), Facing.SE).IsBack());
        Check("anim: mirror flips left and right only, opposite turns round", Facings.All.All(f =>
            f.Mirror().IsLeft() != f.IsLeft() && f.Mirror().IsBack() == f.IsBack() && f.Opposite().Grid() == -f.Grid()));

        var a = new CrewAnimator();
        var pos = new Vector2(3, 3);
        void Tick(CrewAction act, Facing f = Facing.SE, Vector2? at = null) => a.Tick(new CrewPose(act, f, at ?? pos), 0, Dt);
        Tick(CrewAction.Idle);
        bool idle = a.Action == CrewAction.Idle && a.Travelled == 0f;
        for (int i = 0; i < 32; i++) { pos.X += CrewAnimator.TilesPerCycle / 32f; Tick(CrewAction.Walk); }
        Check("anim: IDLE -> WALK, and one cycle covers exactly one stride of floor", idle && a.Action == CrewAction.Walk && Mathf.Abs(a.Travelled - CrewAnimator.TilesPerCycle) < 0.01f);
        for (int i = 0; i < 10; i++) Tick(CrewAction.Walk);
        Check("anim: walking on the spot (blocked) stands still", a.Action == CrewAction.Idle);
        Tick(CrewAction.OperateStation, Facing.NE);
        Check("anim: -> OPERATE_STATION faces the console and restarts the clock", a.Action == CrewAction.OperateStation && a.Facing == Facing.NE && a.Clock == 0f);
        Tick(CrewAction.EatDrink, Facing.SW); Tick(CrewAction.EatDrink, Facing.SW);
        float mug = a.Clock;
        Tick(CrewAction.Sit, Facing.SW);
        Check("anim: -> EAT_DRINK -> SIT without standing up again", a.Action == CrewAction.Sit && mug > 0f && a.Clock >= mug);
        Tick(CrewAction.Sleep);
        Check("anim: -> SLEEP", a.Action == CrewAction.Sleep && a.Clock == 0f);
        Tick(CrewAction.Shower, Facing.SE, pos + new Vector2(-1, 0));
        bool steps = a.Action == CrewAction.Walk && a.Facing == Facing.NW;
        for (int i = 0; i < 20; i++) Tick(CrewAction.Shower, Facing.SE, pos + new Vector2(-1, 0));
        Check("anim: the last step into the shower is walked, not slid", steps && a.Action == CrewAction.Shower && a.Settled);

        var acts = System.Enum.GetValues<CrewAction>().Where(x => x <= CrewAction.Shower).ToArray(); // the rest are the Stewards'
        string[] all = { "hale", "okafor", "brandt", "reyes", "tanaka", "volkova", "pereira", "novak", "kessler" };
        var gaps = string.Join(" ", from id in all from x in acts from f in Facings.All where CrewSheets.Find(id, x, f) == null select $"{id}:{x}/{f}");
        Check("anim: all nine people have a sheet for every action in every facing", gaps == "", gaps);
        Check("anim: left-hand views mirror the right-hand sheets", CrewSheets.Find("hale", CrewAction.Walk, Facing.SW) is { Mirrored: true }
            && CrewSheets.Find("hale", CrewAction.Walk, Facing.NW) is { Mirrored: true } && CrewSheets.Find("hale", CrewAction.Walk, Facing.NE) is { Mirrored: false });
        // Brandt's shoulder plate and Tanaka's satchel sit on one side, so their left-hand views are drawn, never flipped
        CrewAction[] standing = { CrewAction.Idle, CrewAction.Walk, CrewAction.OperateStation, CrewAction.Sit, CrewAction.EatDrink };
        Check("anim: lopsided people use their own left-hand sheets", new[] { "brandt", "tanaka" }.All(id => standing.All(x =>
            CrewSheets.Find(id, x, Facing.SW) is { Mirrored: false } && CrewSheets.Find(id, x, Facing.NW) is { Mirrored: false })));
        var bad = string.Join(" ", from id in all from x in acts from f in Facings.All let s = CrewSheets.Find(id, x, f)
            where s is { } v && !(v.Tex.GetWidth() % v.FrameSize == 0 && v.Clip.Loop.Concat(v.Clip.Intro).All(n => n >= 0 && n < v.Frames)) select $"{id}:{x}/{f}");
        Check("anim: every frame a clip names exists in the sheet", bad == "", bad);
        // a missing sheet (a new recruit) must still have the one approved sprite to fall back on
        var others = CrewRoster.Crewmates().Concat(CrewRoster.Stewards()).ToList();
        Check("anim: everyone without sheets falls back to an approved sprite", others.All(c => Art.Exists(Art.SpriteOf(c)))
            && CrewSheets.Find("nobody", CrewAction.Walk, Facing.NE) == null);
    }

    /// <summary>Called during planning. Sends people round the tank through the real orders and checks what they end up doing.</summary>
    public static void InTank(TankScene t)
    {
        var hale = t.Crew.First(c => c.IsCommander);
        var other = t.Crew.First(c => c.IsHuman && !c.IsCommander && !c.IsDead);
        var before = t.Crew.Select(c => (c, c.AssignedStation, c.Post, c.OnStation, c.Pos, c.Deck, c.Resentment)).ToList();
        foreach (var c in t.Crew) { c.AssignedStation = null; c.Post = null; c.OnStation = false; c.Resentment = 0f; }

        bool walked = false, backwards = false;
        string wrong = "";
        void Go(CrewMember c, string id)
        {
            if (!t.Assign(c, t.StationById(id))) wrong += $"{id} refused: {t.Hint} ";
            for (int i = 0; i < 1500 && (c.IsMoving || !c.Anim.Settled || c.Anim.Action == CrewAction.Walk || i < 3); i++)
            {
                var (from, deck) = (c.Anim.At, c.Deck);
                t.Tick(Dt);
                var step = c.Anim.At - from;
                if (c.Anim.Action != CrewAction.Walk || deck != c.Deck || step.Length() is < 0.02f or > 0.5f) continue;
                walked = true;
                backwards |= step.Dot(c.Anim.Facing.Grid()) < -0.01f;
            }
        }

        foreach (var s in t.Stations.Where(s => !s.Living && !s.StewardDock))
        {
            Go(hale, s.Id);
            var ahead = hale.Cell + (Vector2I)hale.Anim.Facing.Grid();
            bool seated = s.Deck == CrewPoses.Command && CrewPoses.Chairs.ContainsKey(hale.Cell);
            if (hale.Anim.Action != (s.Id == SimBay.Id ? CrewAction.Simulate : seated ? CrewAction.Console : CrewPoses.AtWork(s.Id, hale.Anim.Facing)) || t.Decks[s.Deck].At(ahead) != s.Prop) wrong += $"{s.Id}:{hale.Anim.Action}/{hale.Anim.Facing} ";
        }
        Check("anim: Hale works every console facing into it", wrong == "", wrong);

        var seats = new System.Collections.Generic.HashSet<string>();
        Go(hale, "dining"); Go(other, "dining");
        foreach (var c in new[] { hale, other })
        {
            var ahead = c.Cell + (Vector2I)c.Anim.Facing.Grid();
            if ((c.Anim.Action == CrewAction.EatDrink || c.Anim.Action is >= CrewAction.Eat and <= CrewAction.Laugh) && t.Decks[1].At(ahead) == 'T' && c.Anim.Lift == CrewPoses.SeatHeight) seats.Add(CrewPoses.Seats[c.Cell]);
        }
        Check("anim: diners sit on their own stool, facing the table", seats.SetEquals(new[] { "seat_hale", "seat_" + other.Id }), string.Join(",", seats));

        Go(hale, "bunks");
        Check("anim: sleepers lie in their own bunk frame", hale.Anim.Action == CrewAction.Sleep
            && TankArt.PropTile(1, Iso.Round(hale.Anim.At)) == TankArt.Covered && TankArt.PropTile(1, Iso.Round(hale.Anim.At) + Vector2I.Down) == "props/bunk_hale");
        Go(hale, "washroom");
        Check("anim: washing happens on the shower tray", hale.Anim.Action == CrewAction.Shower && CrewPoses.Showers.Values.Any(s => s.Item1 == Iso.Round(hale.Anim.At)));
        Check("anim: crew walk between rooms and never moonwalk", walked && !backwards);
        wrong = "";
        t.StationById("medbay").Access.ToList().ForEach(cell =>
        {
            other.AssignedStation = null; other.Post = null;
            other.PlaceAt(1, cell); other.Activity = Activity.Treatment;
            var p = CrewPoses.For(t, other);
            wrong += p.Seated && !p.Facing.IsBack() ? "" : $"{cell} ";
        });
        Check("anim: patients sit on the cot facing out", wrong == "", wrong);
        other.Activity = Activity.Idle;

        var stools = t.Stations.Where(s => s.Id is "dining" or "entertainment").SelectMany(s => s.Access).ToList();
        Check("layout: every seat cell has its own stool and no two are alike", stools.All(c => CrewPoses.Seats.ContainsKey(c) && Art.Exists("props/" + CrewPoses.Seats[c]))
            && CrewPoses.Seats.Values.Distinct().Count() == stools.Count);

        foreach (var (c, st, post, on, pos, deck, res) in before)
        {
            c.PlaceAt(deck, Iso.Round(pos));
            c.AssignedStation = st; c.Post = post; c.OnStation = on; c.Resentment = res;
        }
    }
}
