using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

/// <summary>Builders for the decision modals raised while a day resolves.</summary>
public sealed partial class TankSim
{
    GameEvent ContactEvent()
    {
        var t = Threat;
        var e = RadarOnline
            ? new GameEvent { Kind = "contact", Title = "RADAR CONTACT",
                Body = $"{WatchName}: the radar operator calls a contact.\nProfile: {t.Kind}. Bearing {t.Bearing:000}, range {t.Distance:0}.\nNoise {Noise:0}. It hunts by sound.{(GunTable.ClassNote(t.Kind) is { Length: > 0 } note ? "\n" + note : "")}" }
            : new GameEvent { Kind = "contact", Title = "SOMETHING OUTSIDE",
                Body = $"{WatchName}: a long scrape runs down the outer hull, then stops.\n{(RadarJammed ? "The radar shows nothing but snow." : "Radar is dark.")} You have no idea what it is or where it went." };
        LongRange(e.Add("FIRE MAIN GUN", Fire, FireHint, CanFire));
        e.Add("GO SILENT", () => { SetSilentRunning(true); return "All hands: silent running. Lights out."; }, "Power, radar and guns off. Cold.", !SilentRunning);
        e.Add("HOLD POSITION", () => "Holding. Everyone listens to the hull.", "Do nothing for now.");
        return e;
    }

    GameEvent HullImpactEvent() => CloseIn(new GameEvent
    {
        Kind = "impact", Title = "HULL IMPACT",
        Body = $"THUD. THUD. Something is ON the Pale Anchor.\nHull integrity {Hull:0}%. The crew are staring at the ceiling.",
    }
    .Add("FIRE MAIN GUN", Fire, FireHint, CanFire)
    .Add("GO SILENT", () => { SetSilentRunning(true); NoiseSpike = 0f; return "Silent running. Pray it loses interest."; }, "Starve it of noise.", !SilentRunning)
    .Add("BRACE", () => { foreach (var h in Living) h.Stress = Mathf.Min(100f, h.Stress + 4f); return "Crew braced against the bulkheads."; }, "Take it. +stress."));

    GameEvent ReactorSpikeEvent() => new GameEvent
    {
        Kind = "reactor", Title = "REACTOR SPIKE",
        Body = $"Containment core at {Heat:0} and climbing. Radiation alarms on Deck 3.\nCoolant reserve: {Coolant:0}.",
    }
    .Add("VENT COOLANT", () => { Coolant -= 20f; Heat = Mathf.Max(20f, Heat - 25f); NoiseSpike += 15f; return "Coolant vented. Pipes scream. Heat falls."; },
        "-20 coolant, -25 heat, loud.", Coolant >= 20f)
    .Add("SCRAM TO SILENT", () => { SetSilentRunning(true); Heat = Mathf.Max(20f, Heat - 10f); return "Reactor throttled to minimum."; },
        "Silent running, -10 heat.", !SilentRunning)
    .Add("RIDE IT OUT", () => "The core keeps glowing.", "Hope the reactor crew catches it.");

    GameEvent StewardAnomalyEvent(CrewMember s) => new GameEvent
    {
        Kind = "steward", Title = "STEWARD ANOMALY",
        Body = s.Dormant
            ? $"{s.Name} froze mid-step and went DORMANT. Battery flat.\nThe crew won't go near it."
            : $"{s.Name} is stuttering. Battery {s.Battery:0}%, oil {s.Oil:0}%.\nIt keeps repeating: 'A.E.G.I.S. IS LAW. A.E.G.I.S. IS LAW.'",
    }
    .Add("SWAP BATTERY", () => SwapStewardBattery(s) ? $"{s.Name} restored." : "No battery.", $"Spare batteries: {Batteries:0}", Batteries >= 1f)
    .Add("SEND IT TO DOCK", () => { s.AssignedStation = s.Forced = null; s.Zone = Zone.OffDuty; return $"{s.Name} flagged for its bay."; }, "Post it to a zone again once it has charged.")
    .Add("IGNORE", () => "Nobody wants to touch it anyway.", "");

    GameEvent SabotageEvent(CrewMember s) => new GameEvent
    {
        Kind = "steward", Title = "STEWARD ANOMALY: ROGUE",
        Body = $"{s.Name}'s optic has gone red. It is standing at a coolant valve.\n'COMPLIANCE CORRECTION IN PROGRESS, COMMANDER.'",
    }
    .Add("SUBMIT", () => { Heat += 10f; Compliance += 5f; return $"{s.Name} opened the bleed valve. A.E.G.I.S. logs your cooperation."; }, "+10 heat, +5 compliance")
    .Add("WRESTLE IT DOWN", () =>
    {
        var h = Living.OrderBy(x => x.Stress).FirstOrDefault();
        if (h != null) { h.Health = Mathf.Max(0f, h.Health - 30f); h.Stress = Mathf.Min(100f, h.Stress + 15f); }
        Compliance -= 5f;
        return $"{h?.Name ?? "Someone"} got hurt stopping {s.Name}. The valve stays shut.";
    }, "A crewmate gets hurt. -5 compliance");
}
