using System.Collections.Generic;
using System.Linq;
using IronCoffin.Core;
using IronCoffin.Phase2;

namespace IronCoffin.Tests.Soak;

/// <summary>What is done with the trays out of the Loaf Hall: everything carried home and hidden from 58-STERILE / half left for the next crew and the
/// rest eaten where the terminal can see / everything carried home and then burned as ordered / nobody goes aboard her.</summary>
public enum Harvest { TakeAll, LeaveHalf, Burn, Refuse }

/// <summary>One run of the big soak (v0.35): who plays it, how many are aboard from the first day, which Hale, whether the terminal comes out, what becomes of the loaf
/// and of the surgeon. A block of 108 is every tier x stance x crew x Hale x terminal once; loaf and surgeon are dealt evenly over those. Runs that differ only
/// in the head count, the Hale or the terminal have the same map and dice, so that what differs in the result is the thing itself.</summary>
public sealed class SoakCase
{
    public const int Block = 108;
    public static readonly int[] Sizes = { 11, 15, 20 };
    static readonly string[] Beliefs = { "Every life counts", "Orders are sacred", "Machines don't lie", "Command abandoned us", "Fair shares for all" };

    public int Index, Dice, Crew = 11;
    public Tier Tier;
    public Stance Stance;
    public bool Female, Shut;
    public Harvest Loaf;
    /// <summary>What is done with Medical Post 7: 0 = go on trading, 1 = turn the cold off, 2 = make him listen.</summary>
    public int Surgeon;
    readonly Dictionary<string, string[]> _wants = new();

    public static SoakCase Of(int i)
    {
        int set = i / Block, n = i % Block, crew = n / 9 % 3, hale = n / 27 % 2, dark = n / 54;
        var c = new SoakCase
        {
            Index = i, Dice = set * 9 + n % 9, Tier = (Tier)(n % 3), Stance = (Stance)(n / 3 % 3), Crew = Sizes[crew], Female = hale == 1, Shut = dark == 1,
            Loaf = (Harvest)((n % 3 + n / 3 % 3 * 2 + crew + hale * 2 + dark + set) % 4), Surgeon = (n % 3 + n / 3 % 3 + crew + hale + set) % 3,
        };
        c.Decide();
        return c;
    }

    /// <summary>How each of the cards that matter here is answered: the start of the label wanted, best first.</summary>
    void Decide()
    {
        bool go = Loaf != Harvest.Refuse;
        foreach (string id in new[] { "rig_sighting", "rig_again" }) _wants[id] = go ? new[] { "GO ABOARD" } : new[] { "WALK ROUND", "LET HER GO" };
        _wants["rig_warning"] = new[] { "MASKS ON" }; _wants["rig_lock"] = new[] { "KNOCK" }; _wants["rig_rook"] = new[] { "PUT THE NOTEBOOK", "TAKE THE CARD" };
        _wants["rig_hall"] = new[] { Loaf == Harvest.LeaveHalf ? "TAKE THE TRAYS" : "TAKE CAPS" };
        _wants["rig_sterile"] = new[] { Loaf switch { Harvest.Burn => "BURN", Harvest.LeaveHalf => "SIT DOWN", _ => "MOVE THE TRAYS" } };
        _wants["aegis_vote"] = new[] { Shut ? "SHUT" : "NO." };
        _wants["aegis_vote_again"] = new[] { Shut ? "SHUT" : "PUT THE JAR" };
        // a careful player goes by the sheet; somebody new to it loses patience at the fourth drawer
        for (int d = 1; d <= Phase2.Shutdown.Drawers; d++)
            _wants["drawer_" + d] = Tier == Tier.Novice && d >= 4 ? new[] { "TEAR", "PULL" } : new[] { "PULL", "SHOUT", "READ", "STOP THE COUNTER", "PROMISE", "TELL IT WHAT DAY" };
        _wants["ward_call"] = _wants["ward_again"] = new[] { "SEND DOWN", "STAND THE HULL" };
        _wants["ward_books"] = new[] { Surgeon == 0 ? "HE KEEPS" : "ASK HIM" };
        _wants["ward_bells"] = new[] { "ASK WHO" };
        _wants["ward_back"] = _wants["ward_last_door"] = new[] { "TAKE THE KEY" };
        _wants["ward_porters"] = new[] { "READ THE LABELS" };
        _wants["ward_jars"] = new[] { Surgeon switch { 0 => "SHUT THE DOOR", 1 => "TURN THE COLD OFF", _ => "LEAVE THE VALVE" } };
        _wants["ward_face"] = new[] { "PUT THE HEADSET", "ASK HIM WHO WHITLOCK", "SAY THAT IT IS LATE" };
        _wants["ward_ask"] = new[] { "'ASK THEM", "'I DO NOT KNOW" };
        _wants["ward_new_bed"] = new[] { "KEEP IT" }; _wants["ward_rounds"] = new[] { "LET HIM RING" };
    }

    /// <summary>The option this case takes on that card, or -1 when it has no opinion.</summary>
    public int Pick(GameEvent card)
    {
        if (!_wants.TryGetValue(card.Id, out var want) || card.After) return -1;
        foreach (string w in want)
            for (int i = 0; i < card.Options.Count; i++) if (card.Options[i].Enabled && card.Options[i].Label.StartsWith(w)) return i;
        return -1;
    }

    /// <summary>Whoever is aboard beyond the eleven who are written: borrowed bodies, with beliefs dealt round so that a vote is not decided by them.</summary>
    public IEnumerable<CrewMember> Extras()
    {
        int i = 0;
        foreach (var c in CapTests.Strangers().Take(Crew - Sizes[0])) { c.Belief = Beliefs[i++ % Beliefs.Length]; yield return c; }
    }
}
