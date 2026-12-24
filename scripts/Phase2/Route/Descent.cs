using System.Collections.Generic;
using System.Linq;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>The end of the descent (v0.29). The nine circles are ordinary missions (data/missions/missions_descent.json); what is special is only
/// the last card: an option at Zero Point carries the effect `"finale": "<ending id>"`, the ending is filed, and one more card says how it came out
/// and lets the Commander stop there or keep walking on standing orders. Nothing here ends the run by itself (lock 14).</summary>
public sealed partial class TankSim
{
    public const string DescentDone = "descent_done";
    /// <summary>Set by the scene: the Commander chose to stop at the end of the descent.</summary>
    public System.Action OnLeave;
    /// <summary>The ending the descent came to, or "".</summary>
    public string FinaleId => StoryData.Endings.LastOrDefault(e => e.Final && Story.Has("end_" + e.Id))?.Id ?? "";

    static List<(string[] requires, string text)> _afterwords;
    /// <summary>Lines added to the last card for things done on the way down (`afterwords` in data/story/endings.json).</summary>
    public static List<(string[] requires, string text)> Afterwords => _afterwords ??= DataFile.Files(StoryData.StoryDir, new List<string>()).Select(f => f.root).Where(r => r.ContainsKey("afterwords"))
        .SelectMany(r => DataFile.Objects(r, "afterwords")).Select(a => (DataFile.Strings(a, "requires"), Sv.S(a, "text"))).ToList();

    /// <summary>File the ending and put the last card behind whatever is open now.</summary>
    public void Finale(string id)
    {
        if (StoryData.Endings.FirstOrDefault(e => e.Id == id) is not { } end || Story.Has(DescentDone)) return;
        Story.Flags.Add("end_" + end.Id);
        Story.Flags.Add(DescentDone);
        FileRecord("OUTCOME", end.Id, Lore.Designation, end.Title, end.Text, end.Claim, end.Note);
        Account.Write(this);
        Overnight.Add("finale");
        Events.Enqueue(FinaleCard(end));
    }

    public GameEvent FinaleCard(Ending end)
    {
        int alive = Humans.Count(h => h.Health > 0f), guests = Passengers.Count();
        string tally = $"DAY {Day}   {March.Done.Count} MISSIONS   {alive} OF THE CREW ALIVE{(guests > 0 ? $"   {guests} TAKEN IN" : "")}   HULL {Hull:0}%   STANDING: {Story.TrackLabel}";
        // what was done on the way down is said once more, in a line each: four at most
        var also = Afterwords.Where(a => Conditions.All(a.requires, this)).Take(4).Select(a => Fill(a.text)).ToList();
        string more = also.Count > 0 ? "\n\n" + string.Join(" ", also) : "";
        var card = new GameEvent { Kind = "finale", Title = RouteData.Line("finale_title") + ": " + Fill(end.Title).ToUpperInvariant(), Body = $"{Fill(end.Epilogue)}{more}\n\n{tally}\n\n{RouteData.Line("finale_note")}" };
        card.Add(RouteData.Line("finale_leave"), () => { OnLeave?.Invoke(); return ""; }, RouteData.Line("finale_leave_hint"), OnLeave != null);
        card.Add(RouteData.Line("finale_stay"), () => "", RouteData.Line("finale_stay_hint"));
        return card;
    }
}
