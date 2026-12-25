using Godot;

namespace IronCoffin.Phase2;

/// <summary>External contact. Never seen directly (zero windows): only radar blips, hull thuds and log text.</summary>
public sealed class Threat
{
    public bool Active;
    public float Distance = 100f, Bearing;
    public string Kind = "";
    /// <summary>The ambush it came out of (an encounter's id): its guns have words of their own until it moves.</summary>
    public string Scene = "";
    public static readonly string[] Kinds = { "HUNTER-KILLER", "SCAVENGER SWARM", "UNKNOWN MASS", "ENEMY WALKER" };
    /// <summary>What hunts where she is now: a layer of the descent has its own (`threats` on its mission), everywhere else the four above.</summary>
    public static string[] KindsAt(March m) => m.Mission is { Threats.Length: > 0 } deep && m.Down ? deep.Threats : Kinds;
}

public sealed partial class TankSim
{
    /// <summary>Spawn chance per watch while no contact is tracked.</summary>
    public float ContactChance = 0.3f;

    internal void PingNow() => Ping?.Invoke();

    internal void ResolveThreat()
    {
        var t = Threat;
        if (RadarOnline) Ping?.Invoke();
        if (!t.Active)
        {
            if (_hushed == Watch) { _hushed = -1; return; }
            if (AtStations || StandingDown || March.Mission is { Peaceful: true }) return; // nothing hunts them yet
            if (Roll() >= ContactChance * March.RiskFactor * Ward.Risk(this)) return;
            t.Active = true;
            t.Distance = 80f + (float)Roll() * 20f;
            t.Bearing = (float)(Roll() * 360.0);
            var kinds = Threat.KindsAt(March);
            t.Kind = kinds[(int)(Roll() * kinds.Length) % kinds.Length];
            t.Scene = "";
            Spotted();
            return;
        }

        // noise draws it in; silence makes it lose the scent
        t.Distance = Mathf.Clamp(t.Distance - (Noise - 15f) * 2.2f, 0f, 130f);
        t.Bearing = Mathf.PosMod(t.Bearing + 25f, 360f);
        t.Scene = "";
        if (t.Distance >= 120f)
        {
            t.Active = false;
            Say(RadarOnline ? "RADAR: contact lost. It moved away." : "The scraping stopped during the watch.");
            return;
        }
        if (t.Distance > 15f)
        {
            LayMine();
            HoldOff();
            if (RadarOnline) Say($"RADAR: the echo has moved, now {Sights.Rough(t.Bearing).ToLower()} of us. The old fix is no good.", false);
            Sights.Moved();
            return;
        }
        float damage = ImpactDamage();
        Hull = Mathf.Max(0f, Hull - damage);
        foreach (var h in Living) h.Stress = Mathf.Min(100f, h.Stress + 5f);
        Overnight.Add("impact");
        Thud?.Invoke();
        Say($"HULL IMPACT during the {WatchNames[Watch]}. Hull {Hull:0}%.{(damage < GunTable.Hull("impact_damage") * GunTable.ClassDamage(t.Kind) ? " The gunner kept the worst of it off." : "")}");
        Sights.Moved();
        Sights.Report = "THUD. THUD. IT IS ON THE HULL. BOLTERS, OR SILENCE.";
    }

    /// <summary>A new contact. Nobody gets a menu: the clock stops, and what is done about it is done at the gunnery station.</summary>
    void Spotted()
    {
        Say(RadarOnline ? $"RADAR: a new echo, roughly {Sights.Rough(Threat.Bearing).ToLower()}. It hunts by sound. Noise {Noise:0}."
            : $"SOMETHING OUTSIDE: a long scrape down the outer hull, then nothing. {(RadarJammed ? "The radar shows nothing but snow." : "The radar is dark.")}");
        Sights.Moved();
    }
}
