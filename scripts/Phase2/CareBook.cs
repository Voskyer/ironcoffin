using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>Today's privileges: who has been given a shower, a day's rest or the medic. More than one person can have each, up to its slots.</summary>
public sealed class CareBook
{
    /// <summary>Three stalls, two spare bunk towers, one cot.</summary>
    public static int Slots(CareKind kind) => kind switch { CareKind.Shower => 3, CareKind.Rest => 2, _ => 1 };

    readonly Dictionary<CareKind, List<CrewMember>> _given = new();

    public IReadOnlyList<CrewMember> Of(CareKind kind) => _given.TryGetValue(kind, out var l) ? l : System.Array.Empty<CrewMember>();
    public bool Has(CareKind kind, CrewMember c) => Of(kind).Contains(c);
    public bool Any(CrewMember c) => _given.Values.Any(l => l.Contains(c));
    public int Left(CareKind kind) => Slots(kind) - Of(kind).Count;
    public int Count => _given.Values.Sum(l => l.Count);
    public IEnumerable<(CareKind kind, CrewMember who)> All => _given.OrderBy(k => k.Key).SelectMany(k => k.Value.Select(c => (k.Key, c)));

    /// <summary>Give a slot. With none left, whoever was given the first one loses it.</summary>
    public void Give(CareKind kind, CrewMember c)
    {
        if (Has(kind, c)) return;
        if (!_given.TryGetValue(kind, out var l)) _given[kind] = l = new();
        if (l.Count >= Slots(kind)) l.RemoveAt(0);
        l.Add(c);
    }

    public void Take(CareKind kind, CrewMember c) { if (_given.TryGetValue(kind, out var l)) l.Remove(c); }
    public void Drop(CrewMember c) { foreach (var l in _given.Values) l.Remove(c); }
    public void Clear() => _given.Clear();
}
