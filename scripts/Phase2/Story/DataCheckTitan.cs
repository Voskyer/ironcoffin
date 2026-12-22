using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Godot;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2;

/// <summary>The part of the proof-read that covers data/lore/ and data/prologue/ (v0.12).</summary>
public static partial class DataCheck
{
    /// <summary>The war-machine: retired words stay retired, the codex and the cold open keep the Stewards' secret, every door on the
    /// plan has its words, and the cold open can be staged on the ship deck.</summary>
    static void Titan(List<(string file, Dict root)> roots)
    {
        var retired = new Regex(@"\btank\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        foreach (var (file, root) in roots)
            Walk(root, (key, v) =>
            {
                if (key.StartsWith('_') || v.VariantType != Variant.Type.String || v.AsString() is not { } text || !text.Contains(' ')) return;
                if (text.Contains("M.O.T.H.E.R") || text.Contains("AEROS")) Bad(file, $"a retired name in \"{key}\"");
                // the hull is a Titan, never a tank; a water or coolant tank is still a tank, and so are the old army tanks in the dumping ground
                if (retired.IsMatch(text) && !Regex.IsMatch(text, "water|coolant|(old|army|battle|crushed) tank", RegexOptions.IgnoreCase)) Bad(file, $"\"{key}\" calls a hull a tank: \"{text[..Math.Min(60, text.Length)]}\"");
                if ((file.StartsWith(Lore.Dir) || file.StartsWith(Phase1.PrologueData.Dir)) && new[] { "Steward", "STEWARD", "CANTOR", "WARDEN", "golem" }.Any(text.Contains))
                    Bad(file, $"\"{key}\" gives the Stewards away");
            });
        foreach (string key in new[] { "name", "class", "designation", "tier", "authority", "menu", "terminal", "ticker", "welcome", "lost", "boarding", "left_behind" })
            if (Lore.Hull(key) == "") _bad.Add($"lore: hull.{key} is missing");
        if (!Lore.Designation.Contains(Lore.Hull("name")) || !Lore.Designation.Contains(Lore.Hull("class"))) _bad.Add("lore: the designation must hold the hull's class and name");
        var doors = Lists["doors"].Select(d => Sv.S(d.entry, "id")).ToHashSet();
        foreach (var d in TankLayout.Doors.Where(d => !doors.Contains(d.id))) _bad.Add($"lore: door {d.id} on deck {d.deck + 1} has no words in doors.json");
        foreach (var (file, d) in Lists["doors"]) if (!Art.Exists("tank_wall/" + Sv.S(d, "look"))) Bad(file, $"door {Sv.S(d, "id")}: no art for look '{Sv.S(d, "look")}'");

        foreach (string id in doors.Where(id => Lists["rooms"].Count(r => Sv.S(r.entry, "id") == id) != 1)) _bad.Add($"lore: door {id} needs one room in rooms.json");
        foreach (var (file, r) in Lists["rooms"])
        {
            string id = Sv.S(r, "id");
            var things = DataFile.Objects(r, "features");
            Unique($"room {id}", things.Select(f => Sv.S(f, "id")));
            if (things.Count < 3) Bad(file, $"room {id}: 3+ things worth a look needed");
            if (Sv.Strings(r, "needs").Any() && Sv.S(r, "lack") == "") Bad(file, $"room {id}: \"lack\" must say what is missing");
            foreach (var f in things)
            {
                Keys(file, $"room {id}", f, new[] { "id", "at", "title", "text", "do", "hint", "result", "effects", "again" }, new[] { "daily" });
                var at = f["at"].AsGodotArray();
                if (RoomPlans.All.First(p => p.Door == id).Props.GetValueOrDefault(new(at[0].AsInt32(), at[1].AsInt32()), TankArt.Covered) == TankArt.Covered) Bad(file, $"room {id}: nothing stands where '{Sv.S(f, "id")}' is");
            }
        }

        var ship = Phase1.ShipLayout.Build();
        foreach (var (file, b) in Lists["beats"])
        {
            string id = Sv.S(b, "id");
            if (DataFile.Objects(b, "lines") is var lines && (lines.Count is 0 or > 5 || lines.Any(l => Sv.S(l, "text") == ""))) Bad(file, $"beat {id}: 1 to 5 lines, none empty");
            foreach (var c in DataFile.Objects(b, "cast"))
            {
                string who = Sv.S(c, "who");
                if (who != Phase1.PrologueData.Commander && !Crew.Contains(who)) Bad(file, $"beat {id}: nobody is called '{who}'");
                if (!c.ContainsKey("at") || c["at"].AsGodotArray() is not { Count: 2 } at || ship.At(at[0].AsInt32(), at[1].AsInt32()) is var ch && (Sv.S(c, "act") == "sim" ? ch != 'V' : !DeckGrid.IsWalkableChar(ch))) Bad(file, $"beat {id}: {who} is not standing on the ship's floor (or, for sim, sitting in a drill pod)");
                if (!Enum.TryParse<Facing>(Sv.S(c, "face"), true, out _) || Sv.S(c, "act") is not ("idle" or "work" or "drink" or "sim")) Bad(file, $"beat {id}: {who} needs a face (se sw nw ne) and an act (idle work drink sim)");
            }
        }
    }
}
