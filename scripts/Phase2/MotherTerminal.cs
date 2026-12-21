using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

public sealed class Dilemma
{
    public string Code, Body, ObeyLabel, DefyLabel;
    public Action<TankSim> Obey, Defy;
}

/// <summary>M.O.T.H.E.R.: prints bureaucratic orders and dilemmas. Obey builds Compliance; Defy keeps the crew human.</summary>
public sealed class MotherTerminal
{
    public const float ReplyWindow = 45f;
    public Dilemma Pending { get; private set; }
    public float PendingTime { get; private set; }
    public float NextOrderIn = 20f;
    public int Obeyed, Defied;
    readonly TankSim _sim;
    readonly GameState _run;
    readonly Queue<Dilemma> _queue;
    float _commsTimer = 35f;
    int _commsLine;

    public MotherTerminal(TankSim sim, GameState run)
    {
        _sim = sim;
        _run = run;
        _queue = new Queue<Dilemma>(Build());
    }

    public void Tick(float dt)
    {
        TickComms(dt);
        if (Pending != null)
        {
            PendingTime += dt;
            if (PendingTime >= ReplyWindow)
            {
                _sim.Say("M.O.T.H.E.R.: NO ACKNOWLEDGEMENT RECEIVED. LOGGED AS INSUBORDINATION.");
                Answer(false);
            }
            return;
        }
        NextOrderIn -= dt;
        if (NextOrderIn > 0f || _queue.Count == 0) return;
        Pending = _queue.Dequeue();
        PendingTime = 0f;
        _sim.Say($"M.O.T.H.E.R. PRINTS ORDER {Pending.Code}. Reply at the terminal.");
    }

    public void Answer(bool obey)
    {
        if (Pending == null) return;
        var d = Pending;
        Pending = null;
        NextOrderIn = 70f;
        if (obey) { Obeyed++; d.Obey(_sim); _sim.Say($"ORDER {d.Code}: OBEYED. {d.ObeyLabel}"); }
        else { Defied++; d.Defy(_sim); _sim.Say($"ORDER {d.Code}: DEFIED. {d.DefyLabel}"); }
        _sim.Compliance = Mathf.Clamp(_sim.Compliance, 0f, 100f);
        foreach (var h in _sim.Humans) h.Stress = Mathf.Clamp(h.Stress, 0f, 100f);
    }

    /// <summary>Crewmates left behind at the hatch crack into the comms band and harass the crew.</summary>
    void TickComms(float dt)
    {
        var lost = _run.Abandoned.ToList();
        if (lost.Count == 0) return;
        _commsTimer -= dt;
        if (_commsTimer > 0f) return;
        _commsTimer = 55f;
        var who = lost[_commsLine % lost.Count];
        string[] lines =
        {
            "...hatch was RIGHT THERE... I heard you seal it...",
            "...it's so cold out here. Open up. Open up. OPEN UP.",
            "...I can hear your reactor humming. I know where you are...",
            "...tell Command I'm still alive. Tell them YOU left me...",
        };
        _sim.Say($"[COMMS - {who.Name.ToUpper()}, ABANDONED] {lines[_commsLine % lines.Length]}");
        _sim.NoiseSpike += 4f;
        foreach (var h in _sim.Humans) h.Stress += 4f;
        _commsLine++;
    }

    static void Stress(TankSim s, float d) { foreach (var h in s.Humans) h.Stress += d; }

    static IEnumerable<Dilemma> Build()
    {
        yield return new Dilemma
        {
            Code = "7-ALPHA",
            Body = "RATION ALLOCATION REDUCED 25%. SURPLUS TO BE SEALED FOR COMMAND RESERVE. ACKNOWLEDGE.",
            ObeyLabel = "Rations sealed away. The crew goes hungry.", DefyLabel = "The crew eats. Command notices.",
            Obey = s => { s.Compliance += 15f; s.Rations = Mathf.Floor(s.Rations * 0.75f); Stress(s, 8f); },
            Defy = s => { s.Compliance -= 15f; Stress(s, -5f); },
        };
        yield return new Dilemma
        {
            Code = "12-GAMMA",
            Body = "UNAUTHORISED TRANSMISSIONS DETECTED ON CREW BAND. DO NOT RESPOND. ALL SIGNALS LOGGED FOR TRIBUNAL.",
            ObeyLabel = "Comms stay dark.", DefyLabel = "You answer. The broadcast echoes off the hull.",
            Obey = s => { s.Compliance += 10f; Stress(s, 6f); },
            Defy = s => { s.Compliance -= 12f; s.NoiseSpike += 25f; Stress(s, -8f); },
        };
        yield return new Dilemma
        {
            Code = "3-DELTA",
            Body = "ENGAGE UNIDENTIFIED CONTACTS ON SIGHT. SILENT RUNNING IS COWARDICE AND IS FORBIDDEN.",
            ObeyLabel = "Engines roar back to life.", DefyLabel = "You stay hidden. Command calls it cowardice.",
            Obey = s => { s.Compliance += 15f; s.SetSilentRunning(false); s.NoiseSpike += 15f; },
            Defy = s => { s.Compliance -= 15f; },
        };
        yield return new Dilemma
        {
            Code = "19-EPSILON",
            Body = "STEWARD MAINTENANCE BUDGET REVOKED. SURRENDER ONE STEWARD BATTERY TO THE COMMAND RELAY.",
            ObeyLabel = "A battery feeds the relay.", DefyLabel = "The Stewards' optics track you a little longer.",
            Obey = s => { s.Compliance += 12f; s.Batteries = Mathf.Max(0f, s.Batteries - 1f); },
            Defy = s => { s.Compliance -= 18f; },
        };
        yield return new Dilemma
        {
            Code = "0-OMEGA",
            Body = "CONTAMINATION ON DECK 3. VENT DECK 3 ATMOSPHERE. PERSONNEL ON DECK 3 ARE AN ACCEPTABLE LOSS.",
            ObeyLabel = "Deck 3 is vented.", DefyLabel = "You keep the vents shut.",
            Obey = s =>
            {
                s.Compliance += 25f;
                s.Heat = Mathf.Max(20f, s.Heat - 30f);
                foreach (var h in s.Humans.Where(h => h.Deck == 2)) { h.Health -= 50f; h.Stress += 30f; }
                Stress(s, 10f);
            },
            Defy = s => { s.Compliance -= 25f; },
        };
    }
}
