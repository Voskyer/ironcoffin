using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace IronCoffin.Phase2;

/// <summary>A piece of a text that is only there if something holds (v0.32): `{if rig_boarded&!rook_confined|The words.}`. Tests are the ones of
/// `requires`, joined by &amp;, and all of them must hold. Names in curly brackets may stand inside; another `{if` may not.</summary>
public static class Inline
{
    static readonly Regex Part = new(@"\{if ([^|{}]+)\|((?:[^{}]|\{[a-z_0-9]+\})*)\}", RegexOptions.Compiled);

    public static string Read(string text, TankSim s) => text.Contains("{if ") ? Part.Replace(text, m => Conditions.All(Tests(m), s) ? m.Groups[2].Value : "") : text;
    static string[] Tests(Match m) => m.Groups[1].Value.Split('&');

    /// <summary>For the proof-reader: the text with every piece left in and the marks taken off, and each test that is asked.</summary>
    public static string Open(string text) => Part.Replace(text, m => m.Groups[2].Value);
    public static IEnumerable<string> Asked(string text) => Part.Matches(text).SelectMany(Tests);
}
