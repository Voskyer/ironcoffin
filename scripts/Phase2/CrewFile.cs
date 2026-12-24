using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>The personnel dossier on the deck: whose file is open, and the Commander stopping to talk to them.</summary>
public partial class TankScene
{
    /// <summary>Whose dossier is open (null = closed).</summary>
    public CrewMember FileOn { get; private set; }
    /// <summary>What they last said while this file has been open, or "".</summary>
    public string FileReply { get; private set; } = "";

    /// <summary>Everyone with a file to open, in the order of the crew strip. A Steward nobody has found is not on the list.</summary>
    List<CrewMember> Files => Crew.Where(Shown).ToList();

    /// <summary>What is being said out loud right now, for the portraits and the table (null = nobody is talking).</summary>
    public Speech Voice { get; private set; }
    public Speech VoiceOf(CrewMember c) => Voice?.Who == c ? Voice : null;
    public void Speak(CrewMember who, string text, bool silent = false) => Voice = new Speech(who, text, silent);

    /// <summary>Open somebody's file and select them (a click on their portrait, or [F]). It never closes a file that is already open: the shade, [Enter] and [F] do that.</summary>
    public void OpenFile(CrewMember c)
    {
        if (c == null || !Shown(c)) return;
        if (Cycle.Phase is not (DayPhase.Briefing or DayPhase.Planning or DayPhase.Resolving or DayPhase.Action)) { Refuse("The files open once this has been dealt with."); return; }
        if (FileOn == c) return;
        CareOpen = RadioOpen = DutyOpen = GunsOpen = LogOpen = PlanOpen = LabOpen = RouteOpen = IntercomOpen = false;
        CloseScope();
        Select(c);
        FileOn = c;
        FileReply = "";
        if (Cycle.Phase != DayPhase.Briefing) Voice = null;
        Sfx?.Play("toggle", -6f);
    }

    public void CloseFile()
    {
        if (FileOn != null && Voice?.Who == FileOn && FileReply != "") Voice = null;
        FileOn = null;
        FileReply = "";
    }

    /// <summary>Next or previous person in the crew strip.</summary>
    public void TurnFile(int step)
    {
        var all = Files;
        if (FileOn == null || all.Count == 0) return;
        FileOn = all[(all.IndexOf(FileOn) + step + all.Count) % all.Count];
        FileReply = "";
        Voice = null;
        Sfx?.Play("click");
    }

    /// <summary>What someone is doing, in a word or two.</summary>
    public string Doing(CrewMember c)
    {
        if (c.IsDead) return "DEAD";
        if (c.Deactivated) return "SWITCHED OFF";
        if (c.Dormant) return "BATTERY FLAT";
        if (c.IsSteward && c.Zone == Zone.OffDuty && c.Forced == null) return c.IsMoving ? "> ITS BAY" : "IN ITS BAY";
        if (c.IsHuman && !Planning && !c.OnStation && c.Post == null) return c.Activity.Label();
        string post = c.AssignedStation == null ? c.Zone == Zone.OffDuty || c.IsHuman && !Sim.OnShift(c, Planning ? 0 : Sim.Watch) ? "RESTING" : "ON ROUNDS" : StationById(c.AssignedStation).Name;
        return (c.Forced != null ? "! " : c.CalledOut ? "CALLED: " : c.IsMoving && c.Post != null ? "> " : "") + post;
    }

    /// <summary>Why nobody can be talked to at the moment, or null.</summary>
    public string TalkRefusal(CrewMember c) => TalkBook.Silent(Sim, c) ?? (Cycle.Phase == DayPhase.Briefing ? "The whole table is listening. Talk to them alone once the day is being planned." : !AtInstruments ? "Not now. Something else wants your answer first." : !Planning && c.Activity == Activity.Sleeping ? "Asleep. Let them have it." : null);

    /// <summary>Raise a subject with the person whose file is open. False if it was refused.</summary>
    public bool Talk(string subject)
    {
        if (FileOn == null || TalkRefusal(FileOn) != null) return false;
        if (Sim.Talks.Ask(Sim, FileOn, subject) is not { } said) { Sfx?.Play("denied"); return false; }
        FileReply = said;
        Speak(FileOn, said, silent: FileOn.IsCommander);
        Sfx?.Play("print", -12f);
        return true;
    }

    /// <summary>The keys while a file is open: 1-9 talk, left and right turn the page, Enter or F closes.</summary>
    bool FileKey(Key k)
    {
        if (FileOn == null) return false;
        if (k is >= Key.Key1 and <= Key.Key9)
        {
            var on = CrewTalk.For(Sim, FileOn).ToList();
            int n = (int)(k - Key.Key1);
            if (n < on.Count) Talk(on[n].Id);
        }
        else if (k is Key.Left or Key.Right) TurnFile(k == Key.Left ? -1 : 1);
        else if (k is Key.Enter or Key.KpEnter or Key.F) CloseFile();
        return true;
    }
}
