using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Away;
using IronCoffin.Phase2;
using IronCoffin.Core;
using Dict = Godot.Collections.Dictionary;

namespace IronCoffin.Phase2
{
    public sealed partial class TankSim
    {
        Expeditions _away;
        /// <summary>Going off the hull on foot (v0.34): whether it is allowed yet, who is down there now, which machines never came back.</summary>
        public Expeditions Away => _away ??= new Expeditions(this);
    }
}

namespace IronCoffin.Away
{
    /// <summary>The hull's side of an expedition: open or not, the party that is out, and what is done when nobody is there to watch them go.
    /// Open once the Commander has gone aboard the Small Mercy for her people (flag <c>away_open</c>); until then every place off the hull is a card, as before.</summary>
    public sealed class Expeditions
    {
        public const string OpenFlag = "away_open";
        /// <summary>For the checks and the pictures: no need to play the rescue first.</summary>
        public static bool StartsOpen;
        readonly TankSim _s;
        /// <summary>The party that is off the hull, else null.</summary>
        public AwayRun Run;
        /// <summary>Machines that were lost or spent. They are not aboard, and nothing brings them back.</summary>
        public readonly HashSet<string> Gone = new();
        public int Trips;
        /// <summary>The place an option has just sent a party to, until the scene has taken it up.</summary>
        public string Pending = "";
        /// <summary>The scene, when there is one and it shows such things: true = it will play this place out. Nobody listening = it is settled on paper.</summary>
        public System.Func<string, bool> Launch;

        public Expeditions(TankSim s) => _s = s;
        public bool Open => StartsOpen || _s.Story.Has(OpenFlag);

        /// <summary>An option on a card sends a party to a place. Returns what is added to the card's outcome.</summary>
        public string Ask(string site)
        {
            if (AwayData.Site(site) is not { } def) return "";
            if (Open && Launch != null && Launch(site)) { Pending = site; return ""; }
            return Auto(def);
        }

        /// <summary>Nobody watches: they go down, do the plain thing at every stop, and come back with what the place is known to give.</summary>
        public string Auto(SiteDef site)
        {
            Trips++;
            Effects.Apply(_s, site.Auto);
            _s.Story.Flags.Add("away_been_" + site.Id);
            return "\n\n" + _s.Fill(site.AutoText != "" ? site.AutoText : AwayData.Line("auto"));
        }

        static int Stable(string text) => text.Aggregate(17, (h, ch) => unchecked(h * 31 + ch));

        /// <summary>The lift goes down with this sheet. `card` = the story's own card that is waiting for them inside, if that is why they go.</summary>
        public AwayRun Begin(SiteDef site, List<Loadout> sheet, string card = "")
        {
            Trips++;
            Pending = "";
            var dice = new Dice(unchecked(Stable(site.Id) * 7919 + _s.Day * 104729 + Trips * 613 + _s.March.RunSeed));
            return Run = new AwayRun(_s, site, Kitting.Issue(_s, sheet), dice, card);
        }

        public Dict Capture()
        {
            var d = new Dict { ["gone"] = Sv.Strings(Gone), ["trips"] = Trips };
            if (Run != null && Run.Stage != AwayStage.Over) d["run"] = Run.Capture();
            return d;
        }

        public void Restore(Dict d)
        {
            Gone.Clear(); Gone.UnionWith(Sv.Strings(d, "gone"));
            Trips = Sv.I(d, "trips");
            Pending = "";
            Run = d.ContainsKey("run") ? AwayRun.Restore(_s, d["run"].AsGodotDictionary()) : null;
        }
    }

    public sealed partial class AwayRun
    {
        public Dict Capture()
        {
            if (Fight != null) foreach (var u in Fight.Units.Where(u => u.Ours)) u.M.Body.Pos = u.At; // where they stand is where the fight has put them
            return new()
        {
            ["site"] = Site.Id, ["room"] = RoomIndex, ["done"] = Sv.Strings(Done), ["marks"] = Sv.Strings(Marks), ["stage"] = (int)Stage, ["node"] = Node?.Id ?? "", ["card"] = Card,
            ["beats"] = Beats, ["fights"] = Fights, ["air"] = AirUsed, ["warned"] = _warned, ["leaving"] = _leaving, ["forced"] = _forced, ["seed"] = Dice.Seed, ["thrown"] = Dice.Thrown,
            ["log"] = Sv.Strings(Log.TakeLast(40)), ["party"] = new Godot.Collections.Array(Party.Select(m => (Variant)m.Capture())), ["fight"] = Fight?.Capture() ?? new Dict(),
        };
        }

        /// <summary>The same party in the same place with the same dice. Null when the place or the people are no longer there to be put back.</summary>
        public static AwayRun Restore(TankSim s, Dict d)
        {
            if (AwayData.Site(Sv.S(d, "site")) is not { } site) return null;
            var party = DataFile.Objects(d, "party").Select(x => Member.Restore(s, x)).Where(m => m != null).ToList();
            if (party.Count == 0) return null;
            var run = new AwayRun(s, site, party, new Dice(Sv.I(d, "seed"), Sv.I(d, "thrown")), Sv.S(d, "card"));
            run.Log.Clear(); run.Log.AddRange(Sv.Strings(d, "log"));
            run.RoomIndex = Mathf.Clamp(Sv.I(d, "room"), 0, site.Rooms.Count - 1);
            run.Done.UnionWith(Sv.Strings(d, "done")); run.Marks.UnionWith(Sv.Strings(d, "marks"));
            run.Stage = (AwayStage)Sv.I(d, "stage");
            string node = Sv.S(d, "node");
            run.Node = node == "_air" ? run.Air() : site.Nodes.FirstOrDefault(n => n.Id == node);
            run.Beats = Sv.I(d, "beats"); run.Fights = Sv.I(d, "fights"); run.AirUsed = Sv.F(d, "air"); run._warned = Sv.B(d, "warned"); run._leaving = Sv.B(d, "leaving"); run._forced = Sv.S(d, "forced");
            foreach (var (m, x) in party.Zip(DataFile.Objects(d, "party"))) if (x.ContainsKey("at")) { var a = x["at"].AsGodotArray(); m.Body.Pos = new Vector2(a[0].AsSingle(), a[1].AsSingle()); }
            var f = Sv.D(d, "fight");
            if (run.Stage == AwayStage.Fight && site.Fight(Sv.S(f, "id")) is { } def && site.Room(def.Room) is { } room)
            {
                var ids = Sv.Strings(f, "ours").ToList();
                run.Fight = new Skirmish(def, room, ids.Select(id => party.FirstOrDefault(m => m.Id == id)).Where(m => m != null).ToList(), run.Dice, false);
                run.Fight.Restore(f);
            }
            else if (run.Stage == AwayStage.Fight) run.Stage = AwayStage.Walk;
            return run;
        }
    }
}
