using Godot;

namespace IronCoffin.Phase2;

/// <summary>External contact. Never seen directly (zero windows): only radar blips, hull thuds and log text.</summary>
public sealed class Threat
{
    public bool Active;
    public float Distance = 100f, Bearing;
    public string Kind = "";
    public static readonly string[] Kinds = { "HUNTER-KILLER", "SCAVENGER SWARM", "UNKNOWN MASS", "ENEMY WALKER" };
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
            if (AtStations || StandingDown || March.Mission is { Peaceful: true }) return; // nothing hunts them yet
            if (Roll() >= ContactChance * March.RiskFactor) return;
            t.Active = true;
            t.Distance = 80f + (float)Roll() * 20f;
            t.Bearing = (float)(Roll() * 360.0);
            t.Kind = Threat.Kinds[(int)(Roll() * Threat.Kinds.Length) % Threat.Kinds.Length];
            Events.Enqueue(ContactEvent());
            return;
        }

        // noise draws it in; silence makes it lose the scent
        t.Distance = Mathf.Clamp(t.Distance - (Noise - 15f) * 2.2f, 0f, 130f);
        t.Bearing = Mathf.PosMod(t.Bearing + 25f, 360f);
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
            if (RadarOnline) Say($"RADAR: {t.Kind} holding at range {t.Distance:0}, bearing {t.Bearing:000}.", false);
            return;
        }
        float damage = ImpactDamage();
        Hull = Mathf.Max(0f, Hull - damage);
        foreach (var h in Living) h.Stress = Mathf.Min(100f, h.Stress + 5f);
        Overnight.Add("impact");
        Thud?.Invoke();
        Say($"HULL IMPACT during the {WatchNames[Watch]}. Hull {Hull:0}%.{(damage < GunTable.Hull("impact_damage") * GunTable.ClassDamage(t.Kind) ? " The gunner kept the worst of it off." : "")}");
        Events.Enqueue(HullImpactEvent());
    }
}
