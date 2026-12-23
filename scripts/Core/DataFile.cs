using System.Collections.Generic;
using System.Linq;
using Godot;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Core;

/// <summary>Reads the writing out of res://data/. Every .json file in a folder is loaded; each holds one or more named lists.</summary>
public static class DataFile
{
    /// <summary>Every object in the list called `key`, across all files of a folder. Problems are added to `errors`.</summary>
    public static List<(string file, Dict entry)> List(string dir, string key, List<string> errors)
    {
        var found = new List<(string, Dict)>();
        foreach (var (file, root) in Files(dir, errors))
        {
            if (!root.ContainsKey(key)) continue;
            if (root[key].VariantType != Variant.Type.Array) { errors.Add($"{file}: \"{key}\" must be a list"); continue; }
            foreach (var v in root[key].AsGodotArray())
            {
                if (v.VariantType == Variant.Type.Dictionary) found.Add((file, v.AsGodotDictionary()));
                else errors.Add($"{file}: every entry of \"{key}\" must be an object");
            }
        }
        if (found.Count == 0) errors.Add($"{dir}: no \"{key}\" entries found");
        return found;
    }

    public static IEnumerable<(string file, Dict root)> Files(string dir, List<string> errors)
    {
        foreach (var file in DirAccess.GetFilesAt(dir).Where(f => f.EndsWith(".json")).OrderBy(f => f, System.StringComparer.Ordinal))
        {
            var json = new Json();
            if (json.Parse(FileAccess.GetFileAsString(dir + file)) != Error.Ok)
                errors.Add($"{file}: not valid JSON (line {json.GetErrorLine()}: {json.GetErrorMessage()})");
            else if (json.Data.VariantType != Variant.Type.Dictionary) errors.Add($"{file}: the top level must be an object");
            else yield return (dir + file, json.Data.AsGodotDictionary());
        }
    }

    /// <summary>One file that is an object by itself.</summary>
    public static Dict Read(string path, List<string> errors)
    {
        var json = new Json();
        if (json.Parse(FileAccess.GetFileAsString(path)) == Error.Ok && json.Data.VariantType == Variant.Type.Dictionary) return json.Data.AsGodotDictionary();
        errors.Add($"{path}: not a valid JSON object (line {json.GetErrorLine()}: {json.GetErrorMessage()})");
        return new Dict();
    }

    public static string[] Strings(Dict d, string key) => Sv.Strings(d, key).ToArray();

    public static List<Dict> Objects(Dict d, string key) => !d.ContainsKey(key) ? new() : d[key].AsGodotArray().Select(v => v.AsGodotDictionary()).ToList();
}
