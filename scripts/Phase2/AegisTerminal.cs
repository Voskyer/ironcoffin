using System.Collections.Generic;
using System.Linq;
using Godot;
using IronCoffin.Core;

namespace IronCoffin.Phase2;

public enum OrderReply { Obey, Defy, Defer }

public sealed class Directive
{
    public string Code, Body, ObeyLabel, DefyLabel;
    public System.Action<TankSim> Obey, Defy;
    public int Deferrals;
}

/// <summary>A.E.G.I.S. — the Command terminal. Prints one directive each morning (Obey / Defy / Defer)
/// and carries distorted broadcasts from crew abandoned at the hatch. Stewards obey it over the Commander.</summary>
public sealed partial class AegisTerminal
{
    public const string Name = "A.E.G.I.S.";
    public Directive Pending { get; private set; }
    public string MorningComms { get; private set; } = "";
    public int Obeyed, Defied, Deferred;
    readonly TankSim _sim;
    readonly GameState _run;
    readonly Queue<Directive> _queue;
    /// <summary>How today's directive was answered (null until answered). The crew react to it at breakfast.</summary>
    public OrderReply? LastReply { get; private set; }
    int _commsLine;
    bool _deferredToday;

    static readonly string[] Lines =
    {
        "...hatch was RIGHT THERE... I heard you seal it...",
        "...it's so cold out here. Open up. Open up. OPEN UP.",
        "...I can hear your reactor humming. I know where you are...",
        "...tell Command I'm still alive. Tell them YOU left me...",
    };

    public AegisTerminal(TankSim sim, GameState run)
    {
        _sim = sim;
        _run = run;
        _queue = new Queue<Directive>(Directives.All());
    }

    /// <summary>Morning: pick today's directive (a deferred one comes back) and today's comms distortion.</summary>
    public void BeginDay()
    {
        if (Pending == null && _queue.Count > 0) Pending = _queue.Dequeue();
        LastReply = null;
        var lost = _run.Abandoned.ToList();
        MorningComms = lost.Count == 0 ? "" :
            $"[{lost[_commsLine % lost.Count].Name.ToUpper()} // ABANDONED] {Distort(Lines[_commsLine % Lines.Length])}";
        if (lost.Count > 0)
        {
            foreach (var h in _sim.Living) h.Stress = Mathf.Min(100f, h.Stress + 3f);
            _commsLine++;
        }
    }

    public bool CanDefer => Pending != null && Pending.Deferrals == 0;

    public void Answer(OrderReply reply)
    {
        if (Pending == null) return;
        var d = Pending;
        LastReply = reply;
        switch (reply)
        {
            case OrderReply.Defer when d.Deferrals == 0:
                d.Deferrals++;
                Deferred++;
                _sim.Compliance -= 4f;
                _sim.Say($"{Name} ORDER {d.Code}: DEFERRED. It will be re-transmitted tomorrow. (-4 compliance)");
                Pending = d; // stays pending; terminal closes for today
                _deferredToday = true;
                break;
            case OrderReply.Obey:
                Obeyed++; d.Obey(_sim); Pending = null;
                _sim.Say($"{Name} ORDER {d.Code}: OBEYED. {d.ObeyLabel}");
                break;
            default:
                Defied++; d.Defy(_sim); Pending = null;
                _sim.Say($"{Name} ORDER {d.Code}: DEFIED. {d.DefyLabel}");
                break;
        }
        _sim.Compliance = Mathf.Clamp(_sim.Compliance, 0f, 100f);
        foreach (var h in _sim.Living) h.Stress = Mathf.Clamp(h.Stress, 0f, 100f);
    }

    /// <summary>True while today's directive still needs an answer at the morning terminal.</summary>
    public bool AwaitingReply => Pending != null && !_deferredToday;
    public void EndMorning() => _deferredToday = false;

    /// <summary>Maybe raise a live abandoned-crew broadcast during a watch.</summary>
    public GameEvent MaybeBroadcast(float chance)
    {
        var lost = _run.Abandoned.ToList();
        if (lost.Count == 0 || _sim.Roll() >= chance) return null;
        var who = lost[(int)(_sim.Roll() * lost.Count) % lost.Count];
        _sim.Overnight.Add("broadcast");
        return new GameEvent
        {
            Kind = "broadcast", Title = "ABANDONED CREW BROADCAST",
            Body = $"The comms speaker crackles on its own.\n\"{Distort(Lines[(int)(_sim.Roll() * Lines.Length) % Lines.Length])}\"\nIt's {who.Name}. The crew look at you.",
        }
        .Add("ANSWER", () => { _sim.NoiseSpike += 20f; _sim.Compliance -= 8f; foreach (var h in _sim.Living) h.Stress -= 8f;
            return $"You talk to {who.Name}. The crew needed that. A.E.G.I.S. logged the transmission."; }, "-stress, +noise, -8 compliance")
        .Add("JAM THE BAND", () => { _sim.Compliance += 3f; foreach (var h in _sim.Living) h.Stress += 6f;
            return $"{who.Name}'s voice dissolves into static."; }, "+stress, +3 compliance")
        .Add("LET IT PLAY", () => { foreach (var h in _sim.Living) h.Stress += 3f; return "Nobody sleeps well."; }, "+stress");
    }

    static string Distort(string s)
    {
        var chars = s.ToCharArray();
        for (int i = 3; i < chars.Length; i += 7) if (chars[i] != ' ') chars[i] = '#';
        return new string(chars);
    }
}
