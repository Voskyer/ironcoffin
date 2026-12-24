using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase1;
using IronCoffin.Phase2;
using IronCoffin.UI;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>v0.14: drill pods, life at the table, speech, portraits clicked with a real mouse event over every sheet, the pace of the cold open.</summary>
public static class PolishTests
{
    const double Dt = 1.0 / 30.0;

    public static void Pure()
    {
        // drill
        var rig = new StoryRig(1414);
        var s = rig.Sim;
        s.Watch = 1;
        bool quiet = SimBay.Need(s) > 45f && !s.Drilled;
        s.Threat.Active = true;
        bool fight = SimBay.Need(s) == 0f;
        s.Threat.Active = false;
        s.StaffCount = id => id is SimBay.Id or "scope" ? 1 : 0;
        float before = s.HitChanceAt(Aim.Radar);
        s.ResolveWatch();
        bool better = s.Drilled && Mathf.IsEqualApprox(s.HitChanceAt(Aim.Radar), before + GunTable.N("cannon", "bonus_drilled")) && SimBay.Need(s) < 30f;
        s.Day++;
        bool holds = s.Drilled;
        s.Day++;
        Check("drill: worth doing on a quiet day, never with a contact out there; the guns are surer until the end of the next day", quiet && fight && better && holds && !s.Drilled, $"{quiet} {fight} {better} {holds}");

        Drill();

        var g = TankLayout.BuildDecks();
        var past = Pathfinder.FindPath(g, new GridPos(0, 6, 10), new GridPos(0, 9, 11));
        var into = Pathfinder.FindPath(g, new GridPos(0, 6, 12), GridPos.Of(0, SimBay.Cells[0]));
        Check("drill: people get into a pod but never walk through one", past.Count > 0 && past.All(p => !SimBay.Cells.Contains(p.Cell)) && into.Count > 0 && into.Take(into.Count - 1).All(p => !SimBay.Cells.Contains(p.Cell)));
        Check("drill: three pods, three builds, each with its layers and a visor", SimBay.Pods.Values.Distinct().Count() == 3 && SimBay.Pods.Values.All(p => Art.Exists("props/" + p) && Art.Exists($"props/{p}_front"))
            && Art.Exists("props/simvisor_rig") && new[] { "a", "b", "c" }.All(x => Art.Exists("props/simvisor_" + x)));

        // table art
        var crew = GameState.NewRun();
        var ids = crew.Crew.Select(c => c.Id).Append(crew.Commander.Id).ToList();
        Check("table: everybody has their own eating and talking frames, from the front and from behind",
            ids.Count == 11 && ids.All(id => new[] { Facing.SE, Facing.SW, Facing.NE, Facing.NW }.All(f => CrewSheets.Find(id, CrewAction.Eat, f) is { Frames: 6 } && CrewSheets.Find(id, CrewAction.Talk, f) is { Frames: 13 })));
        Check("speech: a mouth is marked on every portrait", ids.All(MoodPortrait.HasMouth));

        // speech
        var talk = new Speech(crew.Commander, "Valve nine. Greased it Tuesday, all of it.");
        var mouths = new HashSet<int>();
        int said = 0;
        bool forward = true, stressed = false;
        for (float t = 0f; talk.On && t < 20f; t += 0.02f)
        {
            mouths.Add(talk.Mouth);
            stressed |= talk.Stressed;
            forward &= talk.Said >= said;
            said = talk.Said;
            talk.Tick(0.02f);
        }
        var thought = new Speech(crew.Commander, "Nobody else can hear this.", silent: true);
        thought.Tick(0.05f);
        Check("speech: the mouth opens and shuts with the syllables, the words keep pace, and it ends shut", mouths.Contains(0) && mouths.Max() == 3 && stressed && forward && talk.Said == talk.Text.Length && talk.Mouth == 0 && !talk.On);
        Check("speech: a thought moves no lips, and an empty line is over at once", thought.Mouth == 0 && thought.On && !new Speech(crew.Commander, "").On);
    }

    /// <summary>A real press and release at a place on the screen, through the whole input chain.</summary>
    static void Press(Node on, Vector2 at, bool twice = false)
    {
        foreach (bool down in new[] { true, false })
            on.GetViewport().PushInput(new InputEventMouseButton { Pressed = down, ButtonIndex = MouseButton.Left, Position = at, GlobalPosition = at, DoubleClick = twice && down }, true);
    }

    static void Settle(TankScene t)
    {
        foreach (var layer in t.GetChildren().OfType<CanvasLayer>()) layer._Process(Dt);
        foreach (var c in t.FindChildren("*", "Container", true, false).OfType<Container>()) c.Notification((int)Container.NotificationSortChildren);
        foreach (var layer in t.GetChildren().OfType<CanvasLayer>()) layer._Process(Dt);
    }

    /// <summary>The big sheets now on screen.</summary>
    static IEnumerable<PanelContainer> Sheets(TankScene t) => t.GetChildren().OfType<CanvasLayer>().Where(l => l is CarePanel or DutyPanel or GunneryPanel or RadioPanel or DossierPanel)
        .SelectMany(l => l.GetChildren().OfType<UiRoot>()).Where(r => r.Visible).SelectMany(r => r.GetChildren().OfType<PanelContainer>());

    /// <summary>Called during planning on day 1.</summary>
    public static void InTank(TankScene t)
    {
        var bar = t.GetChildren().OfType<TankHud>().First().FindChildren("*", "PanelContainer", true, false).OfType<CrewBar>().Last(b => !b.IsQueuedForDeletion());
        var (care, selected, deck, scale) = (t.CareOpen, t.Selected, t.CurrentDeck, Settings.UiScale);
        var bad = new List<string>();
        var sheets = new (string name, System.Action open)[]
        {
            ("the deck", () => { }), ("crew care", () => t.CareOpen = true), ("duty board", () => t.ToggleDuty()), ("gun log", () => t.ToggleGuns()), ("radio", () => t.ToggleRadio()), ("another file", () => t.OpenFile(t.Crew[0])),
        };
        foreach (float ui in new[] { 0.8f, 1f, 1.2f })
        {
            Settings.UiScale = ui;
            Settings.Commit();
            foreach (var (name, open) in sheets)
                foreach (var c in t.Crew.Where(t.Shown).Skip(1))
                {
                    t.CareOpen = false;
                    t.CloseFile();
                    open();
                    Settle(t);
                    var picture = bar.Pictures[c];
                    Press(t, picture.GetGlobalTransformWithCanvas() * (picture.Size / 2f));
                    if (Sheets(t).Any(s => s.GetGlobalRect().End.Y * 1f > bar.GetGlobalRect().Position.Y + 1f)) bad.Add($"{name} hangs over the strip at {ui}");
                    if (t.FileOn != c || t.Selected != c) { bad.Add($"{c.Id} over {name} at {ui}"); }
                    if (t.DutyOpen) t.ToggleDuty();
                    if (t.GunsOpen) t.ToggleGuns();
                    if (t.RadioOpen) t.ToggleRadio();
                }
        }
        Settings.UiScale = scale;
        Settings.Commit();
        t.CareOpen = false;
        Settle(t);
        Check("portraits: a real click on any of them opens that file over any sheet, at every UI scale", bad.Count == 0, $"{bad.Count}: {string.Join("; ", bad.Take(5))}");
        var mate = t.Crew[2];
        t.CloseFile();
        var spot = bar.Pictures[mate].GetGlobalTransformWithCanvas() * (bar.Pictures[mate].Size / 2f);
        Press(t, spot); Press(t, spot, twice: true);
        Check("portraits: a double click leaves the file open", t.FileOn == mate);

        // speaking
        var file = t.GetChildren().OfType<DossierPanel>().First();
        file._Process(Dt);
        string id = file.TalkKeys.Keys.First(k => t.Sim.Talks != null && !file.TalkKeys[k].Disabled);
        var keep = (mate.Trust, mate.Stress, mate.Resentment);
        bool answered = t.Talk(id);
        var voice = t.VoiceOf(mate);
        bool talking = answered && voice is { On: true } && voice.Text == t.FileReply && t.VoiceOf(t.Crew[0]) == null;
        for (int i = 0; i < 30 * 40 && voice is { Over: false }; i++) t.Tick(Dt);
        Check("speech: an answer in the file is spoken by that person's portrait, and stops", talking && voice.Over);
        t.CloseFile();
        (mate.Trust, mate.Stress, mate.Resentment) = keep;

        Table(t);
        t.SetDeck(deck);
        t.Select(selected);
        t.CareOpen = care;
    }

    /// <summary>Put people on their stools and watch for a while: everybody eats, talk goes round, nobody talks to an empty chair.</summary>
    static void Table(TankScene t)
    {
        var dining = t.StationById("dining");
        var people = t.Crew.Where(c => c.IsHuman && !c.IsDead).Take(6).ToList();
        var was = people.Select(c => (c, c.Cell, c.Deck, c.AssignedStation, c.Post, c.OnStation, c.Activity, c.Forced)).ToList();
        for (int i = 0; i < people.Count; i++)
        {
            people[i].PlaceAt(1, CrewPoses.OwnPlace(people[i].Id, dining) ?? dining.Access[i]);
            people[i].AssignedStation = people[i].Forced = "dining";
            people[i].Post = people[i].GridPos;
            people[i].OnStation = true;
        }
        var acts = people.ToDictionary(c => c, _ => new HashSet<CrewAction>());
        bool company = true;
        for (int i = 0; i < 30 * 90; i++)
        {
            t.Tick(Dt);
            foreach (var c in people) acts[c].Add(c.Anim.Action);
            int talking = people.Count(c => c.Anim.Action is CrewAction.Talk or CrewAction.TalkAside), hearing = people.Count(c => c.Anim.Action is CrewAction.Listen or CrewAction.ListenAside or CrewAction.Laugh);
            company &= talking == hearing || i < 60;
        }
        var all = acts.Values.SelectMany(a => a).ToHashSet();
        Check("table: everybody eats, and talking, listening and a laugh go round, always with somebody to talk to",
            company && acts.Values.All(a => a.Contains(CrewAction.Eat)) && acts.Values.Count(a => a.Contains(CrewAction.Talk) || a.Contains(CrewAction.TalkAside)) >= Mathf.Min(3, people.Count) && all.Contains(CrewAction.Laugh), $"{company} {string.Join(",", all)}");
        foreach (var (c, cell, deck, station, post, on, act, forced) in was)
        {
            c.PlaceAt(deck, cell);
            (c.AssignedStation, c.Post, c.OnStation, c.Activity, c.Forced) = (station, post, on, act, forced);
        }
    }

    /// <summary>Nine people, everybody in COMMAND, a quiet afternoon.</summary>
    static void Drill()
    {
        var s = new StoryRig(1415).Sim;
        foreach (var c in s.Living) (c.Zone, c.Shift, c.Forced, c.Resentment) = (Zone.Command, ShiftKind.Double, null, 0f);
        s.Watch = 1;
        AutoDuty.Plan(s, 1);
        var inPods = s.Living.Where(c => c.AssignedStation == SimBay.Id).ToList();
        bool pair = inPods.Count == 2 && inPods.Select(c => c.Post).Distinct().Count() == 2 && new[] { "radar", "scope" }.All(id => s.Living.Any(c => c.AssignedStation == id));
        s.Threat.Active = true;
        AutoDuty.Plan(s, 1);
        Check("drill: on a quiet afternoon two people take the pods by themselves, after the radar and the scope; a contact empties them", pair && s.Living.All(c => c.AssignedStation != SimBay.Id), $"{inPods.Count}");
    }
}
