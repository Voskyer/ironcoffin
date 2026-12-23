using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;
using IronCoffin.Phase2;
using Dict = Godot.Collections.Dictionary;
using static IronCoffin.Tests.SmokeTests;

namespace IronCoffin.Tests;

/// <summary>Smoke part `breaks`: the proof-reader is only worth having if it notices. Each case spoils one thing in a copy of the data that
/// is held in memory (no file is touched), and the validator must name it. Broken files themselves are written to user:// and read back.</summary>
public static class DataBreakTests
{
    public static void Run()
    {
        Files();
        var first = Event("guest_goat");
        Spoiled("a missing key (an event with no title)", "missing \"title\"", r => first(r).Remove("title"));
        Spoiled("a key nobody knows (a misspelt 'requirez')", "unknown key \"requirez\"", r => first(r)["requirez"] = new Godot.Collections.Array());
        Spoiled("a null", "null", r => first(r)["text"] = default);
        Spoiled("two events with one id", "duplicate id 'guest_goat'", r => Events(r).First(e => Sv.S(e, "id") != "guest_goat")["id"] = "guest_goat");
        Spoiled("an event and an order with one id", "duplicate id", r => first(r)["id"] = Sv.S(Objects(r, "aegis/", "orders").First(), "id"));
        Spoiled("a voice from somebody who is not aboard", "no crewmate 'nobody_at_all'", r => Voice(first(r))["who"] = "nobody_at_all");
        Spoiled("an effect on a crewmate who does not exist", "no crewmate 'nobody_at_all'", r => Effects(first(r))["who"] = new Dict { ["nobody_at_all"] = new Dict { ["stress"] = 1 } });
        Spoiled("an effect nobody wrote code for", "unknown effect 'morale_boost'", r => Effects(first(r))["morale_boost"] = 3);
        Spoiled("a number written as a word", "must be a number", r => Effects(first(r))["compliance"] = "three");
        Spoiled("a follow-up that does not exist", "'no_such_card' does not exist", r => Effects(first(r))["schedule"] = new Godot.Collections.Array { new Dict { ["id"] = "no_such_card", ["days"] = 1 } });
        Spoiled("a cancel of a card that does not exist", "cancel: 'no_such_card'", r => Effects(first(r))["cancel"] = new Godot.Collections.Array { "no_such_card" });
        Spoiled("a test on a flag nothing ever sets", "never_set_anywhere", r => first(r)["requires"] = new Godot.Collections.Array { "never_set_anywhere" });
        Spoiled("a {token} the game cannot fill", "unknown token {nobody}", r => first(r)["text"] = "Then {nobody} came in.");
        Spoiled("a promise about a post that is not on any deck", "promise: unknown rule", r => { Effects(first(r))["promise"] = "station:ballroom"; Effects(first(r))["promise_text"] = "x"; });
        Spoiled("a hint that promises a number the choice does not give", "the hint says -3 compliance but the choice gives -30 compliance", r => Effects(first(r))["compliance"] = -30);
        Spoiled("a radio signal off the dial", "freq must be", r => Objects(r, "radio/", "transmissions").First(x => Sv.S(x, "cast") == "")["freq"] = 512.0f);
        Spoiled("a personal file that gives the Stewards away", "gives the Stewards away", r => Objects(r, "crew/", "").First(v => v.ContainsKey("bio"))["bio"] = "Keeps well away from CANTOR.");
        Spoiled("the word 'tank' for the hull in something the player reads", "tank", r => first(r)["text"] = "The whole tank shook.");

        DataCheck.Tamper = null;
        Check("breaks: with nothing spoiled the same check finds nothing", DataCheck.Run().Count == 0);
    }

    /// <summary>Files that are not JSON, or not an object, are reported by name and line, and the good file beside them still loads.</summary>
    static void Files()
    {
        const string dir = "user://smoke_broken_data/";
        DirAccess.MakeDirRecursiveAbsolute(dir);
        Write(dir + "a_good.json", "{ \"events\": [ { \"id\": \"fine\" } ] }");
        Write(dir + "b_cut_short.json", "{ \"events\": [ { \"id\": \"half\", ");
        Write(dir + "d_list.json", "[ 1, 2, 3 ]");
        Write(dir + "e_empty.json", "");
        Write(dir + "f_not_a_list.json", "{ \"events\": \"all of them\" }");
        var bad = new List<string>();
        var found = DataFile.List(dir, "events", bad);
        Check("breaks: a good file beside four broken ones still loads", found.Count == 1 && Sv.S(found[0].entry, "id") == "fine", $"{found.Count}");
        foreach (string name in new[] { "b_cut_short", "d_list", "e_empty", "f_not_a_list" })
            Check($"breaks: {name}.json is reported by name", bad.Any(b => b.Contains(name + ".json")), string.Join(" | ", bad));
        Check("breaks: a file that is not JSON is reported with its line", bad.Any(b => b.Contains("b_cut_short") && b.Contains("line")), string.Join(" | ", bad));
        var one = new List<string>();
        DataFile.Read(dir + "b_cut_short.json", one);
        Check("breaks: a single broken file read by itself gives an empty object and a complaint, not a crash", one.Count == 1);
        foreach (string f in DirAccess.GetFilesAt(dir)) DirAccess.RemoveAbsolute(dir + f);
        DirAccess.RemoveAbsolute(dir);
    }

    static void Write(string path, string text) { using var f = FileAccess.Open(path, FileAccess.ModeFlags.Write); f.StoreString(text); }

    static void Spoiled(string what, string mustSay, Action<List<(string file, Dict root)>> spoil)
    {
        DataCheck.Tamper = spoil;
        List<string> bad;
        try { bad = DataCheck.Run(); }
        catch (Exception e) { bad = new List<string> { "THREW: " + e.Message }; }
        finally { DataCheck.Tamper = null; }
        Check($"breaks: the check notices {what}", bad.Count > 0 && bad.Count < 40 && !bad[0].StartsWith("THREW") && bad.Any(b => b.Contains(mustSay)), $"{bad.Count}: {string.Join(" | ", bad.Take(3))}");
    }

    // ---------- finding things in the copy ----------
    static IEnumerable<Dict> Objects(List<(string file, Dict root)> roots, string folder, string list) =>
        roots.Where(r => r.file.Contains("/data/" + folder)).SelectMany(r => list == "" ? new List<Dict> { r.root } : DataFile.Objects(r.root, list));

    static IEnumerable<Dict> Events(List<(string file, Dict root)> roots) => Objects(roots, "aegis/", "events");
    static Func<List<(string file, Dict root)>, Dict> Event(string id) => roots => Events(roots).First(e => Sv.S(e, "id") == id);
    static Dict Voice(Dict card) => DataFile.Objects(card, "voices")[0];
    static Dict Effects(Dict card) => Sv.D(DataFile.Objects(card, "options")[0], "effects");
}
