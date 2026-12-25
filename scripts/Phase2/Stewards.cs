using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>Offline in the bays -> obedient -> snide log entries -> meddling with stores -> sealing bulkheads and sabotage.</summary>
public enum StewardStage { Offline, Docile, Logging, Interfering, Lockdown }

/// <summary>The two Stewards: dormant until found, then a workforce whose loyalty follows Command Compliance.
/// The stage moves one step a day, so the player always sees the next one coming.</summary>
public sealed partial class TankSim
{
    public const float LoggingBelow = 40f, InterferingBelow = 30f, LockdownBelow = 20f;
    public static readonly string[] Lockable = { "radar", "radio", "replicator", "medbay", "coolant" };

    public bool StewardsKnown => Story.Has("stewards_discovered");
    public bool StewardLinkCut => Story.Has("steward_link_cut") || Dark; // with the terminal out there is nothing at the other end of the cable
    public string StewardState => Story.Stage switch
    {
        StewardStage.Offline => "OFFLINE", StewardStage.Docile => "DOCILE", StewardStage.Logging => "WATCHFUL",
        StewardStage.Interfering => "INTERFERING", _ => "ROGUE",
    };
    public bool StewardsCalm => Story.Stage <= StewardStage.Docile;
    public bool StewardsObeyCommander => Story.Stage != StewardStage.Lockdown;

    /// <summary>Where the Stewards are heading, from Compliance less any extra pressure.</summary>
    public StewardStage StewardTarget
    {
        get
        {
            if (StewardLinkCut) return StewardStage.Docile;
            float eff = Compliance - Story.Pressure;
            return eff >= LoggingBelow ? StewardStage.Docile : eff >= InterferingBelow ? StewardStage.Logging
                : eff >= LockdownBelow ? StewardStage.Interfering : StewardStage.Lockdown;
        }
    }

    public void DiscoverStewards()
    {
        if (!Story.Flags.Add("stewards_discovered")) return;
        Story.Flags.Add("steward_reaction_due");
        Say("Two STEWARDS are bolted into the bays on Deck 3. Nobody told you they were aboard.");
    }

    public void ActivateStewards()
    {
        DiscoverStewards();
        Story.Flags.Add("stewards_activated");
        if (Story.Stage != StewardStage.Offline) return;
        foreach (var s in Stewards) { s.Deactivated = false; s.Dormant = false; s.Battery = Mathf.Max(s.Battery, 70f); }
        Story.Stage = StewardStage.Docile;
        Say("CANTOR and WARDEN are awake. CANTOR asks for an order. WARDEN asks how everyone slept.");
        foreach (var p in StewardData.All) FileRecord("LOG", "unit_" + p.Id, "BAY NAMEPLATE", $"{p.Name}: {p.Doctrine}", p.Origin, p.Voice);
    }

    public void SleepStewards()
    {
        DiscoverStewards();
        foreach (var s in Stewards) { s.Deactivated = true; s.Zone = Zone.OffDuty; s.Forced = null; s.Stop(); }
        Story.Stage = StewardStage.Offline;
    }

    /// <summary>Pull the control cable: they answer to the Commander for good, and A.E.G.I.S. never forgets it.</summary>
    public void CutStewardLink()
    {
        Story.Flags.Add("steward_link_cut");
        ActivateStewards();
        Story.Stage = StewardStage.Docile;
        Story.Locked.Clear();
    }

    /// <summary>Start of the day: move one stage towards the target, then act on it. Returns the lines for the morning terminal.</summary>
    public List<string> StewardMorning()
    {
        var said = new List<string>();
        Story.Locked.Clear();
        Story.Pressure = Mathf.Max(0f, Story.Pressure - 2f);
        var target = StewardTarget;
        if (Story.Stage == StewardStage.Offline)
        {
            // left asleep, they are A.E.G.I.S.'s reserve: it starts them itself once it stops trusting the Commander
            if (Day >= 4 && target >= StewardStage.Interfering && !StewardLinkCut)
            {
                bool secret = !StewardsKnown;
                ActivateStewards();
                Story.Stage = StewardStage.Logging;
                Story.Flags.Add("stewards_remote_started");
                said.Add(secret ? "REMOTE START, DECK 3. TWO UNITS ONLINE. THE COMMANDER WAS NOT INFORMED BECAUSE THE COMMANDER WAS NOT COMPLIANT."
                                : "REMOTE START, DECK 3. YOUR DECISION TO LEAVE THE UNITS DORMANT HAS BEEN CORRECTED.");
            }
            return said;
        }
        if (target > Story.Stage) Story.Stage++;
        else if (target < Story.Stage) Story.Stage--;
        said.AddRange(MindsMorning());
        if (StewardLinkCut || Story.Stage < StewardStage.Logging || Stewards.All(s => s.Dormant)) return said;

        var act = StoryData.StewardAct(this, Story.Stage);
        if (Story.Stage == StewardStage.Lockdown)
        {
            var open = Lockable.ToList();
            Story.Locked.Add(open[(int)(Roll() * open.Count) % open.Count]);
        }
        if (act == null) return said;
        said.Add(Fill(act.Text));
        Effects.Apply(this, act.Effects);
        Overnight.Add("steward");
        return said;
    }

    void ResolveStewards()
    {
        foreach (var s in Stewards.Where(s => !s.Deactivated))
        {
            bool docked = s.OnStation && s.AssignedStation is "bay1" or "bay2";
            if (s.Battery < 25f && s.Zone != Zone.OffDuty && s.Forced == null && ObeysCommander(s))
            {
                s.Zone = Zone.OffDuty;
                Say($"{s.Name}: battery {s.Battery:0}%. It has gone back to its bay to charge.");
            }
            if (docked && !SilentRunning) { s.Battery += 35f; s.Oil += 10f; }
            else { s.Battery -= s.OnStation ? 6f : 3f; s.Oil -= 2f; }
            s.Battery = Mathf.Clamp(s.Battery, 0f, 100f);
            s.Oil = Mathf.Clamp(s.Oil, 0f, 100f);
            bool was = s.Dormant;
            s.Dormant = s.Battery <= 0f;
            if (s.Dormant && !was) { s.Stop(); s.OnStation = false; }
            if (!was && (s.Dormant || (s.Battery < 15f && s.Battery + 6f >= 15f)))
            {
                Events.Enqueue(StewardAnomalyEvent(s));
                Overnight.Add("steward");
            }
        }
        if (Story.Stage == StewardStage.Lockdown && !_sabotagedToday && Roll() < 0.5)
        {
            _sabotagedToday = true;
            var actor = Stewards.FirstOrDefault(s => !s.Dormant && !s.Deactivated);
            if (actor != null) { Events.Enqueue(SabotageEvent(actor)); Overnight.Add("steward"); }
        }
    }

    public bool SwapStewardBattery(CrewMember s)
    {
        if (Batteries < 1f || !s.IsSteward || s.Deactivated) return false;
        Batteries -= 1f;
        s.Battery = 100f;
        s.Oil = Mathf.Min(100f, s.Oil + 30f);
        s.Dormant = false;
        Say($"Fresh battery slotted into {s.Name}. Its optics flicker back on.");
        return true;
    }
}
