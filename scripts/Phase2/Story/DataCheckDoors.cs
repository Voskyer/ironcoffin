using System;
using System.Collections.Generic;
using System.Linq;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>The part of the proof-read that covers the talk before a sealed door is opened and what lives in the shell lift (v0.20).</summary>
public static partial class DataCheck
{
    static readonly Kind[] DoorKinds =
    {
        new(Lore.Dir, "debates", new[] { "id", "title", "text", "voices", "ways", "shut", "shut_text", "answer" }, Array.Empty<string>()),
    };
    static readonly string[] Prices = { "fuel", "spares", "coolant", "batteries" };

    static void Doors(List<(string file, Dict root)> roots, HashSet<string> sendable)
    {
        foreach (var door in TankLayout.Doors.Where(d => Lists["debates"].Count(x => Sv.S(x.entry, "id") == d.id) != 1)) _bad.Add($"lore: door {door.id} needs one debate in debates.json");
        foreach (var (file, d) in Lists["debates"])
        {
            string id = "debate " + Sv.S(d, "id");
            var ways = DataFile.Objects(d, "ways");
            if (ways.Count != 2) Bad(file, $"{id}: exactly two ways in needed");
            Unique(id, ways.Select(w => Sv.S(w, "id")));
            var voices = RoadVoice.List(d);
            if (voices.Count < 5 || voices.Any(v => !Crew.Contains(v.Who) || v.Favours is < 0 or > 2)) Bad(file, $"{id}: 5+ voices of the crew needed, each for option 0, 1 or 2");
            if (!Crew.Contains(Sv.S(Sv.D(d, "answer"), "who")) || voices.All(v => v.Who != Sv.S(Sv.D(d, "answer"), "who"))) Bad(file, $"{id}: whoever turns out to be right has to have spoken");
            if (Sv.S(d, "id") == CargoLift.Door && ways.All(w => DataFile.Strings(w, "needs").Length > 0)) Bad(file, $"{id}: one way must need no stores");
            foreach (var w in ways)
            {
                string name = $"{id}/{Sv.S(w, "id")}";
                Keys(file, name, w, new[] { "id", "label", "hint", "plan", "post", "watches", "job", "done", "open", "cost", "needs", "lack", "effects" }, new[] { "requires", "unmet" });
                if (AutoDuty.ZoneOf(Sv.S(w, "post")) == null) Bad(file, $"{name}: nobody can be posted to '{Sv.S(w, "post")}'");
                if (Sv.I(w, "watches") is < 1 or > 4) Bad(file, $"{name}: 1 to 4 watches");
                if (w.ContainsKey("requires") && Sv.S(w, "unmet") == "") Bad(file, $"{name}: \"unmet\" must say what is wrong");
                // whatever is taken has to be asked for, and it has to cost something
                var price = Sv.D(w, "effects");
                foreach (string store in Prices.Where(p => Sv.F(price, p) < 0f))
                    if (!DataFile.Strings(w, "needs").Contains($"{store}>={-Sv.F(price, store):0}")) Bad(file, $"{name}: takes {store} without asking for it in \"needs\"");
                // the cargo lock is the way out of the hull: a crew with nothing must be able to open it too, and pays in standing
                bool free = Prices.All(p => Sv.F(price, p) >= 0f);
                if (free && (Sv.S(d, "id") != CargoLift.Door || Sv.F(price, "compliance") >= 0f)) Bad(file, $"{name}: a door is never free");
                if (free && w.ContainsKey("requires")) Bad(file, $"{name}: a poor crew may be stuck inside for ever");
            }
        }

        var (from, hideout) = roots.FirstOrDefault(r => r.file.EndsWith("/hideout.json"));
        if (hideout == null) { _bad.Add("lore: hideout.json is missing"); return; }
        if (Hideout.Kinds.Sum(k => Sv.I(Sv.D(hideout, "chances"), k)) != 100) Bad(from, "chances must add up to 100");
        foreach (string k in Hideout.Kinds)
        {
            var sounds = DataFile.Objects(Sv.D(hideout, "sounds"), k);
            if (sounds.Count < 3 || sounds.Any(s => !HideoutNoise.Cues.Contains(Sv.S(s, "sound")) || Sv.S(s, "caption") == "")) Bad(from, $"sounds.{k}: 3+ needed, each a known cue with a caption");
            if (DataFile.Strings(Sv.D(hideout, "listen"), k).Length < 3 || DataFile.Objects(Sv.D(hideout, "traces"), k).Count < 3) Bad(from, $"{k}: 3+ things to hear and 3+ traces needed");
            if (!sendable.Contains("hide_" + k)) Bad(from, $"no scene 'hide_{k}' for when the door is opened");
        }
    }
}
