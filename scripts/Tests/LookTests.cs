using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Mercy;
using IronCoffin.Phase2;
using IronCoffin.UI;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>Who people are and what they wear (v0.23): both Hales and all ten uniforms painted whole, the name on the plate, clothes changed on
/// Day 2 and never before, the choice and the clothes through a save, and the redrawn mortar, periscope and drill seats inside their own cells.</summary>
public static class LookTests
{
    static readonly Facing[] Sides = { Facing.SE, Facing.SW, Facing.NW, Facing.NE };
    static readonly string[] Moods = { "content", "stressed", "upset", "angry", "fractured" };

    public static void Pure() { Painted(); Named(); Issued(); Told(); Bounds(); }

    static Image Load(string tile) => Art.Exists(tile) ? Art.Tex(tile).GetImage() : null;
    static List<CrewMember> Everybody() => CrewRoster.Crewmates().Append(CrewRoster.Commander()).Append(CrewRoster.Commander(true)).ToList();

    static void Painted()
    {
        var bad = new List<string>();
        void Sheet(string path, int frames)
        {
            if (Load(path) is not { } im) { bad.Add(path + " missing"); return; }
            if (im.GetSize() != new Vector2I(96 * frames, 96)) { bad.Add($"{path} is {im.GetSize()}"); return; }
            for (int i = 0; i < frames; i++)
                if (im.GetRegion(new Rect2I(i * 96, 0, 96, 96)).GetUsedRect().Size is var used && (used.Y < 38 || used.X < 12)) bad.Add($"{path} frame {i} is {used}");
        }
        void Look(string look)
        {
            foreach (var (clip, frames) in new[] { ("idle", 8), ("walk", 8), ("operate", 8), ("sit", 9), ("eat", 6), ("talk", 13) })
                foreach (string side in new[] { "se", "ne" }) Sheet($"people/{look}/{clip}_{side}", frames);
            if (Load("people/" + look)?.GetSize() != new Vector2I(64, 64)) bad.Add(look + " has no 64x64 sprite");
            var face = Load("people/portrait_" + look);
            if (face?.GetSize() != new Vector2I(128, 128)) { bad.Add(look + " has no portrait"); return; }
            foreach (string mood in Moods)
                if (Load($"people/moods/{look}_{mood}") is not { } m) bad.Add($"{look} {mood} missing");
                else if (m.GetSize() != face.GetSize() || m.GetUsedRect() != face.GetUsedRect()) bad.Add($"{look} {mood} is not the same bust as the portrait");
        }
        Look("hale"); Look(Wardrobe.FemaleHale);
        foreach (string id in new[] { "hale", Wardrobe.FemaleHale }) if (Load($"people/{id}/sleep")?.GetSize() != new Vector2I(640, 128)) bad.Add(id + " cannot sleep");
        Check("looks: both Commanders have every sheet, a sprite, a portrait, five moods and a bed to sleep in", bad.Count == 0 && MoodPortrait.HasMouth("hale") && MoodPortrait.HasMouth(Wardrobe.FemaleHale), string.Join("; ", bad.Take(5)));
        bad.Clear();
        var all = Everybody();
        foreach (var c in all) Look(c.BaseLook + Wardrobe.Suffix);
        Check("looks: twelve uniforms (eleven people and the other Hale), each with every sheet, a portrait and five moods", bad.Count == 0 && all.Select(c => c.BaseLook).Distinct().Count() == 12, string.Join("; ", bad.Take(5)));

        // nobody slips back into the old clothes halfway through a gesture
        foreach (var c in all)
        {
            string Path(CrewAction a, Facing f) => CrewSheets.Find(c, a, f) is { } s ? s.Tex.ResourcePath : "";
            var acts = CrewSheets.Clips.Keys.Where(a => a is not (CrewAction.Sleep or CrewAction.Dormant or CrewAction.Boot or CrewAction.Menace)).ToList();
            var before = acts.SelectMany(a => Sides.Select(f => Path(a, f))).ToList();
            string bare = Art.PortraitOf(c) + Art.SpriteOf(c);
            c.Uniform = true;
            var after = acts.SelectMany(a => Sides.Select(f => Path(a, f))).ToList();
            if (before.Any(p => p == "" || p.Contains("_u/")) || after.Any(p => !p.Contains($"/{c.BaseLook}_u/"))) bad.Add(c.BaseLook + " mixes clothes");
            if (bare.Contains("_u") || !Art.PortraitOf(c).EndsWith("_u") || !Art.SpriteOf(c).EndsWith("_u")) bad.Add(c.BaseLook + " sprite or portrait");
            if (Path(CrewAction.Sleep, Facing.SE) == "") bad.Add(c.BaseLook + " cannot sleep in it");
        }
        Check("looks: in uniform every action, facing, sprite and portrait is the uniform one; before that none of them is", bad.Count == 0, string.Join("; ", bad.Take(5)));
    }

    static void Named()
    {
        var both = new[] { CrewRoster.Commander(), CrewRoster.Commander(true) };
        Check("name: the Commander is Hale on every card and plate, whichever Hale it is, and nobody is called CMDR", both.All(h => h.Name == "Hale" && h.Surname == "Hale" && h.IsCommander && h.Id == "hale" && h.Role == "Commander")
            && both[0].Gender == "M" && both[1].Gender == "F" && Everybody().All(c => !c.Name.ToUpper().Contains("CMDR")));
        var bad = new List<string>();
        void Dig(string dir)
        {
            foreach (string sub in DirAccess.GetDirectoriesAt(dir)) Dig(dir + "/" + sub);
            foreach (string f in DirAccess.GetFilesAt(dir).Where(f => f.EndsWith(".json"))) if (FileAccess.GetFileAsString(dir + "/" + f) is var s && (s.Contains("CMDR") || s.Contains("Cmdr"))) bad.Add(f);
        }
        Dig("res://data");
        Check("name: no written line says CMDR either", bad.Count == 0, string.Join(" ", bad));
    }

    static void Issued()
    {
        var r = new StoryRig(5);
        r.Sim.ContactChance = 0f; r.Cycle.StoryChance = 0f; r.Cycle.BroadcastChance = 0f;
        bool dayOne = r.Sim.Humans.All(c => !c.Uniform) && r.Sim.Day == 1;
        r.Morning(_ => OrderReply.Obey);
        dayOne &= r.Sim.Humans.All(c => !c.Uniform);
        r.Night();
        bool on = r.Sim.Humans.All(c => c.Uniform), once = r.Aegis.Traffic.Count(l => l.Contains("NINE UNIFORMS") && l.Contains("PALE ANCHOR")) == 1;
        r.Morning(_ => OrderReply.Obey);
        int talk = r.Said.Count(l => l.topic == "uniform" && l.day == 2);
        r.Night();
        Check("uniforms: boarding clothes all through Day 1, everybody in uniform on the morning of Day 2, told once by the terminal and spoken of at breakfast",
            dayOne && on && once && talk >= 1 && r.Sim.Day == 3 && !r.Aegis.Traffic.Any(l => l.Contains("NINE UNIFORMS")), $"{dayOne} {on} {once} {talk} day {r.Sim.Day}");
        var late = CrewRoster.Crewmates().First();
        r.Sim.Humans.Add(late);
        r.Sim.IssueUniforms();
        Check("uniforms: somebody brought in later is given theirs", late.Uniform);

        // the rescue has its own copies of people
        r.Sim.Humans.First(c => c.IsCommander).Body = Wardrobe.FemaleHale;
        var run = new MercyRun(new[] { "reyes", "tanaka" }, null, r.Sim.Humans);
        Check("uniforms: worn in the wreck of the Small Mercy too, by the same Hale", run.Cmdr.Look == "hale_f_u" && run.Party.All(c => c.Uniform));
    }

    /// <summary>The new choice in the file, and files from before there was one.</summary>
    static void Told()
    {
        var s = GameState.NewRun(true);
        s.Crew[0].Uniform = true;
        var file = SaveGame.CaptureRun(s);
        var root = new Godot.Collections.Dictionary { ["run"] = file };
        var back = SaveGame.RestoreRun(root);
        bool kept = back.Commander.Look == "hale_f" && back.Commander.Gender == "F" && back.Crew[0].Uniform && !back.Crew[1].Uniform;
        file.Remove("hale");
        foreach (var c in file["crew"].AsGodotArray()) c.AsGodotDictionary().Remove("uniform");
        file["commander"].AsGodotDictionary().Remove("uniform");
        var old = SaveGame.RestoreRun(root);
        Check("save: the chosen Hale and the uniforms come back; a save from v0.22 loads with the Hale it was played with, in his old coat", kept && old.Commander.Look == "hale" && old.Crew.All(c => !c.Uniform));
        var bad = new List<string>();
        foreach (var c in CrewRoster.Crewmates().Append(CrewRoster.Commander()))
            if (CrewVoices.LinesFor(c.Id, "uniform").Length < (c.IsCommander ? 1 : 2)) bad.Add(c.Id);
        Check("uniforms: everybody has something to say about theirs", bad.Count == 0, string.Join(" ", bad));
    }

    /// <summary>Drawn about the centre of their own cell: feet on the diamond, nothing cut off by the edge of the picture.</summary>
    static void Bounds()
    {
        var bad = new List<string>();
        void Prop(string name, Vector2I size, int floor)
        {
            if (Load("props/" + name) is not { } im) { bad.Add(name + " missing"); return; }
            if (im.GetSize() != size) { bad.Add($"{name} is {im.GetSize()}"); return; }
            var used = im.GetUsedRect();
            if (used.Size.X < 40 || used.Size.Y < 50) bad.Add($"{name} is only {used.Size}");
            if (used.End.Y > floor + 17) bad.Add($"{name} hangs {used.End.Y - floor - 16} below its cell");
            // a machine may touch the top edge with a hose or a rim, never with its whole width
            if (Enumerable.Range(0, size.X).Count(x => im.GetPixel(x, 0).A > 0.5f) > 12) bad.Add(name + " is cut off flat at the top");
            // below the middle of the cell everything stays inside the diamond, bar an armrest's width
            for (int y = floor + 1; y < size.Y; y++)
                for (int x = 0; x < size.X; x++)
                    if (im.GetPixel(x, y).A > 0.5f && Mathf.Abs(x - 31.5f) / 2f + (y - floor) > 20f) { bad.Add($"{name} stands outside its cell at {x},{y}"); y = size.Y; break; }
        }
        Prop("mortar", new(64, 126), 110);
        Prop("periscope", new(64, 126), 110); // finished at the roof collar
        foreach (string x in new[] { "a", "b", "c" })
        {
            Prop("simpod_" + x, new(64, 96), 72); // the cables come down from above
            if (Load($"props/simpod_{x}_front") is not { } f || f.GetSize() != new Vector2I(64, 96) || f.GetUsedRect().Size.X < 10) bad.Add(x + " has no near side");
            if (Load("props/simvisor_" + x) is not { } v || v.GetSize() != new Vector2I(20, 20) || v.GetUsedRect() is not { Size: { X: >= 14, Y: >= 14 } }) bad.Add(x + " has no visor");
        }
        if (Load("props/simvisor_rig")?.GetSize() != new Vector2I(64, 40)) bad.Add("no visor arm");
        var mats = new[] { "a", "b", "c" }.Select(x => Load("props/simpod_" + x)?.GetData()).ToList();
        if (mats[0].SequenceEqual(mats[1]) || mats[1].SequenceEqual(mats[2]) || mats[0].SequenceEqual(mats[2])) bad.Add("two seats are the same");
        // the painted mortar stands on a plinth: its plate has to fit on that, not across the breech
        var plate = TankSigns.All.First(p => p.Of == "mortar");
        if (plate.Up + 11f > 15f) bad.Add("the mortar's plate runs over the top of its plinth");
        Check("props: mortar, periscope and three different drill seats stand inside their own cells, whole", bad.Count == 0, string.Join("; ", bad.Take(5)));
    }

    /// <summary>Through the real scene, on the morning after the first supper (called by CampaignTests).</summary>
    public static void FirstMorning(Main main, bool dressedBefore)
    {
        var t = main.Tank;
        var people = t.Crew.Where(c => c.IsHuman).ToList();
        bool now = t.Sim.Day >= 2 && people.Count == 11 && people.All(c => c.Uniform && Art.PortraitOf(c).EndsWith("_u"));
        bool read = SaveGame.Read() is { } d && SaveGame.RestoreRun(d) is var run && run.Commander.Look == "hale_f_u" && run.Crew.All(c => c.Uniform);
        Check("uniforms: through the real scene, off until the stand-down is slept out, on at the first terminal, and in that morning's autosave with the chosen Hale", !dressedBefore && now && read, $"before {dressedBefore}, now {now}, saved {read}");
    }
}
