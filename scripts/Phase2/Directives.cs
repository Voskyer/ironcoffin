using System.Collections.Generic;
using System.Linq;
using Godot;

namespace IronCoffin.Phase2;

/// <summary>A.E.G.I.S. directive deck: bureaucratic orders with moral costs.</summary>
public static class Directives
{
    static void Stress(TankSim s, float d) { foreach (var h in s.Living) h.Stress += d; }

    public static IEnumerable<Directive> All()
    {
        yield return new Directive
        {
            Code = "7-ALPHA",
            Body = "REDUCE DAILY FOOD ISSUE BY 25% FOR 3 DAYS. DISTRIBUTION AT COMMANDER DISCRETION. OVER-ISSUE WILL BE AUDITED.",
            ObeyLabel = "Food quota set to 75% for 3 days. You decide who goes short.", DefyLabel = "The crew eats. Command notices.",
            Obey = s => { s.Compliance += 15f; s.QuotaDays = 3; Stress(s, 4f); },
            Defy = s => { s.Compliance -= 15f; Stress(s, -5f); },
        };
        yield return new Directive
        {
            Code = "12-GAMMA",
            Body = "UNAUTHORISED TRANSMISSIONS DETECTED ON CREW BAND. DO NOT RESPOND. ALL SIGNALS LOGGED FOR TRIBUNAL.",
            ObeyLabel = "Comms stay dark.", DefyLabel = "You answer. The broadcast echoes off the hull.",
            Obey = s => { s.Compliance += 10f; Stress(s, 6f); },
            Defy = s => { s.Compliance -= 12f; s.NoiseSpike += 25f; Stress(s, -8f); },
        };
        yield return new Directive
        {
            Code = "3-DELTA",
            Body = "ENGAGE UNIDENTIFIED CONTACTS ON SIGHT. SILENT RUNNING IS COWARDICE AND IS FORBIDDEN.",
            ObeyLabel = "Engines roar back to life.", DefyLabel = "You stay hidden. Command calls it cowardice.",
            Obey = s => { s.Compliance += 15f; s.SetSilentRunning(false); s.NoiseSpike += 15f; },
            Defy = s => { s.Compliance -= 15f; },
        };
        yield return new Directive
        {
            Code = "19-EPSILON",
            Body = "STEWARD MAINTENANCE BUDGET REVOKED. SURRENDER ONE STEWARD BATTERY TO THE COMMAND RELAY.",
            ObeyLabel = "A battery feeds the relay.", DefyLabel = "The Stewards' optics track you a little longer.",
            Obey = s => { s.Compliance += 12f; s.Batteries = Mathf.Max(0f, s.Batteries - 1f); },
            Defy = s => { s.Compliance -= 18f; },
        };
        yield return new Directive
        {
            Code = "0-OMEGA",
            Body = "CONTAMINATION ON DECK 3. VENT DECK 3 ATMOSPHERE. PERSONNEL ON DECK 3 ARE AN ACCEPTABLE LOSS.",
            ObeyLabel = "Deck 3 is vented.", DefyLabel = "You keep the vents shut.",
            Obey = s =>
            {
                s.Compliance += 25f;
                s.Heat = Mathf.Max(20f, s.Heat - 30f);
                foreach (var h in s.Living.Where(h => h.Deck == 2)) { h.Health -= 50f; h.Stress += 30f; }
                Stress(s, 10f);
            },
            Defy = s => { s.Compliance -= 25f; },
        };
    }
}
