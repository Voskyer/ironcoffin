using System.Linq;
using Godot;
using Godot.Collections;
using IronCoffin.Phase2;

namespace IronCoffin.Core;

/// <summary>One save slot at user://savegame.json. Phase 2 only (the scramble is 90 seconds; there is nothing to resume).
/// Written automatically at the start of every day and by SAVE in the pause menu. CONTINUE on the main menu loads it.
/// The file is plain JSON built from Godot dictionaries: no reflection, so it survives an exported build.</summary>
public static class SaveGame
{
    public const int Version = 9;
    public static string Path = "user://savegame.json";
    public static string LastError = "";

    // ---------- file ----------
    public static bool Write(TankScene tank)
    {
        if (!tank.Cycle.CanSave) { LastError = "Saving waits until the watch has resolved."; return false; }
        var root = new Dictionary
        {
            ["version"] = Version, ["saved"] = Time.GetDatetimeStringFromSystem(), ["day"] = tank.Sim.Day,
            ["phase"] = tank.Cycle.SavedPhase.ToString(), ["run"] = CaptureRun(tank.Run), ["tank"] = tank.Capture(),
        };
        string tmp = Path + ".tmp";
        using (var f = FileAccess.Open(tmp, FileAccess.ModeFlags.Write))
        {
            if (f == null) { LastError = "Could not write the save file: " + FileAccess.GetOpenError(); return false; }
            f.StoreString(Json.Stringify(root, "\t", false, true));
        }
        var err = DirAccess.RenameAbsolute(tmp, Path);
        LastError = err == Error.Ok ? "" : "Could not replace the save file: " + err;
        return err == Error.Ok;
    }

    /// <summary>The save, or null if there is none or it cannot be trusted (wrong version, damaged, missing parts).</summary>
    public static Dictionary Read()
    {
        if (!FileAccess.FileExists(Path)) { LastError = "No save file."; return null; }
        var json = new Json();
        if (json.Parse(FileAccess.GetFileAsString(Path)) != Error.Ok || json.Data.VariantType != Variant.Type.Dictionary) { LastError = "Save file is not readable."; return null; }
        var d = json.Data.AsGodotDictionary();
        if (Sv.I(d, "version") != Version) { LastError = "Save file is from another version."; return null; }
        foreach (var key in new[] { "run", "tank" })
            if (!d.ContainsKey(key) || d[key].VariantType != Variant.Type.Dictionary) { LastError = $"Save file has no '{key}' section."; return null; }
        var run = Sv.D(d, "run");
        var tank = Sv.D(d, "tank");
        bool whole = run.ContainsKey("commander") && run.ContainsKey("crew") && tank.ContainsKey("sim") && tank.ContainsKey("aegis")
                     && tank.ContainsKey("cycle") && tank.ContainsKey("stewards") && Sv.I(d, "day") >= 1
                     && System.Enum.TryParse<DayPhase>(Sv.S(d, "phase"), out var phase) && DayCycle.Savable(phase);
        LastError = whole ? "" : "Save file is incomplete.";
        return whole ? d : null;
    }

    public static bool HasValidSave => Read() != null;
    public static string Describe(Dictionary d) => d == null ? "NO RECORD" : $"DAY {Sv.I(d, "day")}  {Sv.S(d, "phase").ToUpper()}  //  {Sv.S(d, "saved").Replace("T", " ")}";
    public static void Delete() { if (FileAccess.FileExists(Path)) DirAccess.RemoveAbsolute(Path); }

    // ---------- people ----------
    public static Dictionary CaptureCrew(CrewMember c)
    {
        var d = new Dictionary
        {
            ["id"] = c.Id, ["status"] = (int)c.Status, ["stress"] = c.Stress, ["health"] = c.Health,
            ["zone"] = (int)c.Zone, ["forced"] = c.Forced ?? "", ["station"] = c.AssignedStation ?? "", ["on_station"] = c.OnStation,
            ["hunger"] = c.Hunger, ["thirst"] = c.Thirst, ["fatigue"] = c.Fatigue, ["hygiene"] = c.Hygiene,
            ["trust"] = c.Trust, ["resentment"] = c.Resentment, ["food"] = (int)c.Food, ["water"] = (int)c.Water,
            ["shift"] = (int)c.Shift, ["activity"] = (int)c.Activity, ["showered"] = c.ShoweredToday,
            ["battery"] = c.Battery, ["oil"] = c.Oil, ["dormant"] = c.Dormant, ["deactivated"] = c.Deactivated,
            ["x"] = c.Pos.X, ["y"] = c.Pos.Y, ["deck"] = c.Deck, ["facing"] = (int)c.Facing, ["uniform"] = c.Uniform,
        };
        if (c.Post is { } p) d["post"] = Sv.Pos(p);
        if (c.Destination is { } to) d["dest"] = Sv.Pos(to);
        return d;
    }

    public static void ApplyCrew(CrewMember c, Dictionary d)
    {
        c.Status = (CrewStatus)Sv.I(d, "status");
        c.Stress = Sv.F(d, "stress"); c.Health = Sv.F(d, "health");
        c.AssignedStation = Sv.S(d, "station") is { Length: > 0 } s ? s : null;
        c.Zone = (Zone)Mathf.Clamp(Sv.I(d, "zone", (int)c.Zone), 0, 3);
        c.Forced = Sv.S(d, "forced") is { Length: > 0 } f ? f : null;
        c.OnStation = Sv.B(d, "on_station");
        c.Hunger = Sv.F(d, "hunger"); c.Thirst = Sv.F(d, "thirst"); c.Fatigue = Sv.F(d, "fatigue"); c.Hygiene = Sv.F(d, "hygiene");
        c.Trust = Sv.F(d, "trust"); c.Resentment = Sv.F(d, "resentment");
        c.Food = (Share)Sv.I(d, "food"); c.Water = (Share)Sv.I(d, "water");
        c.Shift = (ShiftKind)Sv.I(d, "shift"); c.Activity = (Activity)Sv.I(d, "activity"); c.ShoweredToday = Sv.B(d, "showered");
        c.Battery = Sv.F(d, "battery"); c.Oil = Sv.F(d, "oil"); c.Dormant = Sv.B(d, "dormant"); c.Deactivated = Sv.B(d, "deactivated");
        c.Stop();
        c.Deck = Sv.I(d, "deck");
        c.Pos = new Vector2(Sv.F(d, "x"), Sv.F(d, "y"));
        c.Facing = (Facing)Mathf.Clamp(Sv.I(d, "facing"), 0, 3); // older saves have no facing: front view
        c.Uniform = Sv.B(d, "uniform"); // older saves have no such line: they change at the next breakfast
        c.Post = d.ContainsKey("post") ? Sv.Pos(d["post"]) : null;
    }

    public static Dictionary CaptureRun(GameState s)
    {
        var banked = new Dictionary();
        foreach (var (id, n) in s.Banked) banked[id] = n;
        return new Dictionary
        {
            ["commander"] = CaptureCrew(s.Commander), ["hale"] = s.Commander.Gender, ["banked"] = banked,
            ["crew"] = new Array(s.Crew.Select(c => (Variant)CaptureCrew(c))),
        };
    }

    public static GameState RestoreRun(Dictionary root)
    {
        var d = Sv.D(root, "run");
        var s = GameState.NewRun(Sv.S(d, "hale") == "F"); // a save from before the choice has no such line: the Hale it was played with
        s.Phase = GamePhase.Tank;
        ApplyCrew(s.Commander, Sv.D(d, "commander"));
        foreach (var entry in d["crew"].AsGodotArray())
        {
            var rec = entry.AsGodotDictionary();
            if (s.Crew.FirstOrDefault(c => c.Id == Sv.S(rec, "id")) is { } c) ApplyCrew(c, rec);
        }
        foreach (var (id, n) in Sv.D(d, "banked")) s.Banked[id.AsString()] = n.AsInt32();
        return s;
    }
}

/// <summary>Typed reads from parsed JSON (where every number arrives as a double).</summary>
public static class Sv
{
    public static float F(Dictionary d, string k, float fallback = 0f) => d.ContainsKey(k) ? d[k].AsSingle() : fallback;
    public static int I(Dictionary d, string k, int fallback = 0) => d.ContainsKey(k) ? d[k].AsInt32() : fallback;
    public static bool B(Dictionary d, string k) => d.ContainsKey(k) && d[k].AsBool();
    public static string S(Dictionary d, string k, string fallback = "") => d.ContainsKey(k) ? d[k].AsString() : fallback;
    public static Dictionary D(Dictionary d, string k) => d.ContainsKey(k) ? d[k].AsGodotDictionary() : new Dictionary();
    public static System.Collections.Generic.IEnumerable<string> Strings(Dictionary d, string k) =>
        d.ContainsKey(k) ? d[k].AsGodotArray().Select(v => v.AsString()) : Enumerable.Empty<string>();
    public static Array Strings(System.Collections.Generic.IEnumerable<string> items) => new(items.Select(s => (Variant)s));
    public static Array Pos(GridPos p) => new() { p.Deck, p.X, p.Y };
    public static GridPos Pos(Variant v) { var a = v.AsGodotArray(); return new GridPos(a[0].AsInt32(), a[1].AsInt32(), a[2].AsInt32()); }
}
